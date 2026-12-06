using System.Diagnostics;
using System.Globalization;
using System.Text;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;

namespace Basketball.Cli;

// 같은 팀·같은 시드 묶음으로 기존 시뮬과 위치 기반 시험판을 돌려 Markdown 표로 낸다
internal static class SpatialCompareCommand
{
    private const int SeasonGames = 1230; // 30개 팀 × 82경기 ÷ 2
    private const int RatedPlayers = 8;   // 팀 전력 = OVR 상위 8명 평균
    private const int MovementGames = 300;

    private sealed class Tally
    {
        private readonly long[] _timeDs = new long[Positions.Count];
        private readonly long[] _pts = new long[Positions.Count];
        private readonly long[] _reb = new long[Positions.Count];
        private readonly long[] _ast = new long[Positions.Count];
        private readonly long[] _stl = new long[Positions.Count];
        private readonly long[] _blk = new long[Positions.Count];
        private readonly long[] _tov = new long[Positions.Count];
        private readonly long[] _tpa = new long[Positions.Count];

        public StatsSummary Stats { get; } = new StatsSummary();
        public long Milliseconds { get; set; }
        public long AbsMargin { get; private set; }
        public long BlowoutGames { get; private set; }
        public long TopScorerPoints { get; private set; }
        public int RatedGames { get; private set; }
        public int BetterTeamWins { get; private set; }
        public long Injuries { get; private set; }
        public long Subs { get; private set; }
        public long RimShots { get; private set; }
        public long MidShots { get; private set; }
        public long BreakShots { get; private set; }

        public void Add(GameResult r)
        {
            Stats.Add(r);
            int margin = Math.Abs(r.HomeScore - r.AwayScore);
            AbsMargin += margin;
            if (margin >= 20) BlowoutGames++;
            Injuries += r.Injuries.Count;
            foreach (GameEvent e in r.Events)
            {
                if (e.Type == GameEventType.Substitution) Subs++;
                if (e.Type == GameEventType.Shot && e.Shot == ShotKind.Rim) RimShots++;
                if (e.Type == GameEventType.Shot && e.Shot == ShotKind.Mid) MidShots++;
                if (e.Type == GameEventType.Shot && e.FastBreak) BreakShots++;
            }

            int top = 0;
            foreach (TeamBox box in new[] { r.Home, r.Away })
            {
                foreach (PlayerLine l in box.Lines)
                {
                    int p = (int)l.Player.Primary;
                    _timeDs[p] += l.TimeDs;
                    _pts[p] += l.Points;
                    _reb[p] += l.Reb;
                    _ast[p] += l.Ast;
                    _stl[p] += l.Stl;
                    _blk[p] += l.Blk;
                    _tov[p] += l.Tov;
                    _tpa[p] += l.Tpa;
                    if (l.Points > top) top = l.Points;
                }
            }
            TopScorerPoints += top;

            int homeRating = Rating(r.Home.Team), awayRating = Rating(r.Away.Team);
            if (homeRating == awayRating) return;
            RatedGames++;
            if (homeRating > awayRating == r.HomeWon) BetterTeamWins++;
        }

        public double Per36(Position p, char stat)
        {
            int i = (int)p;
            if (_timeDs[i] == 0) return 0;
            long v = stat switch { 'p' => _pts[i], 'r' => _reb[i], 'a' => _ast[i], 's' => _stl[i], 'b' => _blk[i], 't' => _tov[i], _ => _tpa[i] };
            return v * 36.0 * 600 / _timeDs[i];
        }

        public double BetterWinPct => RatedGames == 0 ? 0 : 100.0 * BetterTeamWins / RatedGames;
    }

    private static int Rating(Team team)
    {
        List<int> ovr = team.Roster.Select(p => p.Ovr).OrderByDescending(v => v).Take(RatedPlayers).ToList();
        return ovr.Sum() * 10 / ovr.Count;
    }

