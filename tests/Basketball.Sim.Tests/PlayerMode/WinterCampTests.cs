using Xunit.Abstractions;
using Basketball.Sim.IO;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.PlayerMode;

// 새 시즌 규칙: 정규 시즌 중간 겨울 훈련 휴식기, 하루마다 쌓이는 훈련 경험치, 포인트 분배로 만드는 선수
public sealed class WinterCampTests(ITestOutputHelper output)
{
    private static readonly TrainingDrill[] ThreeSpecial = { TrainingDrill.ThreeShot, TrainingDrill.MidRangeShot, TrainingDrill.FreeThrowShot };

    [Fact]
    public void Camp_HealsInjuriesThreeGames_ButOldRulesDoNot()
    {
        int HealedBy(int rules)
        {
            League league = TestLeagues.GenerateWithContracts(903);
            var season = Season.Create(league, new SeasonOptions(rulesVersion: rules), 903);
            while (season.Day < season.WinterBreakStart) season.SimulateDay();
            var before = league.Teams.SelectMany(t => t.Roster).Select(p => (p.Id, games: season.InjuryGamesRemaining(p.Id))).Where(x => x.games > SeasonOptions.CampHealGames).ToList();
            Assert.NotEmpty(before);
            while (season.IsWinterBreak(season.Day)) season.SimulateDay();
            return before.Max(x => x.games - season.InjuryGamesRemaining(x.Id));
        }

        Assert.Equal(SeasonOptions.CampHealGames, HealedBy(SeasonRules.CampHealing));
        Assert.Equal(0, HealedBy(SeasonRules.WinterCamp));
    }

    // SG 주 능력치 4개에 15씩
    private static int[] FocusedSg()
    {
        var points = new int[RatingIds.Count];
        points[(int)RatingId.Three] = 15;
        points[(int)RatingId.MidRange] = 15;
        points[(int)RatingId.PerimeterD] = 15;
        points[(int)RatingId.Dribble] = 15;
        return points;
    }

    // 포지션 종합에 반영되는(가중치 2 이상) 능력치에 한 점씩 돌아가며 모든 포인트
    private static int[] Spread(Position position)
    {
        var points = new int[RatingIds.Count];
        int[] keys = Enumerable.Range(0, RatingIds.Count).Where(i => Ovr.WeightOf(position, (RatingId)i) >= 2)
            .OrderByDescending(i => Ovr.WeightOf(position, (RatingId)i)).ToArray();
        for (int left = PlayerCareer.StartPoints, k = 0; left > 0; k++)
        {
            int i = keys[k % keys.Length];
            if (points[i] >= PlayerCareer.MaxPointsPerRating) continue;
            points[i]++;
            left--;
        }
        return points;
    }

    private static (League league, PlayerEntry entry) Career(MyPlayerSpec spec, ulong seed = 903)
    {
        League league = TestLeagues.GenerateWithContracts(seed);
        return (league, PlayerCareer.Enter(league, spec, seed));
    }

    [Fact]
    public void Schedule_TakesAWeekOff_AtTheMidpoint_OnlyUnderTheNewRules()
    {
        League league = TestLeagues.GenerateWithContracts(11);
        Season now = Season.Create(league, new SeasonOptions(gamesPerTeam: 20), 11);
        Season old = Season.Create(TestLeagues.GenerateWithContracts(11), new SeasonOptions(gamesPerTeam: 20, rulesVersion: SeasonRules.Legacy), 11);

        Assert.Equal(20, now.WinterBreakStart);
        Assert.Equal(27, now.WinterBreakEnd);
        Assert.DoesNotContain(now.Schedule, g => now.IsWinterBreak(g.Day));
        Assert.Equal(now.Schedule.Count / 2, now.Schedule.Count(g => g.Day < now.WinterBreakStart));
        Assert.Equal(old.Schedule.Select(g => (g.HomeId, g.AwayId)), now.Schedule.Select(g => (g.HomeId, g.AwayId)));   // 대진은 같고 날짜만 밀린다

        Assert.Equal(-1, old.WinterBreakStart);
        Assert.False(old.IsWinterBreak(20));
    }

