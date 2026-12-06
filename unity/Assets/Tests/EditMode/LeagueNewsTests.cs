using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 리그 소식: 시즌 중 트레이드는 그날 소식(홈 띠·사이드바 배지), 오프시즌 FA 계약은 새 시즌 전에 FA 시장 화면에서 하루씩
    public sealed class LeagueNewsTests
    {
        private Camera _camera;

        [SetUp]
        public void SetUp() => _camera = new GameObject("Camera").AddComponent<Camera>();

        [TearDown]
        public void TearDown()
        {
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private static PlayerCareerSession NewCareer(int games) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, games);

        // 20경기 시즌을 끝까지(휴식기 캠프 포함) 진행하고 시상식을 두 번 확인한 커리어 (아직 마무리 전).
        // 두 테스트가 똑같이 굴리므로 한 번만 굴리고 복사본을 쓴다 (TestCareers)
        private static PlayerCareerSession FinishedSeason() => TestCareers.Get("league news parody 1 20 finished", () =>
        {
            PlayerCareerSession p = NewCareer(20);
            while (!p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            return p;
        });

        private static bool Has(Shell shell, string name) => shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == name);

        private static int Count(Shell shell, string prefix) => shell.Canvas.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith(prefix));

        [Test]
        public void AiTrade_ShowsOnHome_ThenTheNewsPage_MarksItSeen()
        {
            PlayerCareerSession p = NewCareer(82);
            while (p.Season.News.Count == 0 && p.Season.Day <= p.Season.TradeDeadlineDay)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            Assert.That(p.Season.News, Is.Not.Empty, "AI teams trade before the deadline");
            Assert.That(p.UnseenNews.Count, Is.GreaterThan(0));

            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.PlayerHome);
            Assert.That(Has(shell, "NewsStrip"), Is.True, "home shows the new-news strip");
            Assert.That(Has(shell, "NewsBadge"), Is.True, "the sidebar counts unseen news");

            shell.Navigate(Page.LeagueNews);
            Assert.That(p.UnseenNews, Is.Empty, "opening the page marks the news seen");
            bool anyBig = p.Season.News.Any(n => n.Big);
            Assert.That(Count(shell, "News "), anyBig ? Is.GreaterThan(0) : Is.EqualTo(0), "big news become cards");
            Assert.That(Count(shell, "SmallNews "), p.Season.News.Any(n => !n.Big) ? Is.GreaterThan(0) : Is.EqualTo(0), "the rest are one-liners");

            var page = (LeagueNewsPage)shell.PageOf(Page.LeagueNews);
            page.PickFilter(2);   // FA 계약만: 시즌 중 AI 트레이드뿐이면 카드가 없다
            Assert.That(Count(shell, "News "), Is.EqualTo(0));

            shell.Navigate(Page.PlayerHome);
            Assert.That(Has(shell, "NewsStrip"), Is.False, "seen news leaves the home");
        }

        private static string[] Texts(Shell shell) => shell.Canvas.GetComponentsInChildren<UnityEngine.UI.Text>().Select(t => t.text).ToArray();

        // 새 시즌 전 오프시즌 소식 순서: 신인 드래프트 → FA 시장 → 은퇴 선수 → 내 선수 홈 (한 번씩)
        [Test]
        public void NewSeason_ShowsTheDraft_ThenTheMarket_ThenTheRetirees_EachOnce()
        {
            PlayerCareerSession p = FinishedSeason();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            if (p.ContractEnding) ((ContractOffersPage)shell.PageOf(Page.ContractOffers)).Sign(true);
            else shell.PlayerFinishSeason();
            if (p.Retired) Assert.Inconclusive("retired");

            Assert.That(p.Data.DraftResults, Is.Not.Empty, "the offseason kept the draft");
            Assert.That(p.Data.Retirements, Is.Not.Empty, "the offseason kept the retirees");
            Assert.That(shell.Current, Is.EqualTo(Page.DraftResults));
            Assert.That(Count(shell, "Prospect "), Is.EqualTo(DraftResultsPage.Prospects), "five prospects and where they went");
            var top = DraftResultsPage.Top(p.Data.DraftResults);
            Assert.That(top.Select(r => r.Pick), Is.Ordered, "the five prospects show in pick order");
            int fifth = p.Data.DraftResults.Select(r => r.Potential).OrderByDescending(x => x).ElementAt(DraftResultsPage.Prospects - 1);
            Assert.That(top.All(r => r.Potential >= fifth), "still the five highest potentials");
            int mine = DraftResultsPage.Mine(p.Data.DraftResults, p.TeamId).Count;
            Assert.That(Count(shell, "Rookie "), Is.EqualTo(Mathf.Min(3, mine)), "my team's rookies on the left");
            Assert.That(Texts(shell), Does.Contain("FA 시장으로"));

            ((DraftResultsPage)shell.PageOf(Page.DraftResults)).Continue();
            Assert.That(p.DraftPending, Is.False);
            Assert.That(shell.Current, Is.EqualTo(Page.FreeAgencyDays));
            var market = (FreeAgencyDaysPage)shell.PageOf(Page.FreeAgencyDays);
            market.ShowAll();
            Assert.That(Texts(shell), Does.Contain("은퇴 소식 보기"));
            market.NextDay();

            Assert.That(shell.Current, Is.EqualTo(Page.Retirees), "the retirees come after the market");
            Assert.That(Count(shell, "Star "), Is.EqualTo(RetireesPage.Stars(p.Data.Retirements).Count));
            Assert.That(Has(shell, "Others"), Is.True);

            // 은퇴 선수 줄을 누르면 은퇴 선수 정보 (커리어 요약 · 시즌별 기록), 닫으면 은퇴 소식으로
            Basketball.Sim.Offseasons.RetiredPlayer gone = p.Data.Retirements[0];
            Assert.That(p.League.FindPlayer(gone.PlayerId), Is.Null, "a retiree has left the league");
            shell.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.name == $"PlayerLink {gone.PlayerId}").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerInfo));
            Assert.That(Texts(shell), Does.Contain("커리어 요약"));
            Assert.That(Texts(shell), Does.Contain("시즌별 기록"));
            shell.ClosePlayerInfo();
            Assert.That(shell.Current, Is.EqualTo(Page.Retirees));

            ((RetireesPage)shell.PageOf(Page.Retirees)).Finish();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
            Assert.That(p.DraftPending || p.FaMarketPending || p.RetireesPending, Is.False, "each page is seen once");

            shell.ReplacePlayer(p);
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome), "not again after a reload");
        }

        // 환생 신인·우리 팀 신인 칩, 명예의 전당·MVP·스타 은퇴 카드, 그 밖의 은퇴 "… N명 더"
        [Test]
        public void DraftAndRetireePages_ShowRebornLegend_OurRookie_AndHallOfFameCards()
        {
            PlayerCareerSession p = NewCareer(20);
            int other = (p.TeamId + 1) % p.League.Teams.Count;
            var draft = Enumerable.Range(1, 8).Select(i => new Basketball.Sim.Offseasons.DraftResult
            {
                Round = 1, Pick = i, TeamId = i == 4 ? p.TeamId : other, PlayerId = 900_000 + i, Name = $"Rookie {i}", Position = Position.SF,
                Age = 20, HeightCm = 200, Ovr = 60, Potential = 90 - i, Strengths = new[] { RatingId.Three, RatingId.Speed, RatingId.Jump },
                Reborn = i == 1, RebornRetiredSeason = i == 1 ? 3 : 0,
            }).ToList();
            p.Data.DraftResults = draft;
            p.Data.Retirements = Enumerable.Range(0, 12).Select(i => new Basketball.Sim.Offseasons.RetiredPlayer
            {
                PlayerId = 800_000 + i, Name = $"Vet {i}", Position = Position.C, Age = 36, LastTeam = "보스턴", Seasons = 10,
                PeakOvr = i == 0 ? 90 : i == 1 ? 86 : 70 - i, Mvps = i == 0 ? 2 : 0, HallOfFame = i == 0,
            }).ToList();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.ReplacePlayer(p);

            Assert.That(shell.Current, Is.EqualTo(Page.DraftResults));
            string[] texts = Texts(shell);
            Assert.That(texts, Does.Contain("환생"));
            Assert.That(texts, Does.Contain("우리 팀"));
            Assert.That(texts.Any(t => t.StartsWith("명예의 전당") && t.Contains("(시즌 3 은퇴)이 돌아왔습니다")), Is.True);
            Assert.That(texts, Does.Contain("1라운드 4순위"), "my team's pick on the left");
            Assert.That(texts, Does.Contain("은퇴 소식 보기"), "no market news: the retirees are next");

            ((DraftResultsPage)shell.PageOf(Page.DraftResults)).Continue();
            Assert.That(shell.Current, Is.EqualTo(Page.Retirees));
            Assert.That(Count(shell, "Star "), Is.EqualTo(2), "peak 85+ or MVP become big cards");
            texts = Texts(shell);
            Assert.That(texts, Does.Contain("명예의 전당 입성"));
            Assert.That(texts, Does.Contain("MVP 2회"));
            Assert.That(texts, Does.Contain("스타 은퇴"));
            Assert.That(texts, Does.Contain("그 밖의 은퇴 · 10명"));
            Assert.That(texts.Any(t => t.StartsWith("… ") && t.EndsWith("명 더")), Is.False, "everyone is listed in a scroll list (확정 시안 D01-25)");

            ((RetireesPage)shell.PageOf(Page.Retirees)).Finish();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
        }

        [Test]
        public void NewSeason_OpensTheFreeAgencyDays_RevealsEveryMoveOnce_ThenHome()
        {
            PlayerCareerSession p = FinishedSeason();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            if (p.ContractEnding) ((ContractOffersPage)shell.PageOf(Page.ContractOffers)).Sign(true);
            else shell.PlayerFinishSeason();
            if (p.Retired) Assert.Inconclusive("retired");

            Assert.That(p.Data.OffseasonNews, Is.Not.Empty, "the offseason left signing news");
            Assert.That(shell.Current, Is.EqualTo(Page.DraftResults), "the draft comes first");
            ((DraftResultsPage)shell.PageOf(Page.DraftResults)).Continue();
            Assert.That(shell.Current, Is.EqualTo(Page.FreeAgencyDays), "the market comes before the new season");

            var plan = FreeAgencyDaysPage.Plan(p.Data.OffseasonNews, p.MyId);
            Assert.That(plan.Sum(d => d.Count), Is.EqualTo(p.Data.OffseasonNews.Count(n => n.ToTeam.All(x => x.Id != p.MyId))), "every move is revealed once");
            var bigTops = plan.Select(d => d.Where(n => n.Big).Select(n => n.TopOvr).DefaultIfEmpty(0).Max()).ToList();
            Assert.That(bigTops[0], Is.EqualTo(bigTops.Max()), "the biggest deals come first");

            var page = (FreeAgencyDaysPage)shell.PageOf(Page.FreeAgencyDays);
            Assert.That(page.Day, Is.EqualTo(1));
            page.NextDay();
            Assert.That(page.Day, Is.EqualTo(2));
            page.ShowAll();
            Assert.That(page.Day, Is.EqualTo(FreeAgencyDaysPage.Days));
            page.NextDay();
            if (p.RetireesPending) ((RetireesPage)shell.PageOf(Page.Retirees)).Finish();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerHome));
            Assert.That(p.FaMarketPending, Is.False, "seen once, not again");

            shell.Navigate(Page.LeagueNews);
            Assert.That(shell.Canvas.GetComponentsInChildren<UnityEngine.UI.Text>().Any(t => t.text == "오프시즌 FA 시장"), Is.True, "the offseason news stays on the news page");
        }
    }
}
