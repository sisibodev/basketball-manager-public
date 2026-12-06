using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Tests.Game;

// 경기 다양화: 공격자 파울·테크니컬·플래그런트, 원맨 속공·앨리웁, 쿼터 막판 슛(버저비터), 능력치 성향(슛 종류·턴오버)
public sealed class PlayVarietyTests
{
    private const int Games = 150;
    private static readonly Lazy<(League league, List<GameResult> results)> Played = new(() =>
    {
        League league = TestLeagues.Generate(21);
        var results = new List<GameResult>();
        for (int i = 0; i < Games; i++) results.Add(GameSimulator.Simulate(CalibrationTests.RandomMatchup(league, 21, i)));
        return (league, results);
    });

    private static IEnumerable<GameEvent> AllEvents => Played.Value.results.SelectMany(r => r.Events);

    [Fact]
    public void EveryNewPlay_ShowsUp()
    {
        var styles = AllEvents.Where(e => e.Style != PlayStyle.None).GroupBy(e => e.Style).ToDictionary(g => g.Key, g => g.Count());
        // 3초·노 차지 존·블록 아웃·백코트는 좌표가 있어야 판정하므로 위치 기반 시뮬에서만 나온다 (SpatialRulesTests)
        PlayStyle[] spatialOnly = { PlayStyle.ThreeSeconds, PlayStyle.NoCharge, PlayStyle.BlockedOut, PlayStyle.Backcourt, PlayStyle.ThreeSecondsJammed, PlayStyle.ChaseBlock, PlayStyle.DefensiveThreeSeconds, PlayStyle.StepBack, PlayStyle.Fadeaway, PlayStyle.LeadPass, PlayStyle.DeepThree, PlayStyle.Layup, PlayStyle.CloseShot, PlayStyle.Putback, PlayStyle.Floater, PlayStyle.Hook, PlayStyle.SideStep, PlayStyle.EuroStep, PlayStyle.DropStep, PlayStyle.Handoff, PlayStyle.Turnaround };
        foreach (PlayStyle s in spatialOnly) Assert.False(styles.ContainsKey(s), $"{s} must not appear in the legacy sim");
        foreach (PlayStyle s in Enum.GetValues<PlayStyle>().Where(s => s != PlayStyle.None && !spatialOnly.Contains(s)))
        {
            Assert.True(styles.GetValueOrDefault(s) > 0, $"{s} never happened in {Games} games");
        }
        // 버저비터(들어간 것)는 드물다: 몇 경기에 한 번
        int buzzerMakes = AllEvents.Count(e => e.Style == PlayStyle.BuzzerBeater && e.Made);
        Assert.InRange(buzzerMakes / (double)Games, 0.02, 0.4);
    }

    [Fact]
    public void Charges_ArePersonalFouls_TechnicalsAreNot()
    {
        foreach (GameResult r in Played.Value.results)
        {
            foreach (PlayerLine l in r.Home.Lines.Concat(r.Away.Lines))
            {
                int fouls = r.Events.Count(e => e.Type == GameEventType.Foul && e.PlayerId == l.Player.Id && e.Style != PlayStyle.Technical);
                Assert.Equal(fouls, l.Pf);
            }
        }
    }

    [Fact]
    public void Technical_GivesOneFreeThrow_Flagrant_TwoAndTheBall()
    {
        foreach (GameResult r in Played.Value.results)
        {
            var ev = r.Events;
            for (int i = 0; i < ev.Count; i++)
            {
                GameEvent e = ev[i];
                if (e.Type != GameEventType.Foul || (e.Style != PlayStyle.Technical && e.Style != PlayStyle.Flagrant)) continue;
                int count = e.Style == PlayStyle.Technical ? 1 : 2;
                // 이 파울로 퇴장하면 교체가 먼저 나오고 자유투가 이어진다
                if (ev[i + 1].Type == GameEventType.Substitution && ev[i + 1].OtherId == e.PlayerId) i++;
                for (int k = 1; k <= count; k++)
                {
                    Assert.Equal(GameEventType.FreeThrow, ev[i + k].Type);
                    Assert.Equal(e.OtherId, ev[i + k].PlayerId);
                    Assert.NotEqual(e.Team, ev[i + k].Team);
                }
                if (e.Style == PlayStyle.Flagrant)
                {
                    // 자유투 뒤에도 같은 팀이 공격을 잇는다: 다음 공격 이벤트는 자유투를 쏜 팀의 것
                    GameEvent nextPlay = ev.Skip(i + count + 1).First(x => x.Type is GameEventType.Pass or GameEventType.Shot or GameEventType.Turnover
                        or GameEventType.Foul or GameEventType.PeriodEnd);
                    if (nextPlay.Type is GameEventType.Pass or GameEventType.Shot or GameEventType.Turnover) Assert.Equal(ev[i + 1].Team, nextPlay.Team);
                }
            }
        }
    }

