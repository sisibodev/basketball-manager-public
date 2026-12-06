using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.IO;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.Trades;

namespace Basketball.Cli;

// career의 시즌 중 정지점 (프리시즌, 트레이드 마감일). 작전 카드·훈련·트레이드를 정하고 go로 진행한다
internal static class SeasonConsole
{
    public const string DefaultSavePath = "career-save.json";

    private const string Help = """
        commands
          plan <전반> <후반>           경기 전 작전 카드, 하프마다 1장 (예: plan three rotation / plan none none)
          training <focus> <강도>      balanced|shooting|defense|conditioning|playmaking|rebounding  light|normal|hard
          trade "팀" "줄 선수,..." "받을 선수,..."   상대 반응을 보고 confirm 으로 확정
          confirm                     마지막으로 평가한 트레이드 실행
          standings                   순위표
          roster                      우리 팀 계약
          injuries                    부상자
          morale                      우리 선수 사기 (출전 시간·팀 성적. 낮으면 FA 때 재계약을 꺼린다)
          news                        시즌 중 트레이드 소식
          save [파일]                  지금 상태 저장 (기본 career-save.json). 이어하기: career --load 파일
          go                          다음 정지점까지 진행
          quit                        종료
        cards: three, run, ace, post, rebound, zone, press, box, switch, tempo, rotation (자세한 효과는 Docs/tactic-cards.md)
        """;

    // false = 사용자가 종료
    public static bool Stop(Season season, Team mine, string title, CareerState state)
    {
        TrainingPlan training = season.TrainingOf(mine.Id);
        Console.WriteLine($"--- {title} (day {season.Day}, trade deadline day {season.TradeDeadlineDay}) — type 'help' ---");
        Console.WriteLine($"  plan: {Describe(season.HumanPlan)} | training: {training.Focus}/{training.Intensity}");
        TradeProposal? pending = null;
        while (true)
        {
            Console.Write($"[{title}] > ");
            string? line = Console.ReadLine();
            if (line == null) return true; // 파이프 입력이 끝나면 그대로 진행
            try
            {
                List<string> a = CareerCommand.Tokenize(line);
                if (a.Count == 0) continue;
                switch (a[0])
                {
                    case "go": return true;
                    case "quit": return false;
                    case "help": Console.WriteLine(Help); break;
                    case "plan":
                        state.Plan = TacticPlan.ByHalf(Cards(Arg(a, 1)), Cards(Arg(a, 2)));
                        season.HumanPlan = state.Plan;
                        Console.WriteLine($"  plan: {Describe(state.Plan)}");
                        break;
                    case "training":
                        state.Training = new TrainingPlan(Parse<TrainingFocus>(Arg(a, 1)), Parse<TrainingIntensity>(Arg(a, 2)));
                        season.SetTraining(mine.Id, state.Training);
                        Console.WriteLine($"  training: {state.Training.Focus}/{state.Training.Intensity}");
                        break;
                    case "trade":
                        pending = null; // 새 제안이 실패하면 이전 제안을 confirm하지 않도록
                        pending = Trade(season, mine, a);
                        break;
                    case "confirm":
                        season.ExecuteTrade(pending ?? throw new InvalidOperationException("no accepted trade to confirm (use 'trade' first)"));
                        pending = null;
                        Console.WriteLine("  trade done.");
                        break;
                    case "standings": Console.WriteLine(SeasonFormatter.StandingsTable(season)); break;
                    case "roster": Console.WriteLine(FinanceFormatter.TeamContracts(season.League, mine)); break;
                    case "injuries": Console.WriteLine(SeasonFormatter.InjuryReport(season)); break;
                    case "morale": PrintMorale(season, mine); break;
                    case "news":
                        foreach (string n in season.Transactions) Console.WriteLine("  · " + n);
                        break;
                    case "save":
                        string path = a.Count > 1 ? a[1] : DefaultSavePath;
                        SaveGameFile.Write(path, state.ToSave(season));
                        Console.WriteLine($"  saved to {Path.GetFullPath(path)}");
                        break;
                    default: Console.WriteLine("  unknown command (type 'help')"); break;
                }
            }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException)
            {
                Console.WriteLine("  error: " + ex.Message);
            }
        }
    }

    // 상대가 받아들이면 확정 대기 제안을 돌려준다
    private static TradeProposal? Trade(Season season, Team mine, List<string> a)
    {
        League league = season.League;
        Team theirs = league.Find(Arg(a, 1));
        var proposal = new TradeProposal(mine.Id, Names(mine, Arg(a, 2)), theirs.Id, Names(theirs, a.Count > 3 ? a[3] : ""));
        TradeEvaluation e = season.EvaluateTrade(proposal);
        Console.WriteLine(FinanceFormatter.Trade(league, e, mine.Id));
        if (!e.AiAccepts(theirs.Id)) return null;
        Console.WriteLine("  type 'confirm' to make the trade.");
        return proposal;
    }

    private static int[] Names(Team team, string names) =>
        names.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(n => CareerCommand.FindByName(team.Roster, n).Id)
            .ToArray();

    private static TacticCardId[] Cards(string text) =>
        text.Equals("none", StringComparison.OrdinalIgnoreCase) ? Array.Empty<TacticCardId>() : TacticArgs.ParseCards(text);

    private static T Parse<T>(string text) where T : struct, Enum =>
        Enum.TryParse(text, ignoreCase: true, out T v) && Enum.IsDefined(v)
            ? v
            : throw new ArgumentException($"unknown {typeof(T).Name} '{text}' ({string.Join(", ", Enum.GetNames<T>()).ToLowerInvariant()})");

    private static string Describe(TacticPlan plan)
    {
        string Half(int period) => plan.CardsFor(period).Count == 0 ? "none" : string.Join("+", plan.CardsFor(period));
        return $"1st {Half(1)} / 2nd {Half(3)}";
    }

    private static void PrintMorale(Season season, Team mine)
    {
        Console.WriteLine("  NAME                       OVR   MPG  MORALE");
        foreach (Player p in mine.Roster.OrderByDescending(p => p.Ovr))
        {
            PlayerSeasonLine? line = season.RegularSeasonStats.Find(p.Id);
            double mpg = line == null || line.Games == 0 ? 0 : line.TimeDs / 600.0 / line.Games;
            int morale = Morale.Of(season, p.Id);
            string mood = morale >= 65 ? "happy" : morale < 35 ? "unhappy" : "";
            Console.WriteLine($"  {p.Name,-26} {p.DisplayOvr,3}  {mpg,4:0.0}  {morale,5}  {mood}");
        }
    }

    private static string Arg(List<string> a, int i) =>
        i < a.Count ? a[i] : throw new ArgumentException("missing argument (type 'help')");
}
