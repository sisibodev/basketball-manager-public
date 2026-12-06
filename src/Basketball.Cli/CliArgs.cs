using System.Globalization;

namespace Basketball.Cli;

// "command --key value --key value" 형태의 단순 인자 파서
internal sealed class CliArgs
{
    private readonly Dictionary<string, string> _options;

    private CliArgs(string? command, Dictionary<string, string> options)
    {
        Command = command;
        _options = options;
    }

    public string? Command { get; }

    public static CliArgs Parse(string[] args)
    {
        string? command = args.Length > 0 && !args[0].StartsWith("--", StringComparison.Ordinal) ? args[0] : null;
        var options = new Dictionary<string, string>(StringComparer.Ordinal);

        for (int i = command == null ? 0 : 1; i < args.Length; i++)
        {
            string arg = args[i];
            if (!arg.StartsWith("--", StringComparison.Ordinal) || arg.Length == 2)
            {
                throw new ArgumentException($"unexpected argument '{arg}'");
            }
            if (i + 1 >= args.Length)
            {
                throw new ArgumentException($"option '{arg}' needs a value");
            }
            options[arg.Substring(2)] = args[++i];
        }
        return new CliArgs(command, options);
    }

    public string Get(string key, string fallback) => _options.TryGetValue(key, out string? v) ? v : fallback;

    public string? GetOptional(string key) => _options.TryGetValue(key, out string? v) ? v : null;

    public int GetInt(string key, int fallback)
    {
        if (!_options.TryGetValue(key, out string? v)) return fallback;
        if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n) && n >= 0) return n;
        throw new ArgumentException($"--{key} must be a non-negative integer, got '{v}'");
    }

    public ulong GetULong(string key, ulong fallback)
    {
        if (!_options.TryGetValue(key, out string? v)) return fallback;
        if (ulong.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong n)) return n;
        throw new ArgumentException($"--{key} must be a non-negative integer, got '{v}'");
    }
}
