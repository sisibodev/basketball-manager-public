using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 선수 검색 화면 (작업 목록 73, 시안 P73): 메뉴 "리그 소식" 아래, 적는 대로 · 조건만으로 찾고, 줄을 누르면 선수 정보
    public sealed class PlayerSearchScreenTests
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

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20);

        private static Transform[] All(Shell shell) => shell.Canvas.GetComponentsInChildren<Transform>(true);
        private static bool Has(Shell shell, string name) => All(shell).Any(t => t.name == name);
        private static int Count(Shell shell, string prefix) => All(shell).Count(t => t.name.StartsWith(prefix));

        private (Shell shell, PlayerSearchPage page, PlayerCareerSession p) Open()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.PlayerSearch);
            return (shell, (PlayerSearchPage)shell.PageOf(Page.PlayerSearch), p);
        }

        [Test]
        public void Menu_HasPlayerSearch_RightUnderLeagueNews()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            RectTransform news = All(shell).First(t => t.name == "Menu 리그 소식").GetComponent<RectTransform>();
            RectTransform search = All(shell).First(t => t.name == "Menu 선수 검색").GetComponent<RectTransform>();
            Assert.That(search.anchoredPosition.y, Is.LessThan(news.anchoredPosition.y), "below league news");
            Assert.That(All(shell).Where(t => t.name.StartsWith("Menu ") || t.name.StartsWith("Group ")).Select(t => t.name)
                .SkipWhile(n => n != "Menu 리그 소식").Skip(1).First(), Is.EqualTo("Menu 선수 검색"));
        }

        [Test]
        public void FirstOpen_ShowsTheGuide_AndTheFilterRow()
        {
            (Shell shell, _, _) = Open();
            Assert.That(Has(shell, "SearchGuide"), Is.True);
            Assert.That(Has(shell, "PosPill PG"), Is.True);
            Assert.That(Has(shell, "OvrPill 90"), Is.True);
            Assert.That(Has(shell, "SearchResults"), Is.False);
            Assert.That(shell.Canvas.GetComponentsInChildren<InputField>().Length, Is.EqualTo(1));
        }

        [Test]
        public void Typing_ShowsMatchingPlayers_KeepsTheSameField_AndMarksMe()
        {
            (Shell shell, PlayerSearchPage page, PlayerCareerSession p) = Open();
            InputField field = shell.Canvas.GetComponentInChildren<InputField>();
            Player me = p.League.FindPlayer(p.MyId);
            string part = me.KoreanName.Substring(1, 1);

            page.SetQuery(part);

            Assert.That(shell.Canvas.GetComponentInChildren<InputField>(), Is.SameAs(field), "typing does not rebuild the field (focus stays)");
            int expected = PlayerSearch.Active(p.League, part, null, 0).Count;
            Assert.That(Count(shell, "Found "), Is.EqualTo(expected));
            Assert.That(Has(shell, $"Found {me.Id}"), Is.True);
            Assert.That(All(shell).First(t => t.name == $"Found {me.Id}").Find("Me Tag"), Is.Not.Null, "my row carries the 나 tag");
            Assert.That(All(shell).First(t => t.name == "Count").GetComponent<Text>().text, Is.EqualTo($"{expected}명"));
            Assert.That(Has(shell, "ClearQuery"), Is.True);
        }

        [Test]
        public void ConditionsAlone_Search_AndClickingARow_OpensPlayerInfo()
        {
            (Shell shell, PlayerSearchPage page, PlayerCareerSession p) = Open();
            page.PickPosition(Position.PG);
            page.PickOvr(70);
            Assert.That(Has(shell, "ClearConditions"), Is.True);
            var found = PlayerSearch.Active(p.League, "", Position.PG, 70);
            Assert.That(Count(shell, "Found "), Is.EqualTo(found.Count));
            if (found.Count == 0) Assert.That(Has(shell, "SearchEmpty"), Is.True);
            else
            {
                Transform row = All(shell).First(t => t.name == $"Found {found[0].Id}");
                row.Find($"PlayerLink {found[0].Id}").GetComponent<Button>().onClick.Invoke();
                Assert.That(shell.Current, Is.EqualTo(Page.PlayerInfo));
                Assert.That(shell.ShownPlayerId, Is.EqualTo(found[0].Id));
            }
        }

        [Test]
        public void RetiredToggle_AddsRetiredGroup_ButConditionsHideIt()
        {
            (Shell shell, PlayerSearchPage page, PlayerCareerSession p) = Open();
            p.League.HallOfFame.Add(new HallEntry { PlayerId = 990_001, FirstName = "Zed", LastName = "Hallman", PeakOvr = 95, RetiredSeason = 2, LastTeam = "팀" });
            p.League.FormerNames[990_002] = "Zed Nameonly";
            string part = KoreanNames.Of("Zed");

            page.SetQuery(part);
            Assert.That(Count(shell, "Retired "), Is.EqualTo(0), "off by default");
            page.ToggleRetired();
            Assert.That(Has(shell, "Retired 990001"), Is.True);
            Assert.That(Has(shell, "Retired 990002"), Is.True);
            Assert.That(All(shell).First(t => t.name == "Retired 990002").Find("PlayerLink 990002"), Is.Null, "name-only rows cannot be opened");

            page.PickOvr(80);
            Assert.That(Count(shell, "Retired "), Is.EqualTo(0), "a condition hides retired players");
        }

        [Test]
        public void NoMatch_ShowsTheEmptyCard_WithKoreanParticle()
        {
            (Shell shell, PlayerSearchPage page, _) = Open();
            page.SetQuery("쀍쀍");
            Assert.That(Has(shell, "SearchEmpty"), Is.True);
            Text title = All(shell).First(t => t.name == "SearchEmpty").Find("Title").GetComponent<Text>();
            Assert.That(title.text, Is.EqualTo("\"쀍쀍\"이 들어간 선수가 없습니다"));
        }

        [Test]
        public void LongList_Scrolls_AndShowsTheMoreBelowPill()
        {
            (Shell shell, PlayerSearchPage page, _) = Open();
            page.PickPosition(Position.SG);   // 리그의 SG 전부: 한 화면(11줄)을 넘는다
            Assert.That(Has(shell, "MoreBelow"), Is.True);
            Assert.That(Has(shell, "Scrollbar"), Is.True);
        }

        [Test]
        public void RetiredNote_ListsKnownParts()
        {
            Assert.That(PlayerSearchPage.RetiredNote(new FoundRetired { Kind = RetiredKind.Record, LastTeam = "뉴욕 엠파이어스", RetiredSeason = 5, PeakOvr = 74 }),
                Is.EqualTo("마지막 팀 뉴욕 엠파이어스 · 시즌 5 은퇴 · 최고 종합 74"));
            Assert.That(PlayerSearchPage.RetiredNote(new FoundRetired { Kind = RetiredKind.NameOnly }), Is.EqualTo("리그를 떠난 선수 · 기록이 남아 있지 않습니다"));
        }
    }
}
