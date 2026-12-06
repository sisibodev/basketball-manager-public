using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Sim.SpatialSim;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.SpatialSim;

// 속도 최적화가 결과를 한 점도 바꾸지 않았는지: 2026-11-10 최적화 전에 기록한 경기 해시(박스스코어 + 이벤트)와 좌표 기록의 체크섬,
// 플레이오프까지 치른 짧은 시즌의 모든 경기 해시가 그대로여야 한다
public sealed class SpatialGoldenTests
{
    private readonly ITestOutputHelper _out;

    public SpatialGoldenTests(ITestOutputHelper output) => _out = output;

    // 좌표 기록 전체 (선수 10명·공·공 가진 선수·공격 팀·시각) FNV-1a
    private static ulong TraceSum(SpatialTrace t)
    {
        ulong h = 14695981039346656037UL;
        void Mix(int v)
        {
            h ^= (uint)v;
            h *= 1099511628211UL;
        }
        for (int f = 0; f < t.FrameCount; f++)
        {
            Mix(t.TimeDs(f));
            Mix(t.OffenseSide(f));
            Mix(t.BallHolderId(f));
            Mix(t.BallX(f));
            Mix(t.BallY(f));
            Mix(t.EventCount(f));
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    Mix(t.PlayerId(f, side, slot));
                    Mix(t.X(f, side, slot));
                    Mix(t.Y(f, side, slot));
                }
            }
        }
        return h;
    }

    private static ulong Fold(ulong h, ulong v) => (h ^ v) * 1099511628211UL;

    private static GameSetup Setup(League league, int config, int i, ulong seed) => config switch
    {
        0 => new GameSetup(league.Teams[i % 8], league.Teams[(i + 3) % 8], seed),
        1 => new GameSetup(league.Teams[i % 8], league.Teams[(i + 5) % 8], seed, homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, quarterlyCoaching: true),
        _ => new GameSetup(league.Teams[i % 8], league.Teams[(i + 1) % 8], seed, roleBasedPlay: true, inboundPasses: true),
    };

    [Fact]
    public void Games_AreExactlyTheSameAsBeforeTheSpeedUp()
    {
        League league = TestLeagues.Generate(4242);
        ulong games = 14695981039346656037UL, traces = 14695981039346656037UL;
        for (int config = 0; config < 3; config++)
        {
            for (int i = 0; i < 8; i++)
            {
                SpatialRun run = SpatialSimulator.Run(Setup(league, config, i, (ulong)(90000 + config * 100 + i)), new SpatialOptions { RecordTrace = true });
                games = Fold(games, run.Result.Hash);
                traces = Fold(traces, TraceSum(run.Result.Trace!));
            }
        }
        _out.WriteLine($"games 0x{games:x16} traces 0x{traces:x16}");
        Assert.Equal(GoldenGames, games);
        Assert.Equal(GoldenTraces, traces);
    }

    [Fact]
    public void ShortSeason_ThroughThePlayoffs_IsExactlyTheSameAsBefore()
    {
        ulong sum = 14695981039346656037UL;
        int count = 0;
        Season s = ShortSeason();
        while (s.Phase != SeasonPhase.Completed && count < 2000)
        {
            foreach (GameResult r in s.SimulateDay())
            {
                sum = Fold(sum, r.Hash);
                count++;
            }
        }
        _out.WriteLine($"season 0x{sum:x16} ({count} games)");
        Assert.Equal(SeasonPhase.Completed, s.Phase);
        Assert.Equal(GoldenSeason, sum);
    }

    // 하루를 나눠 치러도 (내 팀 경기 먼저, 나머지는 뒤에서 → FinishDay) 하루씩 다 치른 것과 같다. 그 사이에는 저장하지 못한다
    [Fact]
    public void SplitDays_MyGameFirst_RestInTheBackground_MatchTheWholeDay()
    {
        ulong sum = 14695981039346656037UL;
        int count = 0, split = 0;
        Season s = ShortSeason();
        int myTeam = 0;
        while (s.Phase != SeasonPhase.Completed && count < 2000)
        {
            Season.DayInProgress day = s.BeginDay(myTeam);
            if (!day.IsFinished)
            {
                split++;
                Assert.True(s.DayPending);
                Assert.NotNull(day.Focus);
                Assert.True(day.Focus!.Home.Team.Id == myTeam || day.Focus.Away.Team.Id == myTeam);
                Assert.Throws<InvalidOperationException>(() => s.CreateSave());
                Assert.Throws<InvalidOperationException>(() => s.SimulateDay());
            }
            // 경기 화면이 먼저 쓰는 경기 전·후 컨디션은 하루를 마친 뒤 적히는 값과 같다
            var early = day.Focus?.Home.Lines.Concat(day.Focus.Away.Lines).Select(l => (l.ConditionBeforeBp, l.ConditionAfterBp)).ToList();
            if (early != null) Assert.All(early, c => Assert.True(c.ConditionBeforeBp > 0 && c.ConditionAfterBp > 0));
            IReadOnlyList<GameResult> results = s.FinishDay(day);
            if (early != null) Assert.Equal(early, day.Focus!.Home.Lines.Concat(day.Focus.Away.Lines).Select(l => (l.ConditionBeforeBp, l.ConditionAfterBp)).ToList());
            Assert.False(s.DayPending);
            if (day.Focus != null) Assert.Contains(day.Focus, results);
            foreach (GameResult r in results)
            {
                sum = Fold(sum, r.Hash);
                count++;
            }
        }
        Assert.True(split > 3, $"{split} split days");
        Assert.Equal(GoldenSeason, sum);
    }

    // 플레이오프·플레이인 날도 동시에 돌린다: 한 경기씩 돌린 것과 같아야 한다
    [Fact]
    public void PlayoffDays_PlayedTogether_MatchPlayingThemOneByOne()
    {
        Season together = ShortSeason();
        Season oneByOne = ShortSeason();
        oneByOne.SequentialDays = true;
        int days = 0;
        while (together.Phase != SeasonPhase.Completed && days < 400)
        {
            Assert.Equal(oneByOne.SimulateDay().Select(r => r.Hash), together.SimulateDay().Select(r => r.Hash));
            days++;
        }
        Assert.Equal(SeasonPhase.Completed, oneByOne.Phase);
    }

    // 속도 기록만 남긴다 (판정 없음): 한 스레드로 경기 8개
    [Fact]
    public void Speed_IsPrinted()
    {
        League league = TestLeagues.Generate(4242);
        SpatialSimulator.Run(Setup(league, 1, 0, 1), new SpatialOptions());   // 처음 한 번은 JIT
        var sw = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 0; i < 8; i++) SpatialSimulator.Run(Setup(league, 1, i, (ulong)(70000 + i)), new SpatialOptions { RecordTrace = i == 0 });
        _out.WriteLine($"8 games: {sw.ElapsedMilliseconds} ms ({sw.ElapsedMilliseconds / 8} ms per game)");
    }

    // 기록한 해시는 규칙 판 18 시즌이다 (판 19부터 작전 카드 밸런스가 바뀌어 같은 시드도 다른 경기가 된다)
    private static Season ShortSeason(int rules = SeasonRules.QuickWhileHurt)
    {
        League league = TestLeagues.GenerateWithContracts(2468);
        Player me = league.Teams[0].Roster[0];
        var options = new SeasonOptions(gamesPerTeam: 6, playoffTeamsPerConference: 4, myPlayerId: me.Id, rulesVersion: rules);
        Season s = Season.Create(league, options, 2468);
        s.Start();
        return s;
    }

    // 규칙 판 19 시즌도 플레이오프까지 끝까지 치르고, 같은 시드라도 판 18과 다른 경기가 된다 (작전 카드 밸런스)
    [Fact]
    public void ShortSeason_Rules19_Completes_AndDiffersFromRules18()
    {
        ulong sum = 14695981039346656037UL;
        int count = 0;
        Season s = ShortSeason(SeasonRules.TacticBalance);
        while (s.Phase != SeasonPhase.Completed && count < 2000)
        {
            foreach (GameResult r in s.SimulateDay())
            {
                Assert.InRange(r.HomeScore + r.AwayScore, 120, 340);
                sum = Fold(sum, r.Hash);
                count++;
            }
        }
        Assert.Equal(SeasonPhase.Completed, s.Phase);
        Assert.NotEqual(GoldenSeason, sum);
    }

    // 2026-11-10 최적화 전 (규칙 판 18) 기록
    private const ulong GoldenGames = 0x86f8afa0205fcdf5UL;
    private const ulong GoldenTraces = 0xd75d317d3f443800UL;
    private const ulong GoldenSeason = 0x858676ec560eec2bUL;   // 129경기
}
