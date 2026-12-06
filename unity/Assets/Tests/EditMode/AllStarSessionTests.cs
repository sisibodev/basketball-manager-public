using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // 육성 모드 올스타전 (2026-11-16): 휴식기 가운데 날이 지나면 발표가 뜨고, 경기는 처음 볼 때 한 번 치러 남겨 두며, 봤으면 다시 뜨지 않는다
    public sealed class AllStarSessionTests
    {
        private static PlayerCareerSession PastAllStarDay()
        {
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 11, 20);
            while (p.Season.AllStars == null && !p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            return p;
        }

        [Test]
        public void AfterTheBreakMiddleDay_TheAnnouncementWaits_AndTheGameIsKeptOnce()
        {
            PlayerCareerSession p = PastAllStarDay();
            Assert.That(p.PendingAllStars, Is.Not.Null);

            GameResult first = p.AllStarResult();
            GameResult again = p.AllStarResult();
            Assert.That(first.Trace, Is.Not.Null, "the game screen can show it");
            Assert.That(again.Hash, Is.EqualTo(first.Hash), "the kept game, not a new one");
            Assert.That(p.Data.AllStarGames.Count, Is.EqualTo(1));
            Assert.That(p.Data.AllStarGames[0].Stage, Is.EqualTo("올스타전"));
        }

        [Test]
        public void SeeingTheAnnouncement_ClosesIt_AndRecordsMySelectionOnce()
        {
            PlayerCareerSession p = PastAllStarDay();
            bool made = p.MadeAllStar;
            string label = $"시즌 {p.Year} {PlayerCareerSession.AllStarLabel}";

            p.SeeAllStars();
            p.SeeAllStars();   // 두 번 봐도 한 번만 남긴다

            Assert.That(p.PendingAllStars, Is.Null);
            Assert.That(p.Data.Awards.Count(a => a == label), Is.EqualTo(made ? 1 : 0));
        }
    }
}
