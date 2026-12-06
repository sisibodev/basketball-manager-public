using System.Globalization;
using Basketball.Sim.Game;

namespace Basketball.Cli;

// 경기 중 카드 사용 시점: "three@q3-5:00" = 3쿼터 남은 시간 5:00에 3점 집중. 연장은 ot1, ot2 ...
internal sealed record LiveCardSpec(int Side, TacticCardId Card, int Period, int RemainingDs);

internal static class TacticArgs
{
    // --{side}-first / --{side}-second 가 있으면 전·후반 따로, 없으면 --{side}-cards 를 전·후반 공통으로
    public static TacticPlan PlanFor(CliArgs cli, string side)
    {
        string? first = cli.GetOptional(side + "-first");
        string? second = cli.GetOptional(side + "-second");
        if (first == null && second == null)
        {
            return TacticPlan.WholeGame(ParseCards(cli.Get(side + "-cards", "")));
        }
        return TacticPlan.ByHalf(ParseCards(first ?? ""), ParseCards(second ?? ""));
    }

    public static LiveCardSpec? LiveFor(CliArgs cli, string side, int sideIndex)
    {
        string? text = cli.GetOptional(side + "-live");
        if (text == null) return null;

        string[] parts = text.Split('@');
        if (parts.Length != 2) throw new ArgumentException($"--{side}-live must look like three@q3-5:00, got '{text}'");
        TacticCardId card = ParseCard(parts[0]);

        string[] when = parts[1].ToLowerInvariant().Split('-');
        if (when.Length != 2) throw new ArgumentException($"--{side}-live time must look like q3-5:00, got '{parts[1]}'");
        return new LiveCardSpec(sideIndex, card, ParsePeriod(when[0]), ParseClock(when[1]));
    }

    public static TacticCardId[] ParseCards(string text) =>
        text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ParseCard)
            .ToArray();

    private static TacticCardId ParseCard(string c) => c.Trim().ToLowerInvariant() switch
    {
        "three" or "3pt" => TacticCardId.ThreePointFocus,
        "run" or "runandgun" => TacticCardId.RunAndGun,
        "ace" or "iso" => TacticCardId.AceIsolation,
        "zone" => TacticCardId.ZoneDefense,
        "press" => TacticCardId.FullCourtPress,
        "rotation" or "rest" => TacticCardId.RotationExpansion,
        "box" or "boxandone" => TacticCardId.BoxAndOne,
        "post" or "postup" => TacticCardId.PostUpFocus,
        "tempo" or "slow" => TacticCardId.TempoDown,
        "rebound" or "reb" => TacticCardId.ReboundFocus,
        "switch" => TacticCardId.SwitchDefense,
        "twoman" or "duo" => TacticCardId.TwoManGame,
        _ => throw new ArgumentException($"unknown card '{c}' (three, run, ace, zone, press, rotation, box, post, tempo, rebound, switch, twoman)"),
    };

    private static int ParsePeriod(string p)
    {
        if (p.StartsWith("q", StringComparison.Ordinal) && int.TryParse(p.AsSpan(1), NumberStyles.None, CultureInfo.InvariantCulture, out int q) && q is >= 1 and <= 4)
        {
            return q;
        }
        if (p.StartsWith("ot", StringComparison.Ordinal) && int.TryParse(p.AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out int ot) && ot >= 1)
        {
            return 4 + ot;
        }
        throw new ArgumentException($"period must be q1-q4 or ot1, ot2 ..., got '{p}'");
    }

    // "5:00" → 남은 시간 (0.1초 단위)
    private static int ParseClock(string text)
    {
        string[] mmss = text.Split(':');
        if (mmss.Length == 2
            && int.TryParse(mmss[0], NumberStyles.None, CultureInfo.InvariantCulture, out int m)
            && int.TryParse(mmss[1], NumberStyles.None, CultureInfo.InvariantCulture, out int s)
            && s < 60 && m * 60 + s <= 12 * 60)
        {
            return (m * 60 + s) * 10;
        }
        throw new ArgumentException($"clock must be mm:ss (0:00-12:00), got '{text}'");
    }
}
