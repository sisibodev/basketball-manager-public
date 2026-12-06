using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // 패치로 규칙 판이 올라갔을 때 고르기 (2026-11-17 사용자): 시즌 처음부터 새 규칙 / 지금부터 새 규칙 / 다음 시즌부터.
    // 시즌 첫 경기 전이면 묻지 않고 새 규칙. 옛 판 시즌은 세이브의 규칙 판을 낮춰 만든다
    public sealed class RulesChoiceTests
    {
        private const int OldRules = SeasonRules.AbilityRetirement;

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 11, 20);

        private static void Days(PlayerCareerSession p, int days)
        {
            for (int i = 0; i < days && !p.IsFinished; i++)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
        }

        // 지금 커리어를 옛 규칙 판 세이브로 다시 연다 (옆 파일 기록은 그대로)
        private static PlayerCareerSession Reopen(PlayerCareerSession p, int rules)
        {
            SaveGame save = p.ToSave();
            save.Season.RulesVersion = rules;
            return PlayerCareerSession.FromSave(save, p.Data, UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId));
        }

        [Test]
        public void BeforeTheFirstGame_TheNewRulesComeWithoutAsking()
        {
            PlayerCareerSession p = Reopen(NewCareer(), OldRules);
            Assert.That(p.SeasonRulesVersion, Is.EqualTo(PlayerCareerSession.NewRulesVersion));
            Assert.That(p.RulesChoicePending, Is.False);
        }

        [Test]
        public void MidSeason_AsksOnce_AndNextSeasonKeepsTheOldRules()
        {
            PlayerCareerSession first = NewCareer();
            Days(first, 12);
            PlayerCareerSession p = Reopen(first, OldRules);
            Assert.That(p.RulesChoicePending, Is.True);
            Assert.That(p.CanApplyRulesNow, Is.True);

            p.KeepRulesUntilNextSeason();
            Assert.That(p.RulesChoicePending, Is.False);
            Assert.That(p.SeasonRulesVersion, Is.EqualTo(OldRules));
            Assert.That(Reopen(p, OldRules).RulesChoicePending, Is.False, "the choice is kept in the save");
        }

        [Test]
        public void ApplyNow_KeepsTheDayAndStandings_WithTheNewRules()
        {
            PlayerCareerSession first = NewCareer();
            Days(first, 12);
            PlayerCareerSession p = Reopen(first, OldRules);
            int day = p.Season.Day;
            string standings = string.Join(",", p.Season.Standings.All.Select(r => $"{r.Wins}-{r.Losses}"));

            p.ApplyRulesNow();

            Assert.That(p.SeasonRulesVersion, Is.EqualTo(PlayerCareerSession.NewRulesVersion));
            Assert.That(p.Season.Day, Is.EqualTo(day));
            Assert.That(string.Join(",", p.Season.Standings.All.Select(r => $"{r.Wins}-{r.Losses}")), Is.EqualTo(standings));
            Assert.That(p.RulesChoicePending, Is.False);
            Days(p, 3);   // 바꾼 뒤에도 그대로 진행된다
        }

        [Test]
        public void Restart_GoesBackToTheSeasonStart_MoneyAndAll()
        {
            PlayerCareerSession first = NewCareer();
            long money = first.Data.Money;
            int[] ratings = first.Me.Ratings.ToArray();
            Days(first, 12);
            first.Data.Money -= 1000;   // 시즌 중에 쓴 돈
            Assert.That(first.Data.SeasonGames, Is.GreaterThan(0));
            PlayerCareerSession p = Reopen(first, OldRules);

            p.RestartSeasonWithNewRules();

            Assert.That(p.SeasonRulesVersion, Is.EqualTo(PlayerCareerSession.NewRulesVersion));
            Assert.That(p.Season.Phase, Is.EqualTo(SeasonPhase.Preseason));
            Assert.That(p.Season.Standings.All.All(r => r.Games == 0), Is.True);
            Assert.That(p.Data.Money, Is.EqualTo(money));
            Assert.That(p.Data.SeasonGames, Is.EqualTo(0));
            Assert.That(p.Me.Ratings.ToArray(), Is.EqualTo(ratings));
            Assert.That(p.RulesChoicePending, Is.False);
            Assert.That(p.HasSeasonStartCopy, Is.True, "can restart again later");
            Days(p, 3);
        }

        [Test]
        public void Restart_OnAnOldSave_ForgetsTheSeason_ButKeepsTheMoney()
        {
            PlayerCareerSession first = NewCareer();
            Days(first, 12);
            first.Data.Money -= 1000;
            first.Data.SeasonStartPack = new byte[0];   // 2026-11-17 전에 시작한 시즌
            long money = first.Data.Money;
            PlayerCareerSession p = Reopen(first, OldRules);

            p.RestartSeasonWithNewRules();

            Assert.That(p.Season.Phase, Is.EqualTo(SeasonPhase.Preseason));
            Assert.That(p.Data.Money, Is.EqualTo(money), "money and bought items cannot be rolled back without the season-start copy");
            Assert.That(p.Data.SeasonGames, Is.EqualTo(0));
            Assert.That(p.Data.KeptGames.Any(g => g.When.StartsWith($"시즌 {p.Year} ")), Is.False);
        }
    }
}