    [Theory]
    [InlineData(CourtZone.TopOfKey, 0)]
    [InlineData(CourtZone.RightWing, 1)]
    [InlineData(CourtZone.LeftElbow, 3)]
    [InlineData(CourtZone.LeftCorner, 4)]
    [InlineData(CourtZone.Paint, 4)]
    public void StealLocation_DecidesHowManyDefendersAreBack(CourtZone zone, int back)
    {
        Assert.Equal(back, FastBreakRules.DefendersBack(zone));
        Assert.Equal(back, FastBreakRules.BackSlots(zone, loserSlot: 4, players: 5).Count);
    }

    [Fact]
    public void BackSlots_StartWithTheGuards_AndSkipThePlayerWhoLostTheBall()
    {
        Assert.Equal(new[] { 0 }, FastBreakRules.BackSlots(CourtZone.LeftWing, 1, 5));
        Assert.Equal(new[] { 0, 1, 2 }, FastBreakRules.BackSlots(CourtZone.LeftElbow, 3, 5));
        Assert.Equal(new[] { 0, 1, 3, 4 }, FastBreakRules.BackSlots(CourtZone.LeftCorner, 2, 5));
    }

    [Theory]
    [InlineData(0, 70, 70, 0, true)]    // 복귀 수비 없음
    [InlineData(0, 50, 70, 0, false)]   // 뺏긴 선수가 20 빠르면 따라붙는다
    [InlineData(0, 51, 70, 0, true)]
    [InlineData(1, 70, 70, 70, true)]   // 복귀 수비수와 같거나 빠르다
    [InlineData(1, 69, 70, 70, false)]  // 2대1
    [InlineData(2, 99, 40, 40, false)]  // 수비가 많으면 혼자 못 끝낸다
    public void OneManBreak_DependsOnTheDefendersAndSpeed(int back, int stealer, int loser, int backSpeed, bool expected)
    {
        Assert.Equal(expected, FastBreakRules.IsOneManBreak(back, stealer, loser, backSpeed));
    }

    [Fact]
    public void FastBreaks_FollowTheStealLocation()
    {
        int top = 0, topBreaks = 0, deep = 0, deepBreaks = 0, deepSolo = 0;
        foreach (GameResult r in Played.Value.results)
        {
            var ev = r.Events;
            for (int i = 0; i < ev.Count; i++)
            {
                if (ev[i].Type != GameEventType.Steal) continue;
                GameEvent shot = ev.Skip(i + 1).TakeWhile(e => e.Type != GameEventType.Turnover && e.Type != GameEventType.Rebound)
                    .FirstOrDefault(e => e.Type == GameEventType.Shot);
                bool isBreak = shot.Type == GameEventType.Shot && shot.FastBreak;
                if (ev[i].Zone == CourtZone.TopOfKey)
                {
                    top++;
                    if (isBreak) topBreaks++;
                }
                else if (FastBreakRules.DefendersBack(ev[i].Zone) >= 2)
                {
                    deep++;
                    if (isBreak) deepBreaks++;
                    if (isBreak && shot.Style == PlayStyle.OneManBreak) deepSolo++;
                }
            }
        }
        Assert.True(topBreaks * deep > deepBreaks * top * 2, $"top {topBreaks}/{top}, deep {deepBreaks}/{deep}");
        Assert.Equal(0, deepSolo);
    }

