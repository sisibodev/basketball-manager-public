using Basketball.Sim.Core;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Seasons;

public sealed class ScheduleTests
{
    [Theory]
    [InlineData(30, 82)]
    [InlineData(30, 41)]
    [InlineData(30, 20)]
    [InlineData(8, 20)]
    public void EveryTeam_PlaysExactlyItsGames_WithBalancedHomeCourt(int teams, int games)
    {
        var schedule = ScheduleGenerator.Generate(teams, games, new Rng(1));

        Assert.Equal(teams * games / 2, schedule.Count);
        for (int t = 0; t < teams; t++)
        {
            int played = schedule.Count(g => g.HomeId == t || g.AwayId == t);
            int home = schedule.Count(g => g.HomeId == t);
            Assert.Equal(games, played);
            Assert.InRange(home, games / 2 - 1, (games + 1) / 2 + 1);
        }
    }

    [Fact]
    public void EightyTwoGames_MeetEveryOpponentTwoOrThreeTimes()
    {
        var schedule = ScheduleGenerator.Generate(30, 82, new Rng(2));

        for (int a = 0; a < 30; a++)
        {
            for (int b = a + 1; b < 30; b++)
            {
                int meetings = schedule.Count(g => (g.HomeId == a && g.AwayId == b) || (g.HomeId == b && g.AwayId == a));
                Assert.InRange(meetings, 2, 3);
            }
        }
    }

    [Fact]
    public void NoTeam_PlaysTwiceOnTheSameDay_AndBackToBacksExist()
    {
        var schedule = ScheduleGenerator.Generate(30, 82, new Rng(3));
        int backToBacks = 0;

        for (int t = 0; t < 30; t++)
        {
            var days = schedule.Where(g => g.HomeId == t || g.AwayId == t).Select(g => g.Day).OrderBy(d => d).ToList();
            Assert.Equal(days.Count, days.Distinct().Count());
            backToBacks += days.Zip(days.Skip(1), (x, y) => y - x).Count(gap => gap == 1);
        }

        double perTeam = backToBacks / 30.0;
        Assert.InRange(perTeam, 8, 30);
    }

    [Fact]
    public void Games_AreNumberedInDayOrder()
    {
        var schedule = ScheduleGenerator.Generate(30, 82, new Rng(4));

        for (int i = 0; i < schedule.Count; i++)
        {
            Assert.Equal(i, schedule[i].Number);
            if (i > 0) Assert.True(schedule[i].Day >= schedule[i - 1].Day);
        }
    }

    [Fact]
    public void SameSeed_SameSchedule()
    {
        var a = ScheduleGenerator.Generate(30, 82, new Rng(9));
        var b = ScheduleGenerator.Generate(30, 82, new Rng(9));

        Assert.Equal(a, b);
    }

    // 홀수 팀 리그 (1990~95년 27팀, 1995~2004년 29팀): 쉬는 팀을 두고 돌린다
    [Theory]
    [InlineData(27, 82, 1UL)]
    [InlineData(27, 82, 77UL)]
    [InlineData(29, 82, 1UL)]
    [InlineData(29, 82, 77UL)]
    [InlineData(7, 20, 3UL)]
    [InlineData(5, 4, 3UL)]
    [InlineData(3, 10, 3UL)]
    public void OddTeamCount_EveryTeamPlaysExactlyItsGames_WithBalancedHomeCourt(int teams, int games, ulong seed)
    {
        var schedule = ScheduleGenerator.Generate(teams, games, new Rng(seed));

        Assert.Equal(teams * games / 2, schedule.Count);
        for (int t = 0; t < teams; t++)
        {
            int played = schedule.Count(g => g.HomeId == t || g.AwayId == t);
            int home = schedule.Count(g => g.HomeId == t);
            Assert.Equal(games, played);
            Assert.InRange(home, games / 2 - 1, (games + 1) / 2 + 1);
        }
        Assert.All(schedule, g => Assert.NotEqual(g.HomeId, g.AwayId));
        Assert.All(schedule, g => Assert.InRange(g.HomeId, 0, teams - 1));
        Assert.All(schedule, g => Assert.InRange(g.AwayId, 0, teams - 1));
    }