    [Fact]
    public void Save_KeepsItsRules_AndAnOldSaveLoadsWithTheOldRules()
    {
        League league = TestLeagues.GenerateWithContracts(12);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20), 12);
        for (int i = 0; i < 25; i++) s.SimulateDay();

        SeasonSave save = SaveGameFile.FromJson(SaveGameFile.ToJson(new SaveGame { Version = SaveGame.CurrentVersion, Season = s.CreateSave() })).Season;
        Assert.Equal(SeasonRules.Current, save.RulesVersion);
        Season restored = Season.Restore(save, league.Rules);
        Assert.Equal(s.RegularSeasonScores, restored.RegularSeasonScores);
        Assert.True(restored.Options.HasWinterBreak);

        Assert.Equal(SeasonRules.Legacy, new SeasonSave().RulesVersion);   // 이 칸이 없는 옛 세이브
    }

    [Fact]
    public void Drills_GrowEveryDay_AndEightTimesFasterInCamp_StyleOnlyWhenIPlay()
    {
        Player me = PlayerCareer.Preview(new MyPlayerSpec("", "강", Position.SG, FocusedSg()), 1);
        int[] day = GameGrowth.DrillExpPerDay(me, ThreeSpecial, 100, 100);
        int[] camp = GameGrowth.DrillExpPerDay(me, ThreeSpecial, GameGrowth.WinterCampPct, 100);
        int perGame = GameGrowth.PerGame(TrainingDrills.SingleExp, me, true, 100);

        Assert.Equal(perGame / 2, day[(int)RatingId.Three]);   // 82경기 = 164일: 하루는 경기당 훈련의 절반
        Assert.Equal(day[(int)RatingId.Three] * 8, camp[(int)RatingId.Three]);
        Assert.Equal(0, day[(int)RatingId.Block]);
        Assert.All(GameGrowth.StyleExpPerGame(me, TacticCardId.ThreePointFocus, played: false, 100), e => Assert.Equal(0, e));
        Assert.Contains(GameGrowth.StyleExpPerGame(me, TacticCardId.ThreePointFocus, played: true, 100), e => e > 0);
    }

    [Fact]
    public void Camp_AddsAWeekOfEightfoldTraining_WithNoGames()
    {
        var (league, entry) = Career(new MyPlayerSpec("", "강", Position.SG, FocusedSg()));
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 20, myPlayerId: entry.Player.Id, myDrills: ThreeSpecial), 903);
        while (s.Day < s.WinterBreakStart) s.SimulateDay();

        Player before = league.FindPlayer(entry.Player.Id)!;
        long bank = Bank(before, s.MyGrowthCarry);
        var games = new List<GameResult>();
        while (s.Day < s.WinterBreakEnd) games.AddRange(s.SimulateDay());
        Player after = league.FindPlayer(entry.Player.Id)!;

        Assert.Empty(games);
        int daily = GameGrowth.DrillExpPerDay(before, ThreeSpecial, GameGrowth.WinterCampPct, 100)[(int)RatingId.Three];
        Assert.Equal(bank + 7L * daily, Bank(after, s.MyGrowthCarry, before));
        Assert.True(after.Ratings[RatingId.Three] > before.Ratings[RatingId.Three], "a camp week of special drills raises the rating");
    }

    // 3점에 쌓인 경험치 총량: 게이지 + (from 이후 오른 점수만큼의 게이지 비용)
    private static long Bank(Player p, IReadOnlyList<int> carry, Player? from = null)
    {
        long total = carry[(int)RatingId.Three];
        for (int v = (from ?? p).Ratings[RatingId.Three]; v < p.Ratings[RatingId.Three]; v++) total += (long)GameGrowth.ExpCost(v) * GameGrowth.ExpUnit;
        return total;
    }

    [Fact]
    public void Points_AreCheckedPerRatingAndInTotal()
    {
        var tooMuch = new int[RatingIds.Count];
        tooMuch[0] = PlayerCareer.MaxPointsPerRating + 1;
        Assert.Throws<ArgumentOutOfRangeException>(() => new MyPlayerSpec("", "강", Position.SG, tooMuch));
        var overTotal = Enumerable.Repeat(PlayerCareer.MaxPointsPerRating, RatingIds.Count).ToArray();
        Assert.Throws<ArgumentOutOfRangeException>(() => new MyPlayerSpec("", "강", Position.SG, overTotal));
        Assert.Throws<ArgumentException>(() => new MyPlayerSpec("", "강", Position.SG, new int[3]));
    }

    [Theory]
    [InlineData(Position.PG)]
    [InlineData(Position.SG)]
    [InlineData(Position.SF)]
    [InlineData(Position.PF)]
    [InlineData(Position.C)]
    public void SpendingAllPoints_StartsAroundSeventy_OnTheScreen(Position position)
    {
        Player base0 = PlayerCareer.Base(position, null, 3);
        int[] points = Spread(position);
        Player me = PlayerCareer.Preview(new MyPlayerSpec("", "강", position, points), 3);

        output.WriteLine($"{position}: base {Ovr.Scale(base0.Ovr)}, spread {Ovr.Scale(me.Ovr)}");
        Assert.Equal(PlayerCareer.BaseRating, Ovr.Scale(base0.Ovr));
        Assert.All(base0.Ratings.ToArray(), v => Assert.Equal(PlayerCareer.BaseRating, v));   // 포지션과 상관없이 모든 능력치가 같다
        Assert.InRange(Ovr.Scale(me.Ovr), 60, 74);
        for (int i = 0; i < RatingIds.Count; i++) Assert.Equal(Math.Min(RatingIds.Max, base0.Ratings[(RatingId)i] + points[i]), me.Ratings[(RatingId)i]);
    }

    [Fact]
    public void TwoSeasonsOfTraining_ReachAboutEighty_ThenGrowthSlows()
    {
        var (league, entry) = Career(new MyPlayerSpec("", "강", Position.SG, Spread(Position.SG)));
        int id = entry.Player.Id;
        TrainingDrill[] drills = { TrainingDrill.ShootingTotal, TrainingDrill.ShootingTotal, TrainingDrill.PlaymakingTotal };
        int start = Ovr.Scale(entry.Player.Ovr);

        Season s = Season.Create(league, new SeasonOptions(myPlayerId: id, myDrills: drills), 903);
        var shown = new List<int> { start };
        for (int year = 0; year < 3; year++)
        {
            s.SimulateToEnd();
            Player now = league.FindPlayer(id)!;
            shown.Add(Ovr.Scale(now.Ovr));
            output.WriteLine($"year {year + 1}: OVR {Ovr.Scale(now.Ovr)} | " + string.Join(", ", Enum.GetValues<RatingId>().Select(r => $"{r} {now.Ratings[r]}")));
            Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: 7 + (ulong)year);
            off.RunToEnd();
            s = off.StartNextSeason(new SeasonOptions(myPlayerId: id, myGrowthCarry: s.MyGrowthCarry, myDrills: drills));
        }

        output.WriteLine($"shown OVR by year: {string.Join(" -> ", shown)}");
        Assert.InRange(shown[2], 70, 78);                          // 2년 차가 끝나면 종합 75 안팎 (경기 결과에 따라 원래 값 ±1 = 표시 ±2)
        Assert.True(shown[3] - shown[2] < shown[1] - shown[0], $"growth slows after year two: {string.Join(" -> ", shown)}");
    }
}
