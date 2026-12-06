using System.Globalization;
using System.Text;
using System.Text.Json;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.IO;

// GameResult → 이벤트 로그 JSON (브리프 5.3, 시각화 단계 입력).
// t = 경기 시작부터 경과 초, 선수 id = "p{Player.Id}", 위치는 존 이름 (좌표 변환은 뷰 담당)
public static class EventLogWriter
{
    private static readonly string[] SideNames = { "home", "away" };

    public static string ToJson(GameResult result, bool indented = false)
    {
        using var stream = new MemoryStream();
        Write(result, stream, indented);
        return Encoding.UTF8.GetString(stream.ToArray());
    }

    public static void WriteFile(GameResult result, string path)
    {
        using FileStream stream = File.Create(path);
        Write(result, stream, indented: false);
    }

    public static void Write(GameResult result, Stream stream, bool indented)
    {
        using var w = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = indented });
        w.WriteStartObject();
        w.WriteNumber("seed", result.Seed);
        w.WriteNumber("periods", result.Periods);
        w.WriteStartObject("score");
        w.WriteNumber("home", result.HomeScore);
        w.WriteNumber("away", result.AwayScore);
        w.WriteEndObject();

        w.WriteStartArray("teams");
        WriteTeam(w, 0, result.Home.Team);
        WriteTeam(w, 1, result.Away.Team);
        w.WriteEndArray();

        w.WriteStartArray("players");
        WritePlayers(w, 0, result.Home);
        WritePlayers(w, 1, result.Away);
        w.WriteEndArray();

        w.WriteStartArray("events");
        foreach (GameEvent e in result.Events) WriteEvent(w, e);
        w.WriteEndArray();
        w.WriteEndObject();
    }

    public static string SnakeCase(string name)
    {
        var sb = new StringBuilder(name.Length + 4);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            if (char.IsUpper(c) && i > 0) sb.Append('_');
            sb.Append(char.ToLowerInvariant(c));
        }
        return sb.ToString();
    }

    private static void WriteTeam(Utf8JsonWriter w, int side, Team team)
    {
        w.WriteStartObject();
        w.WriteString("side", SideNames[side]);
        w.WriteString("abbr", team.Identity.Abbr);
        w.WriteString("name", team.Identity.FullName);
        w.WriteEndObject();
    }

    private static void WritePlayers(Utf8JsonWriter w, int side, TeamBox box)
    {
        foreach (PlayerLine line in box.Lines)
        {
            w.WriteStartObject();
            w.WriteString("id", PlayerKey(line.Player.Id));
            w.WriteString("team", SideNames[side]);
            w.WriteString("name", line.Player.Name);
            w.WriteString("pos", line.Player.PositionLabel);
            w.WriteBoolean("starter", line.Started);
            w.WriteEndObject();
        }
    }

    private static void WriteEvent(Utf8JsonWriter w, GameEvent e)
    {
        w.WriteStartObject();
        w.WriteNumber("t", e.TimeDs / 10m);
        w.WriteNumber("q", e.Period);
        w.WriteString("type", SnakeCase(e.Type.ToString()));
        if (e.Team >= 0) w.WriteString("team", SideNames[e.Team]);

        switch (e.Type)
        {
            case GameEventType.Pass:
                WritePlayer(w, "from", e.PlayerId);
                WritePlayer(w, "to", e.OtherId);
                WriteZone(w, "zone_from", e.Zone);
                WriteZone(w, "zone_to", e.ZoneTo);
                break;
            case GameEventType.Shot:
                WritePlayer(w, "by", e.PlayerId);
                w.WriteString("kind", SnakeCase(e.Shot.ToString()));
                WriteZone(w, "zone", e.Zone);
                w.WriteBoolean("made", e.Made);
                WriteStyle(w, e.Style);
                break;
            case GameEventType.Block:
                WritePlayer(w, "by", e.PlayerId);
                WritePlayer(w, "on", e.OtherId);
                break;
            case GameEventType.Rebound:
                WritePlayer(w, "by", e.PlayerId);
                w.WriteBoolean("offensive", e.Offensive);
                WriteZone(w, "zone", e.Zone);
                break;
            case GameEventType.Turnover:
                WritePlayer(w, "by", e.PlayerId);
                break;
            case GameEventType.Steal:
                WritePlayer(w, "by", e.PlayerId);
                WritePlayer(w, "from", e.OtherId);
                WriteZone(w, "zone", e.Zone);
                break;
            case GameEventType.Foul:
                WritePlayer(w, "by", e.PlayerId);
                WritePlayer(w, "on", e.OtherId);
                w.WriteBoolean("shooting", e.Offensive);
                WriteStyle(w, e.Style);
                break;
            case GameEventType.FreeThrow:
                WritePlayer(w, "by", e.PlayerId);
                w.WriteBoolean("made", e.Made);
                break;
            case GameEventType.Substitution:
                WritePlayer(w, "in", e.PlayerId);
                WritePlayer(w, "out", e.OtherId);
                break;
            case GameEventType.TacticCard:
                if (e.Card.HasValue) w.WriteString("card", SnakeCase(e.Card.Value.ToString()));
                w.WriteBoolean("live", e.IsLive);
                break;
            case GameEventType.Injury:
                WritePlayer(w, "player", e.PlayerId);
                break;
        }
        w.WriteEndObject();
    }

    private static void WritePlayer(Utf8JsonWriter w, string key, int id) => w.WriteString(key, PlayerKey(id));

    private static void WriteZone(Utf8JsonWriter w, string key, CourtZone zone)
    {
        if (zone != CourtZone.None) w.WriteString(key, SnakeCase(zone.ToString()));
    }

    private static void WriteStyle(Utf8JsonWriter w, PlayStyle style)
    {
        if (style != PlayStyle.None) w.WriteString("style", SnakeCase(style.ToString()));
    }

    private static string PlayerKey(int id) => "p" + id.ToString(CultureInfo.InvariantCulture);
}
