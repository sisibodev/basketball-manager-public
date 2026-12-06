using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 시즌 시상식: 정규 시즌이 끝나면 내 선수 홈에 시상식(MVP 연출 포함)이 뜨고, 확인하면 다시 뜨지 않으며 받은 상은 커리어에 남는다
    public sealed class AwardsTests
    {
        private const int Games = 20;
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

        // 새 커리어(가상 리그, 시드 1)를 정규 시즌이 끝날 때까지 SimulateDay. 한 번만 굴리고 복사본을 쓴다 (TestCareers)
        private static PlayerCareerSession AtPlayoffs() => TestCareers.AtPlayoffs(1, Games);

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        [Test]
        public void RegularSeasonEnd_OpensTheCeremony_MvpLast_WithItsShow()
        {
            PlayerCareerSession p = AtPlayoffs();
            Assert.That(p.PendingAwards.Select(a => a.Kind), Is.EqualTo(SeasonAwards.CeremonyKinds), "five awards + the all-rookie team");
            Assert.That(SeasonAwards.RegularKinds.First(), Is.EqualTo(AwardKind.SixthMan), "smaller awards first, like the NBA");
            Assert.That(SeasonAwards.RegularKinds.Last(), Is.EqualTo(AwardKind.Mvp));
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            AwardsCeremony c = ((PlayerHomePage)shell.PageOf(Page.PlayerHome)).Ceremony;
            Assert.That(c, Is.Not.Null);
            Assert.That(c.MvpShow, Is.False, "the ceremony opens with the sixth man");
            Assert.That(c.InShow, Is.True, "every award opens with its announcement show");
            Assert.That(c.ShowEnd, Is.EqualTo(4f).Within(0.01f), "the spotlight show takes 4 seconds");
            Assert.That(Texts(c), Does.Contain("식스맨상 후보"));
            c.SkipShow();
            Assert.That(c.InShow, Is.False, "a click skips the show");
            Assert.That(c.GetComponentsInChildren<CanvasGroup>(true).First(g => g.name == "AwardCard").alpha, Is.EqualTo(1f));

            int mvp = SeasonAwards.CeremonyKinds.Count - 1;
            c.Go(mvp);
            Assert.That(c.MvpShow, Is.True, "MVP comes last, with its show");
            Assert.That(c.ShowEnd, Is.EqualTo(AwardsCeremony.MvpShowSeconds).Within(0.01f));

            CanvasGroup card = c.GetComponentsInChildren<CanvasGroup>(true).First(g => g.name == "AwardCard");
            c.Advance(1f);
            Assert.That(card.alpha, Is.EqualTo(0f), "the card waits for the candidates' best games and the table");
            Assert.That(Texts(c).Any(t => t.StartsWith("후보 1 / ")), Is.True);
            Assert.That(Texts(c).Any(t => t.Contains("일차")), Is.True, "each candidate shows his best game of the season");
            c.Advance(8f);
            Assert.That(Texts(c), Does.Contain("경기 MVP"), "the record table has the game MVP row");
            c.Advance(AwardsCeremony.MvpShowSeconds);
            Assert.That(card.alpha, Is.EqualTo(1f));
            Assert.That(card.transform.localScale.x, Is.EqualTo(1f).Within(0.001f));
            Assert.That(c.GetComponentsInChildren<Transform>(true).Single(t => t.name == "AwardShow").gameObject.activeSelf, Is.False);
            string winner = p.PendingAwards[mvp].Winner.Player.KoreanName;
            Assert.That(Texts(c), Does.Contain(winner));
            Assert.That(Texts(c), Does.Contain("트리플더블"), "the MVP card counts game MVPs and double/triple-doubles");

            c.ShowAll();
            Assert.That(c.Summary, Is.True);
            Assert.That(c.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Summary ")), Is.EqualTo(SeasonAwards.RegularKinds.Count));
        }

        [Test]
        public void ClosingTheCeremony_ShowsThePlayoffAlertNext_AndKeepsMyAwards()
        {
            PlayerCareerSession p = AtPlayoffs();
            var awards = p.PendingAwards;
            bool mineWon = awards.Any(a => a.Kind != AwardKind.AllRookie && a.Winner?.Player.Id == p.MyId)
                || SeasonAwards.AllRookieTeamOf(awards.Single(a => a.Kind == AwardKind.AllRookie), p.MyId) > 0;
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            var home = (PlayerHomePage)shell.PageOf(Page.PlayerHome);
            home.Ceremony.ShowAll();
            home.Ceremony.Close();

            Assert.That(home.Ceremony, Is.Null);
            Assert.That(p.PendingAwards, Is.Empty, "seen once, not again");
            Assert.That(p.Data.SeenAlerts, Does.Contain(p.AwardsKey));
            Assert.That(p.Data.Awards.Count > 0, Is.EqualTo(mineWon));
            if (p.MySeries != null) Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "PlayoffDialog"), Is.True);
        }

        [Test]
        public void MyRookieSeason_CountsMeAsARookie()
        {
            PlayerCareerSession p = AtPlayoffs();
            Assert.That(p.IsRookie(p.Me), Is.True, "first pro year");
            SeasonAward rookie = p.PendingAwards.Single(a => a.Kind == AwardKind.Rookie);
            TestContext.WriteLine(string.Join(", ", rookie.Top.Select(v => $"{v.Player.KoreanName} {v.Score}")));
            Assert.That(rookie.Top.All(v => v.Player.Id == p.MyId || v.Player.Age <= 21), Is.True);
        }

        [Test]
        public void PlayoffMvp_FollowsOnceThereIsAChampion()
        {
            PlayerCareerSession p = AtPlayoffs();
            p.SeeAwards(p.PendingAwards);
            Assert.That(p.PendingAwards, Is.Empty, "no champion yet");
            while (!p.IsFinished) p.SimulateDay();
            Assert.That(p.PendingAwards.Single().Kind, Is.EqualTo(AwardKind.PlayoffMvp));
            Assert.That(p.PendingAwards.Single().Winner.Line.TeamId, Is.EqualTo(p.Season.ChampionId));
            p.SeeAwards(p.PendingAwards);
            Assert.That(p.PendingAwards, Is.Empty);
        }

        // 플레이오프 MVP 연출: 라운드 칸 · 다섯 칸(그 라운드까지 누적) → MVP 띠 → 수상 카드 + 오른쪽 우승 팀과 우승까지의 길
        [Test]
        public void PlayoffMvpShow_WalksTheRounds_ThenShowsTheChampionPath()
        {
            PlayerCareerSession p = AtPlayoffs();
            p.SeeAwards(p.PendingAwards);
            while (!p.IsFinished) p.SimulateDay();
            if (p.CurrentPlayoffAlert is { } gone && PlayerHomePage.IsOut(gone)) p.SeePlayoffAlert();   // 탈락 알림이 시상식보다 먼저 뜬다 (2026-11-18)
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            AwardsCeremony c = ((PlayerHomePage)shell.PageOf(Page.PlayerHome)).Ceremony;
            Assert.That(c.Current.Kind, Is.EqualTo(AwardKind.PlayoffMvp));
            int rounds = p.Season.Playoffs.Rounds.Count;
            Assert.That(c.ShowEnd, Is.EqualTo(1.5f * (rounds + 1) + 2.5f).Within(0.01f));
            c.Advance(1.6f);
            Assert.That(Texts(c), Does.Contain("최다 득점"));
            Assert.That(Texts(c).Any(t => t.EndsWith("기록 · 경기당")), Is.True);
            c.Advance(1.5f * rounds);
            Assert.That(Texts(c), Does.Contain(p.PendingAwards.Single().Winner.Player.KoreanName));
            c.Advance(5f);
            Assert.That(c.InShow, Is.False);
            Assert.That(c.GetComponentsInChildren<Transform>().Any(t => t.name == "ChampionCard"), Is.True, "the right side shows the champion's path");
            Assert.That(c.GetComponentsInChildren<Transform>().Any(t => t.name == "Votes"), Is.False);

            // 상 하나 + 우승 팀 칸: 모아 보기 · 모두 보기 없이 "확인"으로 바로 닫는다
            Assert.That(c.SkipsSummary, Is.True);
            Assert.That(c.GetComponentsInChildren<Transform>().Any(t => t.name == "AwardTab All" || t.name == "AwardAll"), Is.False);
            Button ok = c.GetComponentsInChildren<Button>().First(b => b.name == "AwardNext");
            Assert.That(ok.GetComponentInChildren<Text>().text, Is.EqualTo("확인"));
            ok.onClick.Invoke();
            Assert.That(p.PendingAwards, Is.Empty, "확인 closes the ceremony and the award is seen");
        }
    }
}
