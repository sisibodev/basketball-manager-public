using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;

namespace Basketball.Sim.Tests.Replay;

public sealed class ReplayTimelineTests
{
    private static GameResult Game(ulong seed)
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        return GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed));
    }

    [Fact]
    public void SpatialShots_NameTheirMove_InTheFeed()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        var texts = new List<(GameEvent e, string text)>();
        for (ulong seed = 1; seed <= 6; seed++)
        {
            GameResult r = Basketball.Sim.SpatialSim.SpatialSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed));
            ReplayTimeline t = ReplayTimeline.Build(r);
            texts.AddRange(t.Frames.Where(f => f.Event.Type == GameEventType.Shot || f.Event.Type == GameEventType.Block).Select(f => (f.Event, f.Text!)));
        }

        Assert.All(texts.Where(x => x.e.Style == PlayStyle.StepBack), x => Assert.Contains("스텝백", x.text));
        Assert.All(texts.Where(x => x.e.Style == PlayStyle.Fadeaway), x => Assert.Contains("페이더어웨이", x.text));
        Assert.All(texts.Where(x => x.e.Style == PlayStyle.AlleyOop), x => Assert.Contains(x.e.Made ? "앨리웁 덩크 성공" : "앨리웁 덩크 실패", x.text));
        Assert.Contains(texts, x => x.e.Style == PlayStyle.StepBack || x.e.Style == PlayStyle.Fadeaway);
        Assert.Contains(texts, x => x.text.Contains("풋백"));
        Assert.All(texts.Where(x => x.e.Type == GameEventType.Block && x.e.Style == PlayStyle.ChaseBlock), x => Assert.Contains("체이스다운 블록", x.text));
        Assert.Contains(texts, x => x.e.Style == PlayStyle.ChaseBlock);
        // 덩크가 아닌 골밑 슛은 마무리 종류 이름: 레이업·골밑슛·풋백슛 (앨리웁은 제 이름). 판 27 이하 경기는 이벤트로 어림한다 (RimFinishes)
        var rims = texts.Where(x => x.e.Type == GameEventType.Shot && x.e.Shot == ShotKind.Rim && !x.e.Dunk && x.e.Style == PlayStyle.None).ToList();
        Assert.NotEmpty(rims);
        Assert.All(rims, x => Assert.True(x.text.Contains("레이업") || x.text.Contains("골밑슛") || x.text.Contains("풋백슛"), x.text));
        Assert.Contains(rims, x => x.text.Contains(x.e.Made ? "레이업 성공" : "레이업 실패"));
        Assert.Contains(rims, x => x.text.Contains("골밑슛"));
    }

    // 앨리웁으로 들어간 슛은 바로 앞 패스가 "높이 띄운다 … 앨리웁 패스" 줄로, 슛은 "앨리웁 덩크" 줄로 나온다
    [Fact]
    public void AlleyOops_ShowThePassAndTheDunk_InTheFeed()
    {
        League league = LeagueGenerator.Generate(TestLeagues.Parody, new LeagueOptions(0), 7);
        int lobs = 0;
        for (int g = 0; g < 120 && lobs < 3; g++)
        {
            int n = league.Teams.Count, home = g % n, away = (home + 1) % n;
            GameResult r = GameSimulator.Simulate(new GameSetup(league.Teams[home], league.Teams[away], 7UL + (ulong)g, roleBasedPlay: true));
            ReplayTimeline t = ReplayTimeline.Build(r);
            for (int i = 0; i < t.Frames.Count; i++)
            {
                GameEvent e = t.Frames[i].Event;
                string? text = t.Frames[i].Text;
                if (e.Type == GameEventType.Pass && text != null)
                {
                    Assert.Contains("앨리웁 패스", text);
                    Assert.Contains("높이 띄운다", text);
                    lobs++;
                }
                if (e.Type == GameEventType.Shot && e.Style == PlayStyle.AlleyOop && e.Made && t.AssisterOf(i) != 0)
                    Assert.Contains(t.Frames.Take(i), f => f.Event.Type == GameEventType.Pass && f.Text != null && f.Event.OtherId == e.PlayerId);
            }
        }
        Assert.True(lobs > 0, "alley-oop passes show in the feed");
    }

    // 중계가 찾은 어시스트는 박스 스코어의 어시스트와 같다 (두 엔진 모두). 성공 슛 줄에 "(누구 어시스트)"가 붙는다
    [Fact]
    public void Assists_InTheFeed_MatchTheBoxScore()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        for (ulong seed = 1; seed <= 4; seed++)
        {
            foreach (GameResult r in new[]
            {
                GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed)),
                Basketball.Sim.SpatialSim.SpatialSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed)),
            })
            {
                ReplayTimeline t = ReplayTimeline.Build(r);
                var counted = new Dictionary<int, int>();
                for (int i = 0; i < t.Frames.Count; i++)
                {
                    int by = t.AssisterOf(i);
                    if (by == 0) continue;
                    counted[by] = counted.GetValueOrDefault(by) + 1;
                    Assert.Contains("어시스트)", t.Frames[i].Text);
                }
                foreach (var line in r.Home.Lines.Concat(r.Away.Lines))
                {
                    Assert.Equal(line.Ast, counted.GetValueOrDefault(line.Player.Id));
                }
            }
        }
    }

    // 개인 파울(박스 스코어 PF·6개 퇴장)은 테크니컬과 수비 3초만 뺀다. 경기 중 실시간 기록판(LiveBox)이 같은 판정을 쓴다
    [Theory]
    [InlineData(PlayStyle.None, true)]
    [InlineData(PlayStyle.Charge, true)]
    [InlineData(PlayStyle.Flagrant, true)]
    [InlineData(PlayStyle.NoCharge, true)]
    [InlineData(PlayStyle.Technical, false)]
    [InlineData(PlayStyle.DefensiveThreeSeconds, false)]
    public void IsPersonalFoul_SkipsOnlyTechnicalsAndDefensiveThreeSeconds(PlayStyle style, bool personal)
    {
        Assert.Equal(personal, ReplayTimeline.IsPersonalFoul(new GameEvent(100, 1, GameEventType.Foul, 0, 7, 8, style: style)));
        Assert.False(ReplayTimeline.IsPersonalFoul(new GameEvent(100, 1, GameEventType.Turnover, 0, 7, style: style)));
    }

    // 이벤트를 공용 판정(IsPersonalFoul·CountsForShooter·AssisterOf)으로 다시 세면 최종 박스 스코어와 같다 (두 엔진, 최신 규칙 위치 기반 시뮬 포함)
    [Fact]
    public void SharedStatRules_RecountTheBoxScore()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        int fouledMisses = 0;
        for (ulong seed = 1; seed <= 6; seed++)
        {
            foreach (GameResult r in new[]
            {
                GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], seed)),
                Basketball.Sim.SpatialSim.SpatialSimulator.Simulate(LatestSpatialSetup(league, seed)),
            })
            {
                ReplayTimeline t = ReplayTimeline.Build(r);
                var pf = new Dictionary<int, int>();
                var fga = new Dictionary<int, int>();
                var tpa = new Dictionary<int, int>();
                var ast = new Dictionary<int, int>();
                for (int i = 0; i < t.Frames.Count; i++)
                {
                    GameEvent e = t.Frames[i].Event;
                    if (ReplayTimeline.IsPersonalFoul(e)) pf[e.PlayerId] = pf.GetValueOrDefault(e.PlayerId) + 1;
                    if (e.Type == GameEventType.Shot && t.IsFouledMiss(i)) fouledMisses++;
                    if (t.CountsForShooter(i))
                    {
                        fga[e.PlayerId] = fga.GetValueOrDefault(e.PlayerId) + 1;
                        if (e.Shot == ShotKind.Three) tpa[e.PlayerId] = tpa.GetValueOrDefault(e.PlayerId) + 1;
                    }
                    int by = t.AssisterOf(i);
                    if (by != 0) ast[by] = ast.GetValueOrDefault(by) + 1;
                }
                foreach (PlayerLine line in r.Home.Lines.Concat(r.Away.Lines))
                {
                    int id = line.Player.Id;
                    Assert.Equal(line.Pf, pf.GetValueOrDefault(id));
                    Assert.Equal(line.Fga, fga.GetValueOrDefault(id));
                    Assert.Equal(line.Tpa, tpa.GetValueOrDefault(id));
                    Assert.Equal(line.Ast, ast.GetValueOrDefault(id));
                }
            }
        }
        Assert.True(fouledMisses > 0, "some missed shots drew a shooting foul");
    }

    // 실패 슛에 붙은 슈팅 파울만 해당: 들어간 슛(앤드원)·슛이 아닌 이벤트·범위 밖 번호는 아니다
    [Fact]
    public void IsFouledMiss_IsOnlyForMissedShots()
    {
        League league = TestLeagues.Generate(77, teamCount: 4);
        ReplayTimeline t = ReplayTimeline.Build(Basketball.Sim.SpatialSim.SpatialSimulator.Simulate(LatestSpatialSetup(league, 3)));
        for (int i = 0; i < t.Frames.Count; i++)
        {
            GameEvent e = t.Frames[i].Event;
            if (e.Type != GameEventType.Shot || e.Made) Assert.False(t.IsFouledMiss(i));
        }
        Assert.False(t.IsFouledMiss(-1));
        Assert.False(t.IsFouledMiss(t.Frames.Count - 1));
    }

    // 최신 규칙 판의 위치 기반 시뮬 설정 (육성 모드 경기와 같은 규칙)
    private static GameSetup LatestSpatialSetup(League league, ulong seed) =>
        new GameSetup(league.Teams[(int)(seed % 4)], league.Teams[(int)((seed + 1) % 4)], seed,
            homeAiCoach: true, awayAiCoach: true, roleBasedPlay: true, blockOutOfBounds: true, quarterlyCoaching: true, foulManagement: true, slumpRelief: true,
            inboundPasses: true, spatialBalance12: true, lastShotsAndDeepThrees: true, quarterSpread: true, catchFirst: true, nbaSubs: true,
            passTravel: true, lowerInjuries: true, reactiveDefense: true, reboundCarom: true, bodySpacing: true, inertia: true,
            matchups: true, shotSense: true, staminaInjuryCare: true, tacticBalance19: true, stoppageInbounds: true,
            coachStyleBonus: true, timeoutInbounds: true, driveFinish: true, rimFinishRates: true, paintZones: true, threeBalance: true, positionRoles: true, heaveStats: true);

    [Fact]
    public void FinalFrame_HasTheFinalScore()
    {
        GameResult r = Game(1);
        ReplayTimeline t = ReplayTimeline.Build(r);

        ReplayFrame last = t.Frames[^1];
        Assert.Equal(r.HomeScore, last.HomeScore);
        Assert.Equal(r.AwayScore, last.AwayScore);
        Assert.Equal(r.Events.Count, t.Frames.Count);
    }

    [Fact]
    public void FiveDistinctPlayersPerSide_AlwaysFromThatTeam()
    {
        GameResult r = Game(2);
        ReplayTimeline t = ReplayTimeline.Build(r);

        foreach (ReplayFrame f in t.Frames)
        {
            for (int side = 0; side < 2; side++)
            {
                IReadOnlyList<int> court = f.OnCourt(side);
                Assert.Equal(5, court.Distinct().Count());
                Assert.All(court, id => Assert.Equal(side, t.SideOf(id)));
            }
        }
    }

    [Fact]
    public void SubstitutionEvents_SwapThePlayerOnCourt()
    {
        ReplayTimeline t = ReplayTimeline.Build(Game(3));
        var subs = t.Frames.Where(f => f.Event.Type == GameEventType.Substitution).ToList();

        Assert.NotEmpty(subs);
        Assert.All(subs, f =>
        {
            Assert.Contains(f.Event.PlayerId, f.OnCourt(f.Event.Team));
            Assert.DoesNotContain(f.Event.OtherId, f.OnCourt(f.Event.Team));
        });
    }

    [Fact]
    public void IndexAt_FindsTheLatestFrameAtOrBeforeATime()
    {
        ReplayTimeline t = ReplayTimeline.Build(Game(4));

        for (int i = 0; i < t.Frames.Count; i += 37)
        {
            int idx = t.IndexAt(t.Frames[i].TimeDs);
            Assert.Equal(t.Frames[i].TimeDs, t.Frames[idx].TimeDs);
            Assert.True(idx + 1 == t.Frames.Count || t.Frames[idx + 1].TimeDs > t.Frames[i].TimeDs);
        }
        Assert.Equal(t.Frames.Count - 1, t.IndexAt(int.MaxValue));
    }

    [Fact]
    public void QuarterStartsAndClock_AreConsistent()
    {
        ReplayTimeline t = ReplayTimeline.Build(Game(5));

        Assert.Equal(0, t.PeriodStartDs(1));
        Assert.Equal(SimTuning.QuarterDs * 2, t.PeriodStartDs(3));
        Assert.All(t.Frames, f => Assert.InRange(f.ClockDs, 0, SimTuning.QuarterDs));
        Assert.Contains(t.Frames, f => f.Text != null && f.Text.Contains("성공"));
    }

    [Fact]
    public void PlayByPlay_IsKorean_ForEveryKindOfEvent()
    {
        ReplayTimeline t = ReplayTimeline.Build(Game(5));
        string[] texts = t.Frames.Where(f => f.Text != null).Select(f => f.Text!).ToArray();

        Assert.Contains("1쿼터 시작", texts);
        Assert.Contains("4쿼터 종료", texts);
        Assert.Contains(texts, s => s.EndsWith("3점슛 성공") || s.EndsWith("3점슛 실패"));
        Assert.Contains(texts, s => s.Contains("리바운드"));
        Assert.Contains(texts, s => s.StartsWith("교체: "));
        Assert.DoesNotContain(texts, s => s.Contains("makes") || s.Contains("misses") || s.Contains("rebound"));
        Assert.Equal("연장1", ReplayTimeline.PeriodLabel(5));
    }

    [Fact]
    public void AndOne_IsNamed_OnTheMadeShotAndTheFoul_ButNotOnMissedShots()
    {
        int andOnes = 0;
        for (ulong seed = 1; seed <= 5; seed++)
        {
            ReplayTimeline t = ReplayTimeline.Build(Game(seed));
            for (int i = 0; i + 1 < t.Frames.Count; i++)
            {
                ReplayFrame shot = t.Frames[i], foul = t.Frames[i + 1];
                if (shot.Event.Type != GameEventType.Shot || foul.Event.Type != GameEventType.Foul || !foul.Event.Offensive || foul.TimeDs != shot.TimeDs) continue;
                if (shot.Event.Made)
                {
                    andOnes++;
                    Assert.EndsWith("· 앤드원", shot.Text);
                    Assert.Contains("앤드원 자유투)", foul.Text);
                }
                else
                {
                    Assert.DoesNotContain("앤드원", shot.Text);
                    Assert.DoesNotContain("앤드원", foul.Text);
                }
            }
        }
        Assert.True(andOnes > 0, "five games should have an and-one");
    }

    [Fact]
    public void FoulText_NamesTheKind_AndCountsTeamFoulsPerQuarter()
    {
        ReplayTimeline t = ReplayTimeline.Build(Game(4));
        var fouls = new int[2];
        int shooting = 0, common = 0;
        foreach (ReplayFrame f in t.Frames)
        {
            if (f.Event.Type == GameEventType.PeriodStart) fouls[0] = fouls[1] = 0;
            if (f.Event.Type != GameEventType.Foul) continue;
            if (f.Event.Style == PlayStyle.Charge)
            {
                Assert.Contains("공격자 파울 (차징", f.Text);
                continue;
            }
            if (f.Event.Style == PlayStyle.Technical)
            {
                Assert.Contains("테크니컬 파울 (", f.Text);
                continue;
            }
            fouls[f.Event.Team]++;
            if (f.Event.Style == PlayStyle.Flagrant)
            {
                Assert.Contains("플래그런트 파울 (", f.Text);
                continue;
            }
            if (f.Event.Offensive)
            {
                shooting++;
                Assert.Contains("슈팅 파울 (", f.Text);
                Assert.Equal("슈팅 파울", ReplayTimeline.FoulName(f.Event));
                Assert.EndsWith(" 자유투)", f.Text);
                continue;
            }
            common++;
            string label = ReplayTimeline.IsOffBallFoul(f.Event) ? "공 없는 곳 파울 · " : "수비 파울 · ";
            Assert.Contains(label, f.Text);
            Assert.StartsWith(label, ReplayTimeline.FoulName(f.Event));
            Assert.Contains(ReplayTimeline.FoulName(f.Event), f.Text);   // 장면 이름과 중계가 같은 파울 이름을 쓴다
            Assert.Contains($"(팀 파울 {fouls[f.Event.Team]}", f.Text);
            int bonusAt = f.Period > SimTuning.RegulationPeriods ? SimTuning.OvertimeBonusFoulCount : SimTuning.BonusFoulCount;
            Assert.Equal(fouls[f.Event.Team] >= bonusAt, f.Text!.EndsWith(" · 자유투)"));
        }
        Assert.True(shooting > 0 && common > 0, $"shooting {shooting}, common {common}");
    }
}
