using System.Linq;
using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 작업 84 감독 교체 소식: ① 새 감독 창 · ② 기조만 바뀐 창 (새 시즌 첫 홈에 한 번), ③ 리그 소식 "감독" 탭 · 이적 정리 줄 · 작은 소식 줄,
    // ④ 홈 "소속 팀 기조" 카드의 "이번 시즌 변경" 꼬리표
    public sealed class CoachChangeUiTests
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

        private static PlayerCareerSession NewCareer() => TestCareers.Get("coach change ui parody 20", () =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20));

        // 이번 시즌을 앞둔 오프시즌의 기록 하나 (지금 기조 ← 투맨 게임)
        private static CoachChange Add(PlayerCareerSession p, int teamId, CoachChangeKind kind, CoachFireReason reason = CoachFireReason.WinNowMissedPlayoffs)
        {
            TacticCardId now = p.Season.TeamStyle(teamId);
            Coach coach = p.League.CoachOf(teamId);
            var c = new CoachChange
            {
                SeasonNumber = p.League.SeasonNumber, TeamId = teamId, Kind = kind,
                OldCoach = kind == CoachChangeKind.Fired ? "Dominic Kendrick" : coach.Name, NewCoach = coach.Name, OldTenure = 2,
                OldStyle = now == TacticCardId.TwoManGame ? TacticCardId.SwitchDefense : TacticCardId.TwoManGame, NewStyle = now,
                Reason = kind == CoachChangeKind.Fired ? reason : CoachFireReason.None,
            };
            p.League.CoachChanges.Add(c);
            return c;
        }

        private static bool Has(Shell shell, string name) => shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == name);

        private static int Count(Shell shell, string prefix) => shell.Canvas.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith(prefix));

        private static string[] Texts(Shell shell) => shell.Canvas.GetComponentsInChildren<UnityEngine.UI.Text>().Select(t => t.text).ToArray();

        private Shell Home(PlayerCareerSession p)
        {
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.PlayerHome);
            return shell;
        }

        [Test]
        public void MyTeamsNewCoach_ShowsOnce_AndNotAfterAReload()
        {
            PlayerCareerSession p = NewCareer();
            Add(p, p.TeamId, CoachChangeKind.Fired);
            Shell shell = Home(p);

            Assert.That(Has(shell, "CoachChangeDialog"), Is.True);
            string[] texts = Texts(shell);
            Assert.That(texts, Does.Contain("새 감독이 부임했습니다"));
            Assert.That(texts, Does.Contain("감독 교체"));
            Assert.That(texts, Does.Contain("떠난 감독"));
            Assert.That(texts, Does.Contain("2시즌 지휘"));
            Assert.That(texts, Does.Contain("이번 시즌 부임"));
            Assert.That(texts, Does.Contain("지난 시즌 플레이오프에 오르지 못해 구단이 감독을 바꿨습니다."));
            Assert.That(texts, Does.Contain("함께 오르는 능력"));
            Assert.That(texts, Does.Contain($"시즌 {p.League.SeasonNumber} 시작 · 소속 팀 소식"));

            ((PlayerHomePage)shell.PageOf(Page.PlayerHome)).SeeCoachChange();
            Assert.That(Has(shell, "CoachChangeDialog"), Is.False, "seen once");
            Assert.That(p.PendingCoachChange, Is.Null);
            Assert.That(p.Data.SeenAlerts, Does.Contain(p.CoachChangeKey), "kept in the save data");

            shell.ReplacePlayer(p);
            shell.Navigate(Page.PlayerHome);
            Assert.That(Has(shell, "CoachChangeDialog"), Is.False, "not again after a reload");
        }

        [Test]
        public void StyleOnlyChange_ShowsOneCoachCell_AndOpensTheTeam()
        {
            PlayerCareerSession p = NewCareer();
            Add(p, p.TeamId, CoachChangeKind.Adapted);
            Shell shell = Home(p);

            string[] texts = Texts(shell);
            Assert.That(texts, Does.Contain("감독이 팀 기조를 바꿨습니다"));
            Assert.That(texts, Does.Contain("기조 변경"));
            Assert.That(texts, Does.Contain("감독은 그대로입니다"));
            Assert.That(texts, Does.Contain("지금 선수단에 더 잘 맞는 기조로 바꿨습니다."));
            Assert.That(Has(shell, "Coach Old"), Is.False, "one coach cell");
            Assert.That(Has(shell, "Style Old"), Is.True);
            Assert.That(Has(shell, "Style New"), Is.True);

            ((PlayerHomePage)shell.PageOf(Page.PlayerHome)).OpenTeamFromCoach();
            Assert.That(shell.Current, Is.EqualTo(Page.TeamRoster));
            Assert.That(p.PendingCoachChange, Is.Null);
        }

        [Test]
        public void AnotherTeamsChange_OrAnOldSeason_ShowsNoAlert()
        {
            PlayerCareerSession p = NewCareer();
            int other = (p.TeamId + 1) % p.League.Teams.Count;
            Add(p, other, CoachChangeKind.Fired);
            Add(p, p.TeamId, CoachChangeKind.Fired).SeasonNumber = p.League.SeasonNumber - 1;   // 지난 오프시즌 것
            Shell shell = Home(p);

            Assert.That(p.PendingCoachChange, Is.Null);
            Assert.That(Has(shell, "CoachChangeDialog"), Is.False);
            Assert.That(Has(shell, "StyleChangedTag"), Is.False, "no tag when my team did not change this season");
        }

        [Test]
        public void ReasonAndGuideLines_FollowTheRecord()
        {
            Assert.That(CoachChangeDialog.Reason(new CoachChange { Kind = CoachChangeKind.Fired, Reason = CoachFireReason.LosingSeasons }),
                Is.EqualTo("두 시즌 연속 부진해 구단이 감독을 바꿨습니다."));
            Assert.That(CoachChangeDialog.Reason(new CoachChange { Kind = CoachChangeKind.Fired, Reason = CoachFireReason.LongTenureMissedPlayoffs }),
                Is.EqualTo("두 시즌 연속 플레이오프에 오르지 못해 구단이 감독을 바꿨습니다."));

            var change = new CoachChange { Kind = CoachChangeKind.Adapted, OldStyle = TacticCardId.TwoManGame, NewStyle = TacticCardId.SwitchDefense };
            var (gained, lost) = CoachChangeDialog.Ratings(change, Basketball.Sim.Seasons.SeasonRules.PlayerModeCurrent);
            Assert.That(gained, Is.Not.Empty);
            Assert.That(lost.Intersect(gained), Is.Empty, "a rating both styles grow is not listed as lost");
            string gain = CoachChangeDialog.GainLine(gained);
            Assert.That(gain, Does.StartWith("이번 시즌부터 경기에 뛰면 <b><color=#F2C14E>"));
            Assert.That(gain, Does.EndWith(" 함께 오릅니다."));
            Assert.That(CoachChangeDialog.LostLine(lost), Does.EndWith(" 더 이상 팀 기조로 오르지 않습니다."));
            Assert.That(CoachChangeDialog.LostLine(new RatingId[0]), Is.Empty);
        }

        [Test]
        public void LeagueNews_HasACoachTab_ATallyLine_AndOneSmallLinePerTeam_MineFirstAndHighlighted()
        {
            PlayerCareerSession p = NewCareer();
            int other = (p.TeamId + 1) % p.League.Teams.Count;
            Add(p, other, CoachChangeKind.Adapted);
            Add(p, p.TeamId, CoachChangeKind.Fired);
            p.SeeCoachChange();
            Shell shell = Home(p);
            shell.Navigate(Page.LeagueNews);

            Assert.That(LeagueNewsPage.Filters, Is.EqualTo(new[] { "전체", "트레이드", "FA 계약", "감독", "우리 팀" }));
            string[] texts = Texts(shell);
            Assert.That(texts, Does.Contain(LeagueNewsPage.CoachTallyLabel));
            Assert.That(Count(shell, "CoachNews "), Is.EqualTo(2));
            Assert.That(Has(shell, "CoachMine 0"), Is.True, "my team's line comes first, highlighted");
            Assert.That(Has(shell, "CoachMine 1"), Is.False);
            string city = NewsText.City(p.League, p.TeamId);
            Assert.That(texts.Any(t => t.StartsWith($"<b>{city}, 감독 교체</b>") && t.Contains("새 감독 ")), Is.True);
            Assert.That(texts.Any(t => t.StartsWith($"{NewsText.City(p.League, other)}, 감독이 기조 변경") && t.Contains(" → ")), Is.True);
            Assert.That(texts.Count(t => t == "오프시즌"), Is.GreaterThanOrEqualTo(2), "the date spot says offseason");

            var page = (LeagueNewsPage)shell.PageOf(Page.LeagueNews);
            page.PickFilter(LeagueNewsPage.CoachFilter);
            Assert.That(Count(shell, "CoachNews "), Is.EqualTo(2));
            Assert.That(Count(shell, "SmallNews "), Is.EqualTo(0), "the coach tab has only coach news");
            page.PickFilter(LeagueNewsPage.MineFilter);
            Assert.That(Count(shell, "CoachNews "), Is.EqualTo(1), "our team tab: only our change");
            page.PickFilter(1);
            Assert.That(Count(shell, "CoachNews "), Is.EqualTo(0));
        }

        [Test]
        public void HomeStyleCard_TagsAChangedStyle_ForTheWholeSeason()
        {
            PlayerCareerSession p = NewCareer();
            CoachChange c = Add(p, p.TeamId, CoachChangeKind.Fired);
            p.SeeCoachChange();   // 알림을 본 뒤에도 시즌 내내
            Shell shell = Home(p);

            Assert.That(Has(shell, "StyleChangedTag"), Is.True);
            Assert.That(Texts(shell), Does.Contain(PlayerHomePage.StyleChangedTag));
            string coachLine = Texts(shell).First(t => t.StartsWith("감독 ") && t.Contains("지난 시즌"));
            Assert.That(coachLine, Does.Contain(" · 이번 시즌 부임 <color=#"));
            Assert.That(coachLine, Does.EndWith($"(지난 시즌 {PlayerLabels.StyleName(c.OldStyle)})</color>"));

            c.Kind = CoachChangeKind.Adapted;
            shell.Rebuild();
            coachLine = Texts(shell).First(t => t.StartsWith("감독 ") && t.Contains("지난 시즌"));
            Assert.That(coachLine, Does.Not.Contain("부임"), "same coach: no hired note");
        }
    }
}