    [Fact]
    public void OneManBreak_IsTheStealerAlone_AlleyOop_IsAnAssistedMadeRim()
    {
        foreach (GameResult r in Played.Value.results)
        {
            var ev = r.Events;
            for (int i = 0; i < ev.Count; i++)
            {
                GameEvent e = ev[i];
                if (e.Style == PlayStyle.OneManBreak)
                {
                    Assert.Equal(ShotKind.Rim, e.Shot);
                    GameEvent steal = ev.Take(i).Last(x => x.Type == GameEventType.Steal);
                    Assert.Equal(steal.PlayerId, e.PlayerId);
                    Assert.NotEqual(GameEventType.Pass, ev[i - 1].Type);
                }
                if (e.Style == PlayStyle.AlleyOop)
                {
                    Assert.True(e.Made);
                    Assert.Equal(ShotKind.Rim, e.Shot);
                    Assert.Equal(GameEventType.Pass, ev[i - 1].Type);
                    Assert.Equal(e.PlayerId, ev[i - 1].OtherId);
                }
            }
        }
    }

    [Fact]
    public void QuarterEndShots_AreBuzzerShots_AndLateOnesOnlyToTieOrWin()
    {
        foreach (GameResult r in Played.Value.results)
        {
            int[] score = new int[2];
            int periodStart = 0;
            foreach (GameEvent e in r.Events)
            {
                if (e.Type == GameEventType.PeriodStart) periodStart = e.TimeDs;
                int left = SimTuning.PeriodLengthDs(e.Period) - (e.TimeDs - periodStart);
                if (e.Type == GameEventType.Shot)
                {
                    if (left == 0) Assert.Equal(PlayStyle.BuzzerBeater, e.Style);
                    if (e.Style == PlayStyle.BuzzerBeater)
                    {
                        Assert.Equal(0, left);
                        int margin = score[e.Team] - score[1 - e.Team];
                        if (e.Period >= SimTuning.RegulationPeriods) Assert.InRange(margin, -SimTuning.BuzzerTieMargin, 0);
                    }
                    if (e.Made) score[e.Team] += e.Shot == ShotKind.Three ? 3 : 2;
                }
                if (e.Type == GameEventType.FreeThrow && e.Made) score[e.Team]++;
            }
        }
    }

    [Fact]
    public void Tendencies_FollowRatings()
    {
        (League league, List<GameResult> _) = Played.Value;
        var players = league.Teams.SelectMany(t => t.Roster).ToDictionary(p => p.Id);
        var shots = AllEvents.Where(e => e.Type == GameEventType.Shot && players.ContainsKey(e.PlayerId)).ToList();
        double ThreeShare(Func<int, bool> band)
        {
            var mine = shots.Where(e => band(players[e.PlayerId].Ratings[RatingId.Three])).ToList();
            return mine.Count(e => e.Shot == ShotKind.Three) / (double)mine.Count;
        }
        double low = ThreeShare(r => r < 50), high = ThreeShare(r => r >= 70);
        Assert.True(high - low > 0.3, $"three share {low:P0} (<50) vs {high:P0} (70+)");

        // 턴오버: 핸들링이 낮을수록 공을 잡았을 때 잃는 비율이 높다
        int Handling(Player p) => (p.Ratings[RatingId.Dribble] + p.Ratings[RatingId.Pass] + p.Ratings[RatingId.IQ]) / 3;
        var touches = AllEvents.Where(e => (e.Type == GameEventType.Shot || e.Type == GameEventType.Turnover) && players.ContainsKey(e.PlayerId)).ToList();
        double TovRate(Func<int, bool> band)
        {
            var mine = touches.Where(e => band(Handling(players[e.PlayerId]))).ToList();
            return mine.Count(e => e.Type == GameEventType.Turnover) / (double)mine.Count;
        }
        double clumsy = TovRate(h => h < 50), safe = TovRate(h => h >= 70);
        Assert.True(clumsy > safe + 0.02, $"turnover rate {clumsy:P1} (<50) vs {safe:P1} (70+)");
    }
}
