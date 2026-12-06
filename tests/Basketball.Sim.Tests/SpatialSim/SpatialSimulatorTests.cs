using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Tests.SpatialSim;

public sealed class SpatialSimulatorTests
{
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 8);

    private static GameSetup Setup(ulong seed, int home = 0, int away = 1, TacticPlan? homePlan = null, bool injuries = true,
        bool ai = false, IEnumerable<int>? unavailable = null) =>
        new GameSetup(League.Teams[home], League.Teams[away], seed, homePlan, injuries: injuries, homeAiCoach: ai, awayAiCoach: ai, unavailable: unavailable);

    private static GameResult Play(ulong seed, int home = 0, int away = 1) => SpatialSimulator.Simulate(Setup(seed, home, away));

    public static IEnumerable<object[]> Seeds => Enumerable.Range(1, 30).Select(i => new object[] { (ulong)i });

    [Fact]
    public void SameSeed_ProducesIdenticalGame()
    {
        GameResult a = Play(424242);
        GameResult b = Play(424242);

        Assert.Equal(a.Hash, b.Hash);
        Assert.Equal(a.Events.Count, b.Events.Count);
        Assert.Equal(a.HomeScore, b.HomeScore);
    }

    [Fact]
    public void DifferentSeeds_ProduceDifferentGames()
    {
        var hashes = Enumerable.Range(1, 20).Select(i => Play((ulong)i).Hash).ToHashSet();
        Assert.Equal(20, hashes.Count);
    }

    [Fact]
    public void ParallelSimulation_IsStillDeterministic()
    {
        var expected = Enumerable.Range(1, 40).Select(i => Play((ulong)i).Hash).ToArray();
        var actual = new ulong[40];

        Parallel.For(0, 40, i => actual[i] = Play((ulong)(i + 1)).Hash);

        Assert.Equal(expected, actual);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void BoxScore_IsInternallyConsistent(ulong seed)
    {
        GameResult r = Play(seed);

        foreach (TeamBox box in new[] { r.Home, r.Away })
        {
            Assert.Equal(box.Fgm * 2 + box.Tpm + box.Ftm, box.Points);
            Assert.Equal(box.Points, box.PeriodPoints.Sum());
            Assert.Equal(r.Periods, box.PeriodPoints.Count);
            Assert.Equal(5 * r.GameLengthDs, box.Lines.Sum(l => l.TimeDs));
            Assert.Equal(5, box.Lines.Count(l => l.Started));

            foreach (PlayerLine l in box.Lines)
            {
                Assert.InRange(l.Fgm, 0, l.Fga);
                Assert.InRange(l.Tpm, 0, l.Tpa);
                Assert.InRange(l.Tpa, 0, l.Fga);
                Assert.InRange(l.Ftm, 0, l.Fta);
                Assert.InRange(l.TimeDs, 0, r.GameLengthDs);
                Assert.InRange(l.Pf, 0, 6);
            }
        }

        int margin = r.HomeScore - r.AwayScore;
        Assert.Equal(5 * margin, r.Home.Lines.Sum(l => l.PlusMinus));
        Assert.Equal(-5 * margin, r.Away.Lines.Sum(l => l.PlusMinus));
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Events_AreChronological_AndReproduceTheScore(ulong seed)
    {
        GameResult r = Play(seed);

        int[] points = new int[2];
        int lastTime = 0;
        foreach (GameEvent e in r.Events)
        {
            Assert.True(e.TimeDs >= lastTime, $"event time went backwards at {e.Type}");
            lastTime = e.TimeDs;
            if (e.Type == GameEventType.Shot && e.Made) points[e.Team] += e.Shot == ShotKind.Three ? 3 : 2;
            if (e.Type == GameEventType.FreeThrow && e.Made) points[e.Team] += 1;
        }

        Assert.Equal(r.HomeScore, points[0]);
        Assert.Equal(r.AwayScore, points[1]);
        Assert.Equal(r.GameLengthDs, lastTime);
    }

    [Theory]
    [MemberData(nameof(Seeds))]
    public void Events_MatchEveryBoxScoreColumn(ulong seed)
    {
        GameResult r = Play(seed);

        foreach (int side in new[] { GameResult.HomeSide, GameResult.AwaySide })
        {
            foreach (PlayerLine l in r.Box(side).Lines)
            {
                int id = l.Player.Id;
                List<GameEvent> mine = r.Events.Where(e => e.Team == side && e.PlayerId == id).ToList();
                Assert.Equal(l.Fgm, mine.Count(e => e.Type == GameEventType.Shot && e.Made));
                Assert.Equal(l.Tpm, mine.Count(e => e.Type == GameEventType.Shot && e.Made && e.Shot == ShotKind.Three));
                Assert.Equal(l.Fta, mine.Count(e => e.Type == GameEventType.FreeThrow));
                Assert.Equal(l.Ftm, mine.Count(e => e.Type == GameEventType.FreeThrow && e.Made));
                Assert.Equal(l.Orb, mine.Count(e => e.Type == GameEventType.Rebound && e.Offensive));
                Assert.Equal(l.Drb, mine.Count(e => e.Type == GameEventType.Rebound && !e.Offensive));
                Assert.Equal(l.Tov, mine.Count(e => e.Type == GameEventType.Turnover));
                Assert.Equal(l.Stl, mine.Count(e => e.Type == GameEventType.Steal));
                Assert.Equal(l.Blk, mine.Count(e => e.Type == GameEventType.Block));
                // 테크니컬과 수비 3초(팀 테크니컬)는 개인 파울이 아니다
                Assert.Equal(l.Pf, mine.Count(ReplayTimeline.IsPersonalFoul));
                // 어시스트는 패스 이벤트에서 나온다: 패스 수를 넘을 수 없다
                Assert.True(l.Ast <= mine.Count(e => e.Type == GameEventType.Pass));
            }
        }
    }

    [Fact]
    public void Games_NeverEndTied_AndOvertimeHappensSometimes()
    {
        var results = Enumerable.Range(1, 300).Select(i => Play((ulong)i, i % 8, (i + 3) % 8)).ToList();

        Assert.All(results, r => Assert.NotEqual(r.HomeScore, r.AwayScore));
        Assert.All(results, r => Assert.True(r.Periods >= 4));
        Assert.Contains(results, r => r.Periods > 4);
    }

    [Fact]
    public void Trace_IsOptional_AndDoesNotChangeTheGame()
    {
        GameResult plain = Play(99);
        GameResult traced = SpatialSimulator.Run(Setup(99), new SpatialOptions { RecordTrace = true }).Result;

        Assert.Null(plain.Trace);
        Assert.Equal(plain.Hash, traced.Hash);

        SpatialTrace trace = traced.Trace!;
        Assert.True(trace.FrameCount > 1000);
        Assert.Contains(Enumerable.Range(0, trace.FrameCount), f => trace.BallHolderId(f) == 0); // 슛이 떠 있는 동안
        Assert.Contains(Enumerable.Range(0, trace.FrameCount), f => trace.BallHolderId(f) != 0);
        int last = 0;
        for (int f = 0; f < trace.FrameCount; f++)
        {
            Assert.True(trace.TimeDs(f) >= last);
            last = trace.TimeDs(f);
            for (int side = 0; side < 2; side++)
            {
                for (int slot = 0; slot < 5; slot++)
                {
                    Assert.InRange(trace.X(f, side, slot), -Court.SideX, Court.SideX);
                    Assert.InRange(trace.Y(f, side, slot), Court.BaselineY, Court.FarBaselineY);
                }
            }
        }
    }

    [Fact]
    public void Trace_BallFollowsTheHolder_AndLandsInsideTheCourtWhenInTheAir()
    {
        SpatialTrace trace = SpatialSimulator.Run(Setup(99), new SpatialOptions { RecordTrace = true }).Result.Trace!;
        int airFrames = 0;

        for (int f = 0; f < trace.FrameCount; f++)
        {
            int holder = trace.BallHolderId(f);
            if (holder == 0)
            {
                airFrames++;
                // 블록된 공은 라인을 넘을 수 있지만 라인 바로 밖까지만 그린다
                Assert.InRange(trace.BallX(f), -Court.SideX - SpatialTuning.BlockOutMargin, Court.SideX + SpatialTuning.BlockOutMargin);
                Assert.InRange(trace.BallY(f), Court.BaselineY - SpatialTuning.BlockOutMargin, Court.FarBaselineY + SpatialTuning.BlockOutMargin);
                continue;
            }
            // 테크니컬 자유투는 수비 팀 선수가 쥘 수도 있다
            int side = trace.OffenseSide(f);
            int slot = Enumerable.Range(0, 5).FirstOrDefault(s => trace.PlayerId(f, side, s) == holder, -1);
            if (slot < 0)
            {
                side = 1 - side;
                slot = Enumerable.Range(0, 5).First(s => trace.PlayerId(f, side, s) == holder);
            }
            Assert.Equal(trace.X(f, side, slot), trace.BallX(f));
            Assert.Equal(trace.Y(f, side, slot), trace.BallY(f));
        }
        Assert.True(airFrames > 0);
    }

    [Fact]
    public void Trace_EventCount_MarksWhichEventsHappenBetweenFrames()
    {
        GameResult r = SpatialSimulator.Run(Setup(99), new SpatialOptions { RecordTrace = true }).Result;
        SpatialTrace trace = r.Trace!;

        int previous = 0;
        for (int f = 0; f < trace.FrameCount; f++)
        {
            int count = trace.EventCount(f);
            Assert.InRange(count, previous, r.Events.Count);
            for (int e = previous; e < count; e++) Assert.True(r.Events[e].TimeDs <= trace.TimeDs(f));
            previous = count;
        }

        // 공이 뜬 첫 프레임 바로 앞에는 슛이나 자유투가 있다
        for (int f = 1; f < trace.FrameCount; f++)
        {
            if (trace.BallHolderId(f) != 0 || trace.BallHolderId(f - 1) == 0) continue;
            IEnumerable<GameEvent> between = r.Events.Skip(trace.EventCount(f - 1)).Take(trace.EventCount(f) - trace.EventCount(f - 1));
            Assert.Contains(between, e => e.Type == GameEventType.Shot || e.Type == GameEventType.FreeThrow);
        }
    }

    [Fact]
    public void LegacyResult_HasNoTrace()
    {
        Assert.Null(GameSimulator.Simulate(Setup(1)).Trace);
    }

    [Fact]
    public void Result_WorksWithArchiveSummaryAndReplayTimeline()
    {
        GameResult r = Play(5);

        Assert.Equal(r.Hash, GameArchive.Restore(GameArchive.Capture(r)).Hash);
        Assert.NotNull(GameSummary.Build(r).Mvp);
        ReplayTimeline timeline = ReplayTimeline.Build(r);
        Assert.Equal(r.HomeScore, timeline.Frames[timeline.Frames.Count - 1].HomeScore);
        Assert.Equal(r.AwayScore, timeline.Frames[timeline.Frames.Count - 1].AwayScore);
    }

    [Fact]
    public void AiCoach_CallsTimeouts_AndGameStaysDeterministic()
    {
        var games = Enumerable.Range(1, 30).Select(i => SpatialSimulator.Simulate(Setup((ulong)i, ai: true))).ToList();

        Assert.Contains(games, r => r.Events.Any(e => e.Type == GameEventType.Timeout));
        Assert.Equal(games[0].Hash, SpatialSimulator.Simulate(Setup(1, ai: true)).Hash);
    }

    [Fact]
    public void Injuries_FollowTheSetup()
    {
        var off = Enumerable.Range(1, 40).Select(i => SpatialSimulator.Simulate(Setup((ulong)i, injuries: false))).ToList();
        Assert.All(off, r => Assert.Empty(r.Injuries));

        int missing = League.Teams[0].Roster[0].Id;
        GameResult result = SpatialSimulator.Simulate(Setup(3, unavailable: new[] { missing }));
        PlayerLine line = result.Home.Lines.Single(l => l.Player.Id == missing);
        Assert.True(line.OutInjured);
        Assert.Equal(0, line.TimeDs);
    }

    [Fact]
    public void TacticCards_MoveTheStatsTheWayTheySay()
    {
        StatsSummary baseline = Run(TacticPlan.None);
        StatsSummary three = Run(TacticPlan.WholeGame(TacticCardId.ThreePointFocus));
        StatsSummary tempo = Run(TacticPlan.WholeGame(TacticCardId.TempoDown));

        Assert.True(three.Tpa > baseline.Tpa, $"three focus {three.Tpa:F1} vs {baseline.Tpa:F1}");
        Assert.True(tempo.Turnovers < baseline.Turnovers, $"tempo down {tempo.Turnovers:F1} vs {baseline.Turnovers:F1}");

        static StatsSummary Run(TacticPlan plan)
        {
            var s = new StatsSummary();
            for (int i = 1; i <= 150; i++) s.Add(SpatialSimulator.Simulate(Setup((ulong)i, homePlan: plan)));
            return s;
        }
    }

    [Fact]
    public void DefenderDistance_ChangesShooting()
    {
        var d = new SpatialDiagnostics();
        for (int i = 1; i <= 150; i++) d.Add(SpatialSimulator.Run(Setup((ulong)i)).Diagnostics);

        double Pct(ShotKind kind, int bucket) => 100.0 * d.Makes(kind, bucket) / Math.Max(1, d.Attempts(kind, bucket));
        Assert.True(Pct(ShotKind.Three, 3) > Pct(ShotKind.Three, 1), "wide open threes go in more than contested ones");
        Assert.True(Pct(ShotKind.Rim, 3) > Pct(ShotKind.Rim, 0), "open layups go in more than contested ones");
    }

    [Fact]
    public void WideOpenGoodShots_AreUsuallyTaken()
    {
        var d = new SpatialDiagnostics();
        for (int i = 1; i <= 100; i++) d.Add(SpatialSimulator.Run(Setup((ulong)i)).Diagnostics);

        Assert.True(d.GoodOpenEpisodes > 500);
        double notTaken = 100.0 * (d.GoodOpenEpisodes - d.GoodOpenShots) / d.GoodOpenEpisodes;
        Assert.True(notTaken < 25, $"good open shots not taken: {notTaken:F1}%");
    }

    [Fact]
    public void League_StaysNearTheLegacyAverages()
    {
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0), 11);
        var s = new StatsSummary();
        for (int i = 0; i < 300; i++)
        {
            s.Add(SpatialSimulator.Simulate(Basketball.Sim.Tests.Game.CalibrationTests.RandomMatchup(league, 11, i)));
        }

        // 팀당 경기당 기준 (기존: 득점 109, 공격 101, 야투 46.5%, 3점 비중 38%, 턴오버 14)
        Assert.InRange(s.Points, 100, 118);
        Assert.InRange(s.Possessions, 94, 108);
        Assert.InRange(s.FgPct, 43, 50);
        Assert.InRange(s.ThreeRate, 32, 44);
        Assert.InRange(s.Turnovers, 11, 18);
        Assert.InRange(s.OffRebounds + s.DefRebounds, 42, 56);
    }

    [Fact]
    public void Court_Isqrt_IsExactAcrossTheWholeCourtRange()
    {
        for (int v = 0; v <= 1_300_000; v += 37)
        {
            int root = Court.Isqrt(v);
            Assert.True(root * root <= v && (root + 1) * (root + 1) > v, $"isqrt({v}) = {root}");
        }
    }

    [Fact]
    public void Court_KindAndZone_FollowTheLines()
    {
        Assert.Equal(ShotKind.Rim, Court.KindAt(10, 30));
        Assert.Equal(ShotKind.Mid, Court.KindAt(0, 180));
        Assert.Equal(ShotKind.Three, Court.KindAt(0, 240));
        Assert.Equal(ShotKind.Three, Court.KindAt(225, 20));
        Assert.Equal(ShotKind.Mid, Court.KindAt(200, 20));
        Assert.Equal(CourtZone.LeftCorner, Court.ZoneAt(-225, 20));
        Assert.Equal(CourtZone.TopOfKey, Court.ZoneAt(0, 250));
        Assert.Equal(CourtZone.Backcourt, Court.ZoneAt(0, 500));
    }

    [Fact]
    public void Court_ToSegment_MeasuresThePassingLane()
    {
        Assert.Equal(30, Court.ToSegment(0, 0, 100, 0, 50, 30));
        Assert.Equal(50, Court.ToSegment(0, 0, 100, 0, -50, 0));
    }
}