    [Theory]
    [InlineData(27)]
    [InlineData(29)]
    public void OddTeamCount_NoTeamPlaysTwiceOnTheSameDay_AndBackToBacksExist(int teams)
    {
        var schedule = ScheduleGenerator.Generate(teams, 82, new Rng(3));
        int backToBacks = 0;

        for (int t = 0; t < teams; t++)
        {
            var days = schedule.Where(g => g.HomeId == t || g.AwayId == t).Select(g => g.Day).OrderBy(d => d).ToList();
            Assert.Equal(days.Count, days.Distinct().Count());
            backToBacks += days.Zip(days.Skip(1), (x, y) => y - x).Count(gap => gap == 1);
        }

        double perTeam = backToBacks / (double)teams;
        Assert.InRange(perTeam, 8, 30);
    }

    [Theory]
    [InlineData(27)]
    [InlineData(29)]
    public void OddTeamCount_EightyTwoGames_MeetEveryOpponentAtLeastTwice(int teams)
    {
        var schedule = ScheduleGenerator.Generate(teams, 82, new Rng(2));

        for (int a = 0; a < teams; a++)
        {
            for (int b = a + 1; b < teams; b++)
            {
                int meetings = schedule.Count(g => (g.HomeId == a && g.AwayId == b) || (g.HomeId == b && g.AwayId == a));
                Assert.InRange(meetings, 2, 4);
            }
        }
    }

    [Theory]
    [InlineData(27)]
    [InlineData(29)]
    public void OddTeamCount_GamesAreNumberedInDayOrder_AndSameSeedSameSchedule(int teams)
    {
        var a = ScheduleGenerator.Generate(teams, 82, new Rng(4));
        var b = ScheduleGenerator.Generate(teams, 82, new Rng(4));

        Assert.Equal(a, b);
        for (int i = 0; i < a.Count; i++)
        {
            Assert.Equal(i, a[i].Number);
            if (i > 0) Assert.True(a[i].Day >= a[i - 1].Day);
        }
    }

    [Theory]
    [InlineData(30)]
    [InlineData(27)]
    [InlineData(29)]
    public void BreakDays_LeaveAGapInTheMiddle_WithoutChangingTheGames(int teams)
    {
        const int breakDays = 14;
        var plain = ScheduleGenerator.Generate(teams, 82, new Rng(5));
        var withBreak = ScheduleGenerator.Generate(teams, 82, new Rng(5), breakDays);

        Assert.Equal(plain.Count, withBreak.Count);
        var plainGames = plain.Select(g => (g.HomeId, g.AwayId)).ToList();
        var breakGames = withBreak.Select(g => (g.HomeId, g.AwayId)).ToList();
        Assert.Equal(plainGames, breakGames);

        // 휴식기 앞 경기는 날짜가 그대로, 뒤 경기는 breakDays만큼 밀린다
        int shifted = 0;
        for (int i = 0; i < plain.Count; i++)
        {
            int delta = withBreak[i].Day - plain[i].Day;
            Assert.True(delta == 0 || delta == breakDays, $"game {i} moved by {delta}");
            if (delta == breakDays) shifted++;
            if (i > 0 && delta == 0) Assert.Equal(0, withBreak[i - 1].Day - plain[i - 1].Day);
        }
        Assert.InRange(shifted, plain.Count / 3, plain.Count * 2 / 3);

        // 휴식기 동안은 경기가 없다
        var days = withBreak.Select(g => g.Day).Distinct().OrderBy(d => d).ToList();
        int longestGap = days.Zip(days.Skip(1), (x, y) => y - x).Max();
        Assert.True(longestGap > breakDays, $"longest gap {longestGap}");
    }

    [Theory]
    [InlineData(7, 21)]   // 홀수 팀 × 홀수 경기: 경기 수 합이 홀수라 모두 같은 수를 치를 수 없다
    [InlineData(1, 20)]
    [InlineData(0, 20)]
    public void ImpossibleTeamCounts_AreRejected(int teams, int games)
    {
        Assert.Throws<ArgumentException>(() => ScheduleGenerator.Generate(teams, games, new Rng(1)));
    }
}