    public static void Run(CliArgs cli, League league)
    {
        int games = cli.GetInt("games", 1000);
        ulong seed = cli.GetULong("seed", 7);
        int rules = cli.GetInt("rules", 0);   // 0 = 예전 비교 기준 (역할 기반만), 그 밖에는 그 규칙 판 시즌과 같은 설정 (AI 감독 포함)
        int n = league.Teams.Count;
        if (n < 2) throw new ArgumentException("compare needs at least 2 teams");

        var setups = new List<GameSetup>(games);
        for (int i = 0; i < games; i++)
        {
            int home = i % n;
            int away = (home + 1 + (i / n) % (n - 1)) % n;
            setups.Add(Setup(league.Teams[home], league.Teams[away], seed * 100_003 + (ulong)i, null, rules));
        }

        var legacy = new Tally();
        var watch = Stopwatch.StartNew();
        var legacyResults = new GameResult[games];
        for (int i = 0; i < games; i++) legacyResults[i] = GameSimulator.Simulate(setups[i]);
        legacy.Milliseconds = watch.ElapsedMilliseconds;
        foreach (GameResult r in legacyResults) legacy.Add(r);

        var spatial = new Tally();
        var diag = new SpatialDiagnostics();
        var runs = new SpatialRun[games];
        watch.Restart();
        for (int i = 0; i < games; i++) runs[i] = SpatialSimulator.Run(setups[i]);
        spatial.Milliseconds = watch.ElapsedMilliseconds;
        foreach (SpatialRun r in runs)
        {
            spatial.Add(r.Result);
            diag.Add(r.Diagnostics);
        }

        string report = Format(games, n, seed, legacy, spatial, diag);
        report += MovementTable(setups);
        int cardGames = cli.GetInt("card-games", 0);
        if (cardGames > 0) report += CardTable(league, cardGames, seed, rules);
        string? outPath = cli.GetOptional("out");
        if (outPath != null)
        {
            File.WriteAllText(outPath, report, new UTF8Encoding(false));
            Console.WriteLine($"report → {Path.GetFullPath(outPath)}");
        }
        else
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine(report);
        }
    }

    // 좌표를 기록한 경기로 서 있는 시간을 잰다 (시뮬 속도 측정과 분리)
    private static string MovementTable(List<GameSetup> setups)
    {
        int games = Math.Min(setups.Count, MovementGames);
        var m = new SpatialMovement();
        var options = new SpatialOptions { RecordTrace = true };
        for (int i = 0; i < games; i++) m.Add(SpatialSimulator.Run(setups[i], options).Result.Trace!);

        var s = new StringBuilder();
        s.AppendLine();
        s.AppendLine($"### 서 있는 시간 (신규, 하프코트 공격, {games}경기, 0.5초에 1ft 미만이면 서 있음)");
        s.AppendLine();
        s.AppendLine("| 항목 | 값 |");
        s.AppendLine("|---|---:|");
        s.AppendLine($"| 공 없는 공격수: 서 있는 시간 비율 | {Pct(m.OffBallStanding, m.OffBallFrames)} |");
        s.AppendLine($"| 공 없는 공격수: 3초 이상 연속으로 서 있는 시간 비율 | {Pct(m.OffBallLongStanding, m.OffBallFrames)} |");
        s.AppendLine($"| 공 없는 공격수: 한 번 서 있는 시간 중앙값 / 상위 10% (초) | {F(m.OffBallStandSeconds(50))} / {F(m.OffBallStandSeconds(90))} |");
        s.AppendLine($"| 공 없는 공격수: 경기별 최장 연속 평균 / 전체 최장 (초) | {F(m.AverageLongestOffBallSeconds)} / {F(m.LongestOffBallSeconds)} |");
        s.AppendLine($"| 공 없는 공격수: 평균 이동 속도 (ft/초) | {F(m.OffBallFeetPerSecond)} |");
        s.AppendLine($"| 공 가진 선수: 제자리 비율 | {Pct(m.HandlerStanding, m.HandlerFrames)} |");
        s.AppendLine($"| 공 가진 선수: 한 번 제자리에 있는 시간 평균 / 상위 10% (초) | {F(m.MeanHoldSeconds)} / {F(m.HoldSeconds(90))} |");
        s.AppendLine($"| 공 가진 선수: 한 번 공을 쥔 시간 평균 / 상위 10% (초) | {F(m.MeanTouchSeconds)} / {F(m.TouchSeconds(90))} |");
        return s.ToString();
    }

    // 홈 팀만 카드를 쓸 때와 안 쓸 때의 차이 (같은 대진·같은 시드)
    // rules = 0: 예전 비교 기준 (역할 기반만, AI 감독 없음). 그 밖에는 그 규칙 판 시즌의 GameSetup과 같은 설정 (Season.BuildSetup)
    private static GameSetup Setup(Team home, Team away, ulong seed, TacticPlan? plan, int rules)
    {
        if (rules <= 0) return new GameSetup(home, away, seed, plan, roleBasedPlay: true);
        return new GameSetup(home, away, seed, plan, homeAiCoach: plan == null, awayAiCoach: true,
            roleBasedPlay: rules >= SeasonRules.RoleBasedPlay, blockOutOfBounds: rules >= SeasonRules.PlayStyles,
            quarterlyCoaching: rules >= SeasonRules.QuarterlyCoaching, foulManagement: rules >= SeasonRules.FoulManagement,
            slumpRelief: rules >= SeasonRules.SlumpRelief, inboundPasses: rules >= SeasonRules.InboundPass,
            spatialBalance12: rules >= SeasonRules.SpatialBalance, lastShotsAndDeepThrees: rules >= SeasonRules.LastShots,
            quarterSpread: rules >= SeasonRules.QuarterSpread, catchFirst: rules >= SeasonRules.CatchFirst, nbaSubs: rules >= SeasonRules.CatchFirst,
            passTravel: rules >= SeasonRules.PassTravel, lowerInjuries: rules >= SeasonRules.PassTravel,
            reactiveDefense: rules >= SeasonRules.PassTravel, reboundCarom: rules >= SeasonRules.PassTravel,
            bodySpacing: rules >= SeasonRules.PassTravel, inertia: rules >= SeasonRules.PassTravel,
            matchups: rules >= SeasonRules.PassTravel, shotSense: rules >= SeasonRules.PassTravel,
            staminaInjuryCare: rules >= SeasonRules.VeteranCare, tacticBalance19: rules >= SeasonRules.TacticBalance,
            stoppageInbounds: rules >= SeasonRules.TacticBalance, timeoutInbounds: rules >= SeasonRules.TimeoutInbounds,
            driveFinish: rules >= SeasonRules.DriveFinish, rimFinishRates: rules >= SeasonRules.RimFinishRates,
            paintZones: rules >= SeasonRules.PaintZones, threeBalance: rules >= SeasonRules.ThreeBalance,
            positionRoles: rules >= SeasonRules.PositionRoles, heaveStats: rules >= SeasonRules.HeaveStats,
            freeThrowLane: rules >= SeasonRules.FreeThrowLane, skillMoves: rules >= SeasonRules.FreeThrowLane);
    }

    private static string CardTable(League league, int games, ulong seed, int rules)
    {
        int n = league.Teams.Count;
        var s = new StringBuilder();
        s.AppendLine();
        s.AppendLine($"### 작전 카드 효과 (홈 팀이 전·후반 사용, 카드 없을 때와의 차이, {games}경기)");
        s.AppendLine();
        s.AppendLine("| 카드 | 승률 차 (기존) | 승률 차 (신규) | 득실 차 (기존) | 득실 차 (신규) |");
        s.AppendLine("|---|---:|---:|---:|---:|");

        (double win, double margin) Measure(Func<GameSetup, GameResult> sim, TacticPlan plan)
        {
            int wins = 0;
            long margin = 0;
            for (int i = 0; i < games; i++)
            {
                int home = i % n;
                int away = (home + 1 + (i / n) % (n - 1)) % n;
                GameResult r = sim(Setup(league.Teams[home], league.Teams[away], seed * 100_003 + (ulong)i, plan, rules));
                if (r.HomeWon) wins++;
                margin += r.HomeScore - r.AwayScore;
            }
            return (100.0 * wins / games, (double)margin / games);
        }

        (double win, double margin) legacyBase = Measure(GameSimulator.Simulate, TacticPlan.None);
        (double win, double margin) spatialBase = Measure(SpatialSimulator.Simulate, TacticPlan.None);
        foreach (TacticCard card in TacticCatalog.All)
        {
            TacticPlan plan = TacticPlan.WholeGame(card.Id);
            (double win, double margin) a = Measure(GameSimulator.Simulate, plan);
            (double win, double margin) b = Measure(SpatialSimulator.Simulate, plan);
            s.AppendLine($"| {card.Name} | {Signed(a.win - legacyBase.win)} | {Signed(b.win - spatialBase.win)} | {Signed(a.margin - legacyBase.margin)} | {Signed(b.margin - spatialBase.margin)} |");
        }
        return s.ToString();
    }

    private static string Signed(double v) => (v >= 0 ? "+" : "") + F(v);

    private static string Format(int games, int teams, ulong seed, Tally a, Tally b, SpatialDiagnostics d)
    {
        var s = new StringBuilder();
        s.AppendLine($"대상: {games}경기, {teams}개 팀, 시드 {seed} (두 엔진에 같은 대진·같은 시드)");
        s.AppendLine();
        s.AppendLine("### 경기 기록 (누적 기록은 양 팀 합계)");
        s.AppendLine();
        s.AppendLine("| 항목 | 기존 | 신규 | 차이 |");
        s.AppendLine("|---|---:|---:|---:|");
        Sum(s, "득점", a.Stats.Points, b.Stats.Points);
        Sum(s, "공격 횟수", a.Stats.Possessions, b.Stats.Possessions);
        Sum(s, "야투 시도", a.Stats.Fga, b.Stats.Fga);
        Row(s, "야투율 %", a.Stats.FgPct, b.Stats.FgPct);
        Sum(s, "3점 시도", a.Stats.Tpa, b.Stats.Tpa);
        Row(s, "3점 비중 %", a.Stats.ThreeRate, b.Stats.ThreeRate);
        Row(s, "3점 성공률 %", a.Stats.ThreePct, b.Stats.ThreePct);
        Row(s, "골밑 슛 (파울 포함)", (double)a.RimShots / games, (double)b.RimShots / games);
        Row(s, "중거리 슛 (파울 포함)", (double)a.MidShots / games, (double)b.MidShots / games);
        Row(s, "속공 슛", (double)a.BreakShots / games, (double)b.BreakShots / games);
        Sum(s, "자유투 시도", a.Stats.Fta, b.Stats.Fta);
        Row(s, "자유투 성공률 %", a.Stats.FtPct, b.Stats.FtPct);
        Sum(s, "턴오버", a.Stats.Turnovers, b.Stats.Turnovers);
        Sum(s, "리바운드", a.Stats.OffRebounds + a.Stats.DefRebounds, b.Stats.OffRebounds + b.Stats.DefRebounds);
        Sum(s, "공격 리바운드", a.Stats.OffRebounds, b.Stats.OffRebounds);
        Sum(s, "어시스트", a.Stats.Assists, b.Stats.Assists);
        Sum(s, "스틸", a.Stats.Steals, b.Stats.Steals);
        Sum(s, "블록", a.Stats.Blocks, b.Stats.Blocks);
        Sum(s, "파울", a.Stats.Fouls, b.Stats.Fouls);
        Row(s, "홈 승률 %", a.Stats.HomeWinPct, b.Stats.HomeWinPct);
        Row(s, "전력 높은 팀 승률 %", a.BetterWinPct, b.BetterWinPct);
        Row(s, "평균 점수 차", (double)a.AbsMargin / games, (double)b.AbsMargin / games);
        Row(s, "20점 차 이상 경기 %", 100.0 * a.BlowoutGames / games, 100.0 * b.BlowoutGames / games);
        Row(s, "연장 경기 %", 100.0 * a.Stats.OvertimeGames / games, 100.0 * b.Stats.OvertimeGames / games);
        Row(s, "경기 최다 득점 선수", (double)a.TopScorerPoints / games, (double)b.TopScorerPoints / games);
        Row(s, "교체 (경기당)", (double)a.Subs / games, (double)b.Subs / games);
        Row(s, "부상 (경기당)", (double)a.Injuries / games, (double)b.Injuries / games);
        s.AppendLine();

        s.AppendLine("### 포지션별 36분 기록 (기존 → 신규)");
        s.AppendLine();
        s.AppendLine("| 포지션 | 득점 | 리바운드 | 어시스트 | 스틸 | 블록 | 턴오버 | 3점 시도 |");
        s.AppendLine("|---|---|---|---|---|---|---|---|");
        foreach (Position p in Positions.All)
        {
            s.Append("| ").Append(p);
            foreach (char stat in "prasbtx")
            {
                s.Append(" | ").Append(F(a.Per36(p, stat))).Append(" → ").Append(F(b.Per36(p, stat)));
            }
            s.AppendLine(" |");
        }
        s.AppendLine();

        s.AppendLine("### 속도");
        s.AppendLine();
        s.AppendLine("| 항목 | 기존 | 신규 |");
        s.AppendLine("|---|---:|---:|");
        double msA = (double)a.Milliseconds / games, msB = (double)b.Milliseconds / games;
        s.AppendLine($"| 한 경기 (ms) | {F2(msA)} | {F2(msB)} |");
        s.AppendLine($"| 82경기 시즌 {SeasonGames}경기 (초) | {F2(msA * SeasonGames / 1000)} | {F2(msB * SeasonGames / 1000)} |");
        s.AppendLine();

        s.AppendLine("### 8ft 이상 빈 상황 판단 (신규만, 기존은 위치가 결과에 쓰이지 않아 측정 불가)");
        s.AppendLine();
        s.AppendLine("프런트코트 슛 거리(28ft 이내)에서 공 가진 선수와 가장 가까운 수비가 8ft 이상 떨어진 상황입니다. 경기 막판 앞선 팀이 시간을 끄는 상황은 뺐습니다.");
        s.AppendLine();
        s.AppendLine("| 항목 | 값 |");
        s.AppendLine("|---|---:|");
        s.AppendLine($"| 빈 상황 (경기당) | {F((double)d.OpenEpisodes / games)} |");
        s.AppendLine($"| 그대로 슛 | {Pct(d.OpenEpisodesShot, d.OpenEpisodes)} |");
        s.AppendLine($"| 패스 | {Pct(d.OpenEpisodesPassed, d.OpenEpisodes)} |");
        s.AppendLine($"| 돌파 | {Pct(d.OpenEpisodesDrove, d.OpenEpisodes)} |");
        s.AppendLine($"| 판단 전에 끝남 (수비가 붙음, 공을 잃음 등) | {Pct(d.OpenEpisodesOther, d.OpenEpisodes)} |");
        s.AppendLine($"| **슛을 안 한 빈도** (패스·돌파 포함) | **{Pct(d.OpenEpisodes - d.OpenEpisodesShot, d.OpenEpisodes)}** |");
        s.AppendLine($"| 0.5초 단위로 그냥 기다린 비율 | {Pct(d.OpenHoldTicks, d.OpenTicks)} |");
        s.AppendLine($"| 그중 쏠 만한 슛(기대 득점 1.0점 이상)이었던 상황 (경기당) | {F((double)d.GoodOpenEpisodes / games)} |");
        s.AppendLine($"| **쏠 만한 슛인데 안 쏜 빈도** | **{Pct(d.GoodOpenEpisodes - d.GoodOpenShots, d.GoodOpenEpisodes)}** |");
        s.AppendLine();

        s.AppendLine("### 수비 거리별 성공률 (신규: 위치가 결과를 바꾸는지 확인)");
        s.AppendLine();
        s.AppendLine("| 슛 | 2ft 미만 | 2~4ft | 4~8ft | 8ft 이상 |");
        s.AppendLine("|---|---:|---:|---:|---:|");
        foreach (ShotKind kind in new[] { ShotKind.Rim, ShotKind.Mid, ShotKind.Three })
        {
            s.Append("| ").Append(kind == ShotKind.Rim ? "골밑" : kind == ShotKind.Mid ? "중거리" : "3점");
            for (int bucket = 0; bucket < SpatialDiagnostics.ContestBuckets; bucket++)
            {
                long att = d.Attempts(kind, bucket), made = d.Makes(kind, bucket);
                s.Append(" | ").Append(att == 0 ? "-" : $"{F(100.0 * made / att)}% ({F((double)att / games)})");
            }
            s.AppendLine(" |");
        }
        s.AppendLine();
        s.AppendLine("괄호는 경기당 시도(양 팀 합계)입니다.");
        s.AppendLine();

        s.AppendLine("### 움직임 (신규, 경기당)");
        s.AppendLine();
        s.AppendLine("| 패스 | 찔러 넣는 패스 | 돌파 | 스크린 | 컷인 | 도움 수비 | 속공 슛 |");
        s.AppendLine("|---:|---:|---:|---:|---:|---:|---:|");
        s.AppendLine($"| {P(d.Passes, games)} | {P(d.LeadPasses, games)} | {P(d.Drives, games)} | {P(d.Screens, games)} | {P(d.Cuts, games)} | {P(d.HelpRotations, games)} | {P(d.FastBreakShots, games)} |");
        s.AppendLine();
        s.AppendLine("| V컷 | 백도어 | 빈 공간 이동 | 공 없는 스크린 시도 | 드리블 탐색 | 잽 |");
        s.AppendLine("|---:|---:|---:|---:|---:|---:|");
        s.AppendLine($"| {P(d.VCuts, games)} | {P(d.Backdoors, games)} | {P(d.Relocates, games)} | {P(d.OffBallScreens, games)} | {P(d.Probes, games)} | {P(d.Jabs, games)} |");
        s.AppendLine();
        s.AppendLine("### 좌표 규칙 (신규, 경기당)");
        s.AppendLine();
        s.AppendLine("| 3초 바이올레이션 | 3초 전에 페인트 탈출 | 차징 | 노 차지 존 수비자 파울 | 블록 후 라인 밖 | 블록 후 코트 안 | 스크린 스위치 | 속공 뒤 매치업 교환 |");
        s.AppendLine("|---:|---:|---:|---:|---:|---:|---:|---:|");
        s.AppendLine($"| {P2(d.ThreeSeconds, games)} | {P(d.PaintExits, games)} | {P2(d.Charges, games)} | {P2(d.NoChargeFouls, games)} | {P2(d.BlocksOut, games)} | {P2(d.BlocksLoose, games)} | {P(d.Switches, games)} | {P(d.CrossMatches, games)} |");
        s.AppendLine();
        s.AppendLine("| 백코트 바이올레이션 | 하프라인 앞 뒷걸음 | 수비에 막힌 3초 | 페인트 출구 막힘 | 페이크 돌파 | 페이크에 속음 |");
        s.AppendLine("|---:|---:|---:|---:|---:|---:|");
        s.AppendLine($"| {P2(d.Backcourts, games)} | {P2(d.BackOffs, games)} | {P2(d.ThreeSecondsJammed, games)} | {P2(d.PaintJams, games)} | {P(d.Feints, games)} | {P(d.FeintBites, games)} |");
        s.AppendLine();
        s.AppendLine("### 속공 전개 (신규, 경기당. 괄호는 그 상황에서 뛴 비율)");
        s.AppendLine();
        s.AppendLine("| 속공 | 수적 우위에서 | 수적 열세에서 | 접음 | 앞이 빈 스틸 | 골대로 질주 | 앞선 동료 패스 |");
        s.AppendLine("|---:|---:|---:|---:|---:|---:|---:|");
        s.AppendLine($"| {P(d.Pushes, games)} | {P(d.PushesAhead, games)} ({Pct(d.PushesAhead, d.PushChancesAhead)}) | {P(d.PushesBehind, games)} ({Pct(d.PushesBehind, d.PushChancesBehind)}) | {P(d.PushCallOffs, games)} | {P2(d.SoloChances, games)} | {P(d.BreakRuns, games)} | {P(d.BreakPasses, games)} |");
        s.AppendLine();
        s.AppendLine("### 더블팀 (신규, 경기당)");
        s.AppendLine();
        s.AppendLine("| 트랩 | 트랩 중 턴오버 | 둘러싸인 틱 비율 | 둘러싸였을 때 패스 비율 | 평소 패스 비율 (틱당) |");
        s.AppendLine("|---:|---:|---:|---:|---:|");
        s.AppendLine($"| {P(d.Traps, games)} | {P2(d.TrapTurnovers, games)} | {Pct(d.DoubledTicks, d.HandlerTicks)} | {Pct(d.DoubledPasses, d.DoubledTicks)} | {Pct(d.Passes, d.HandlerTicks)} |");
        s.AppendLine();
        s.AppendLine("| 빈 골밑 틱 | 그때 밖으로 패스 | 체이스 블록 | 수비 3초 | 수비 페인트 탈출 | 노 차지 슈팅 파울 | 스텝백 | 스텝백 슛 | 페이더어웨이 | 페이스 체인지 | 그에 늦은 수비 | 리드 패스 |");
        s.AppendLine("|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|");
        s.AppendLine($"| {P(d.OpenRimChances, games)} | {P2(d.OpenRimPassOuts, games)} ({Pct(d.OpenRimPassOuts, d.OpenRimChances)}) | {P2(d.ChaseBlocks, games)} | {P2(d.DefensiveThreeSeconds, games)} | {P(d.DefPaintExits, games)} | {P2(d.NoChargeShooting, games)} | {P(d.StepBacks, games)} | {P(d.StepBackShots, games)} | {P(d.Fadeaways, games)} | {P(d.Hesitations, games)} | {P(d.Shakes, games)} | {P(d.LeadPasses, games)} |");
        s.AppendLine();
        s.AppendLine("### 세트 플레이 (신규, 경기당 공격 수. 괄호는 그 플레이에서 나온 슛 중 스타의 몫)");
        s.AppendLine();
        s.AppendLine("| 모션 | 픽앤롤 | 아이솔레이션 | 포스트업 |");
        s.AppendLine("|---:|---:|---:|---:|");
        s.Append("|");
        foreach (SetPlay play in new[] { SetPlay.Motion, SetPlay.PickAndRoll, SetPlay.Isolation, SetPlay.PostUp })
        {
            s.Append($" {P(d.Plays(play), games)} ({Pct(d.PlayStarShots(play), d.PlayShots(play))}) |");
        }
        s.AppendLine();
        return s.ToString();
    }

    private static void Sum(StringBuilder s, string name, double perTeamA, double perTeamB) => Row(s, name, perTeamA * 2, perTeamB * 2);

    private static void Row(StringBuilder s, string name, double a, double b) =>
        s.AppendLine($"| {name} | {F(a)} | {F(b)} | {(b - a >= 0 ? "+" : "")}{F(b - a)} |");

    private static string F(double v) => v.ToString("F1", CultureInfo.InvariantCulture);
    private static string F2(double v) => v.ToString("F2", CultureInfo.InvariantCulture);
    private static string P(long v, int games) => F((double)v / games);

    private static string P2(long v, int games) => ((double)v / games).ToString("F2", CultureInfo.InvariantCulture);
    private static string Pct(long part, long whole) => whole == 0 ? "-" : F(100.0 * part / whole) + "%";
}
