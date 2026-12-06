using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 은퇴식 (시안 P52): 장면이 순서대로 나오고 조건이 안 되면 ④⑤를 건너뛰며, 건너뛰기는 바로 은퇴 기록 화면으로,
    // 은퇴 기록 화면에는 등급 꼬리표 · 레거시 점수 칸 · 다시 보기 버튼이 있고 다시 보기는 ①부터 연다
    public sealed class RetirementCeremonyTests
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

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static int RawFor(int shown) => Enumerable.Range(0, 100).First(raw => Ovr.Scale(raw) >= shown);

        // 시안 예시: 19시즌 DET 4 → BOS 6 → MIA 9 · MVP 1 · 파이널 MVP 1 · 우승 2 · 36,975점 → 176.5점 레전드, 마이애미 영구결번
        private static PlayerCareerSession Legend()
        {
            PlayerCareerSession p = TestCareers.New("fictional", 1, Games);
            for (int s = 1; s <= 19; s++)
            {
                int shown = s >= 4 && s <= 15 ? 90 : 70;
                p.Data.Seasons.Add(new CareerSeasonLine
                {
                    SeasonNumber = s, Age = 18 + s, Ovr = RawFor(shown), TeamAbbr = s <= 4 ? "DET" : s <= 10 ? "BOS" : "MIA", Games = 76, Starts = 76,
                    Points = s == 1 ? 1947 : 1946, Reb = 300, Ast = 220, Tpm = 150, PlayoffGames = 10, Champion = s == 7 || s == 10,
                });
                p.Data.TeamRecords.Add("50승 32패");
            }
            p.Data.Awards.Add("시즌 7 MVP");
            p.Data.Awards.Add("시즌 10 플레이오프 MVP");
            p.Data.Retired = true;
            return p;
        }

        // 지금 소속 팀에서 5시즌, 선발 없이 → 벤치 (은퇴식은 ③에서 끝난다)
        private static PlayerCareerSession Bench()
        {
            PlayerCareerSession p = TestCareers.New("fictional", 1, Games);
            for (int s = 1; s <= 5; s++)
            {
                p.Data.Seasons.Add(new CareerSeasonLine { SeasonNumber = s, Age = 18 + s, Ovr = RawFor(60), TeamAbbr = p.Team.Identity.Abbr, Games = 40, Points = 160 });
                p.Data.TeamRecords.Add("30승 52패");
            }
            p.Data.Retired = true;
            return p;
        }

        private (Shell shell, CareerRecordPage record) OpenCeremony(PlayerCareerSession p)
        {
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            var record = (CareerRecordPage)shell.PageOf(Page.Retirement);
            record.OpenCeremony();
            shell.Navigate(Page.Retirement);
            return (shell, record);
        }

        [Test]
        public void LegendCeremony_ShowsAllScenesInOrder_CountsUp_AndFilmWaitsForAClick()
        {
            PlayerCareerSession p = Legend();
            (Shell shell, CareerRecordPage record) = OpenCeremony(p);
            RetirementCeremony c = record.Ceremony;

            Assert.That(c, Is.Not.Null);
            Assert.That(c.Scenes, Is.EqualTo(new[] { CeremonyScene.Announce, CeremonyScene.Film, CeremonyScene.Numbers, CeremonyScene.Grade, CeremonyScene.RetiredNumber, CeremonyScene.HallOfFame }));
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Announce));
            Assert.That(Texts(c), Does.Contain(p.Me.KoreanName));
            Assert.That(Texts(c), Does.Contain("은퇴"));
            Assert.That(c.GetComponentsInChildren<Image>().Count(i => i.name.StartsWith("Dot ")), Is.EqualTo(6), "one dot per scene");

            // 연출(0.4초 페이드)이 끝나고 4초 뒤 저절로 다음 장면
            Assert.That(c.SceneSeconds, Is.EqualTo(RetirementCeremony.FadeSeconds + RetirementCeremony.HoldSeconds).Within(0.001f));
            c.Advance(c.SceneSeconds - 0.05f);
            Assert.That(c.Index, Is.EqualTo(0));
            c.Advance(0.1f);
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Film));

            // 시즌 필름: 시즌당 SeasonSeconds, 합계는 끊기지 않고 올라가고, 최종 성적이 뜨면 누를 때까지 기다린다
            Assert.That(RetirementCeremony.SeasonSeconds, Is.EqualTo(1f).Within(0.001f), "slower film (was 0.6s per season)");
            Assert.That(c.SceneSeconds, Is.EqualTo(RetirementCeremony.SeasonSeconds * p.Data.Seasons.Count + 3.9f).Within(0.01f));
            Text games = c.GetComponentsInChildren<Text>().Single(t => t.name == "Total 0");
            c.Advance(RetirementCeremony.SeasonSeconds * 3f);
            int midway = int.Parse(games.text.Replace(",", ""));
            Assert.That(midway, Is.GreaterThan(0).And.LessThan(p.Data.Seasons.Sum(l => l.Games)));
            Assert.That(Texts(c).Any(t => t.StartsWith("시즌 1 · ")), Is.True, "one card per season");
            c.Advance(c.SceneSeconds - RetirementCeremony.SeasonSeconds * 3f - 0.05f);
            Assert.That(games.text, Is.EqualTo(p.Data.Seasons.Sum(l => l.Games).ToString("N0")));
            Assert.That(Texts(c), Does.Contain($"{p.Me.KoreanName} · {p.Data.Seasons.Count}시즌 최종 성적"));
            c.Advance(60f);
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Film), "the final record waits for a click");
            Assert.That(Texts(c), Does.Contain(RetirementCeremony.FilmWaitHint));
            Find(c, "CeremonyNext").onClick.Invoke();
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Numbers));

            // 숫자는 0에서 세어 올라간다
            Text points = c.GetComponentsInChildren<Text>().Where(t => t.name == "Value").ElementAt(1);
            Assert.That(points.text, Is.EqualTo("0"));
            c.Advance(RetirementCeremony.FadeSeconds + RetirementCeremony.CountUpSeconds);
            Assert.That(points.text, Is.EqualTo(36975.ToString("N0")));

            Find(c, "CeremonyNext").onClick.Invoke();   // 아무 곳이나 누르면 바로 다음
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Grade));
            Assert.That(Texts(c), Does.Contain("레전드"));
            Assert.That(Texts(c), Does.Contain("176.5"));
            Assert.That(Texts(c), Does.Contain("득점 기계 · MVP 1회 · 우승 2회 (파이널 MVP 1)"));

            c.Next();
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.RetiredNumber));
            Assert.That(Texts(c), Does.Contain("영구결번"));
            Assert.That(Texts(c), Does.Contain("등번호 7 · 9시즌"));
            Assert.That(Texts(c), Does.Contain("시즌 11 – 19"));

            c.Next();
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.HallOfFame));
            Assert.That(Texts(c).Any(t => t.StartsWith("19시즌 · ") && t.Contains("영구결번")), Is.True);

            c.Next();   // 마지막 장면 다음은 은퇴 기록 화면
            Assert.That(c == null || c.Closed, Is.True);
            Assert.That(record.Ceremony, Is.Null);
            Assert.That(shell.Canvas.GetComponentsInChildren<RetirementCeremony>(), Is.Empty);
            Assert.That(Texts(shell.Canvas), Does.Contain($"{p.Me.KoreanName} 은퇴"));
        }

        [Test]
        public void LowGrade_SkipsRetiredNumberAndHall_EndsAfterTheGradeScene()
        {
            PlayerCareerSession p = Bench();
            (Shell shell, CareerRecordPage record) = OpenCeremony(p);
            RetirementCeremony c = record.Ceremony;

            Assert.That(c.Evaluation.Grade, Is.EqualTo(CareerGrade.Bench));
            Assert.That(c.Scenes, Is.EqualTo(new[] { CeremonyScene.Announce, CeremonyScene.Film, CeremonyScene.Numbers, CeremonyScene.Grade }));
            Assert.That(c.GetComponentsInChildren<Image>().Count(i => i.name.StartsWith("Dot ")), Is.EqualTo(4), "dropped scenes have no dot");
            c.Next();
            c.Next();
            c.Next();
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Grade));
            Assert.That(Texts(c), Does.Contain("벤치"));
            c.Advance(c.SceneSeconds + 0.01f);   // 마지막 장면도 4초 뒤 저절로 끝난다
            Assert.That(record.Ceremony, Is.Null);
            Assert.That(shell.Canvas.GetComponentsInChildren<RetirementCeremony>(), Is.Empty);
            Assert.That(Texts(shell.Canvas).Any(t => t.Contains("영구결번") || t.Contains("명예의 전당 헌액")), Is.False);
        }

        [Test]
        public void ClickWhileSeasonsPass_JumpsToTheFinalRecord_ThenNextClickMovesOn()
        {
            PlayerCareerSession p = Legend();
            (Shell _, CareerRecordPage record) = OpenCeremony(p);
            RetirementCeremony c = record.Ceremony;
            c.Next();
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Film));
            c.Advance(RetirementCeremony.SeasonSeconds * 2f);
            Text games = c.GetComponentsInChildren<Text>().Single(t => t.name == "Total 0");

            Find(c, "CeremonyNext").onClick.Invoke();

            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Film), "the first click skips the seasons, not the scene");
            c.Advance(1f);
            CanvasGroup final = c.GetComponentsInChildren<CanvasGroup>().Single(g => g.name == "FilmFinal");
            Assert.That(final.alpha, Is.EqualTo(1f).Within(0.001f));
            Assert.That(games.text, Is.EqualTo(p.Data.Seasons.Sum(l => l.Games).ToString("N0")));
            Find(c, "CeremonyNext").onClick.Invoke();
            Assert.That(c.Scene, Is.EqualTo(CeremonyScene.Numbers));
        }

        [Test]
        public void SeasonTrophies_OnePerAwardThatSeason_ChampionshipIncluded()
        {
            string[] awards = { "시즌 1 신인상","시즌 1 올루키 1군", "시즌 3 올스타", "시즌 7 MVP", "시즌 7 올스타", "시즌 10 플레이오프 MVP" };
            CareerSeasonLine Line(int s, bool champ = false) => new CareerSeasonLine { SeasonNumber = s, Champion = champ };

            Assert.That(RetirementCeremony.SeasonTrophies(Line(2), awards), Is.Empty);
            Assert.That(RetirementCeremony.SeasonTrophies(Line(3), awards).Select(x => x.art), Is.EqualTo(new[] { "allstar" }));
            var one = RetirementCeremony.SeasonTrophies(Line(1), awards);
            Assert.That(one.Select(x => x.art), Is.EqualTo(new[] { "rookie", "allrookie" }));
            Assert.That(one.Select(x => x.name), Is.EqualTo(new[] { "신인상", "올루키 1군" }));
            var seven = RetirementCeremony.SeasonTrophies(Line(7, true), awards);
            Assert.That(seven.Select(x => x.art), Is.EqualTo(new[] { "champion", "mvp", "allstar" }));
            Assert.That(seven.Select(x => x.name), Is.EqualTo(new[] { "우승", "정규 시즌 MVP", "올스타" }));
            Assert.That(seven.Select(x => x.champion), Is.EqualTo(new[] { true, false, false }));
            var ten = RetirementCeremony.SeasonTrophies(Line(10, true), awards);
            Assert.That(ten.Select(x => x.art), Is.EqualTo(new[] { "champion", "finals_mvp" }));
            Assert.That(ten.Select(x => x.name), Is.EqualTo(new[] { "우승", "플레이오프 MVP" }));
        }

        [Test]
        public void TrophyArt_EveryAwardKindHasItsOwnPicture()
        {
            string[] arts = { "champion", "mvp", "finals_mvp", "defense", "rookie", "sixth_man", "improved", "allstar_mvp", "allstar", "allrookie" };
            string[] all =
            {
                "시즌 4 MVP", "시즌 4 플레이오프 MVP", "시즌 4 올해의 수비수", "시즌 4 신인상", "시즌 4 식스맨상", "시즌 4 기량발전상",
                "시즌 4 올스타 MVP", "시즌 4 올스타", "시즌 4 올루키 2군",
            };
            var line = new CareerSeasonLine { SeasonNumber = 4, Champion = true };

            var trophies = RetirementCeremony.SeasonTrophies(line, all);

            Assert.That(trophies.Select(x => x.art), Is.EqualTo(arts), "champion first, then the award order");
            Assert.That(trophies.Last().name, Is.EqualTo("올루키 2군"));
            foreach (string art in arts) Assert.That(RetirementCeremony.TrophySprite(art), Is.Not.Null, art);
        }

        [Test]
        public void SeasonCards_DrawOneCirclePerAward_AndFoldPastSixIntoPlusN()
        {
            PlayerCareerSession p = Legend();   // 시즌 7: MVP + 우승, 시즌 10: 플레이오프 MVP + 우승
            foreach (string a in new[] { "시즌 3 올스타", "시즌 7 올스타", "시즌 7 올스타 MVP", "시즌 7 올해의 수비수", "시즌 7 기량발전상", "시즌 10 올스타",
                         "시즌 10 올스타 MVP", "시즌 10 올해의 수비수", "시즌 10 식스맨상", "시즌 10 기량발전상" })
                p.Data.Awards.Add(a);
            (Shell _, CareerRecordPage record) = OpenCeremony(p);
            RetirementCeremony c = record.Ceremony;
            c.Next();

            Transform Card(int season) => c.GetComponentsInChildren<Transform>().Single(t => t.name == $"Season {season - 1}");
            Image[] Circles(int season) => Card(season).GetComponentsInChildren<Image>().Where(t => t.name.StartsWith("Trophy ")).ToArray();

            Assert.That(Circles(2), Is.Empty);
            Assert.That(Circles(3).Length, Is.EqualTo(1));
            // 시즌 7: 우승 · MVP · 수비 · 기량 · 올스타 MVP · 올스타 = 6개 (한 줄에 다 들어간다), 이름은 적지 않는다
            Image[] seven = Circles(7);
            Assert.That(seven.Length, Is.EqualTo(RetirementCeremony.TrophiesPerRow));
            Assert.That(seven.Select(i => i.GetComponentsInChildren<Image>().Single(a => a.name == "TrophyArt").sprite),
                Is.EqualTo(new[] { "champion", "mvp", "defense", "improved", "allstar_mvp", "allstar" }.Select(RetirementCeremony.TrophySprite)));
            Assert.That(Texts(Card(7)).Any(t => t.Contains("MVP") || t.Contains("올스타")), Is.False, "card circles carry no names");
            Assert.That(seven[0].GetComponentsInChildren<Image>().Any(a => a.name == "TrophyGoldRing"), Is.True, "championship circle has a gold ring");
            Assert.That(seven[1].GetComponentsInChildren<Image>().Any(a => a.name == "TrophyGoldRing"), Is.False);
            // 시즌 10: 우승 · 플레이오프 MVP · 수비 · 식스맨 · 기량 · 올스타 MVP · 올스타 = 7개 → 다섯 + "+2"
            Assert.That(Circles(10).Length, Is.EqualTo(RetirementCeremony.TrophiesPerRow - 1));
            Assert.That(Texts(Card(10)), Does.Contain("+2"));
        }

        [Test]
        public void Shelf_ShowsTheCenterSeasonsAwardsWithNames_AndIsEmptyForSeasonsWithout()
        {
            PlayerCareerSession p = Legend();   // 시즌 7: MVP + 우승, 시즌 10: 플레이오프 MVP + 우승
            p.Data.Awards.Add("시즌 7 올스타");
            (Shell _, CareerRecordPage record) = OpenCeremony(p);
            RetirementCeremony c = record.Ceremony;
            c.Next();
            float per = RetirementCeremony.SeasonSeconds;
            CanvasGroup Shelf(int season) => c.GetComponentsInChildren<CanvasGroup>(true).Single(g => g.name == $"Shelf {season - 1}");
            CanvasGroup[] Shown() => c.GetComponentsInChildren<CanvasGroup>(true).Where(g => g.name.StartsWith("Shelf ") && g.alpha > 0.5f).ToArray();

            c.Advance(per + 1f * per);   // 시즌 2가 가운데: 상이 없으니 선반은 비어 있다
            Assert.That(Shown(), Is.Empty);

            c.Advance(5f * per);   // 시즌 7이 가운데
            Assert.That(Shown(), Is.EqualTo(new[] { Shelf(7) }));
            Assert.That(Texts(Shelf(7)), Is.EqualTo(new[] { "시즌 7 수상", "우승", "정규 시즌 MVP", "올스타" }));
            Assert.That(Shelf(7).GetComponentsInChildren<Image>().Count(i => i.name == "TrophyArt"), Is.EqualTo(3));

            c.Advance(3f * per);   // 시즌 10
            Assert.That(Shown(), Is.EqualTo(new[] { Shelf(10) }));
            Assert.That(Texts(Shelf(10)), Is.EqualTo(new[] { "시즌 10 수상", "우승", "플레이오프 MVP" }));

            c.Click();   // 최종 성적: 선반도 레일 · 카드와 함께 걷힌다
            c.Advance(1f);
            CanvasGroup shelf = c.GetComponentsInChildren<CanvasGroup>(true).Single(g => g.name == "FilmShelf");
            Assert.That(shelf.alpha, Is.EqualTo(0f).Within(0.001f));
        }

        [Test]
        public void FilmHints_DarkPillWhileSeasonsPass_GoldPillOnTheFinalRecord()
        {
            PlayerCareerSession p = Legend();
            (Shell _, CareerRecordPage record) = OpenCeremony(p);
            RetirementCeremony c = record.Ceremony;
            c.Next();
            CanvasGroup Pill(string name) => c.GetComponentsInChildren<CanvasGroup>(true).Single(g => g.name == name);

            c.Advance(RetirementCeremony.SeasonSeconds * 2f);
            Assert.That(Pill("FilmSkipPill").alpha, Is.EqualTo(1f));
            Assert.That(Pill("FilmWaitPill").alpha, Is.EqualTo(0f));
            Assert.That(Texts(Pill("FilmSkipPill")), Is.EqualTo(new[] { RetirementCeremony.FilmSkipHint }));

            c.Click();
            Assert.That(Pill("FilmSkipPill").alpha, Is.EqualTo(0f));
            Assert.That(Pill("FilmWaitPill").alpha, Is.EqualTo(1f));
            Assert.That(Texts(Pill("FilmWaitPill")), Is.EqualTo(new[] { "클릭해서 계속 ▶" }));
            Assert.That(c.GetComponentsInChildren<Text>().Any(t => t.name == "CeremonyHint"), Is.False, "the film uses pills, not the plain hint");
        }

        [Test]
        public void SkipButton_JumpsStraightToTheRecordPage_FromAnyScene()
        {
            PlayerCareerSession p = Legend();
            (Shell shell, CareerRecordPage record) = OpenCeremony(p);
            record.Ceremony.Next();

            Find(shell.Canvas, "CeremonySkip").onClick.Invoke();

            Assert.That(record.Ceremony, Is.Null);
            Assert.That(shell.Canvas.GetComponentsInChildren<RetirementCeremony>(), Is.Empty);
            Assert.That(shell.Current, Is.EqualTo(Page.Retirement));
            Assert.That(Texts(shell.Canvas), Does.Contain("은퇴식 다시 보기"));
        }

        [Test]
        public void RecordPage_ShowsGradeTagLegacyCellAndHonors_AndReplayReopensTheFirstScene()
        {
            PlayerCareerSession p = Legend();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            var record = (CareerRecordPage)shell.PageOf(Page.Retirement);
            shell.Navigate(Page.Retirement);

            Assert.That(record.Ceremony, Is.Null, "navigating to the record page alone does not start the ceremony");
            Transform tag = shell.Canvas.GetComponentsInChildren<Transform>().First(t => t.name == "GradeTag");
            Assert.That(Texts(tag), Does.Contain("레전드"));
            Transform legacy = shell.Canvas.GetComponentsInChildren<Transform>().First(t => t.name == "Head 레거시 점수");
            Assert.That(Texts(legacy), Does.Contain("176.5"));
            string[] texts = Texts(shell.Canvas);
            Assert.That(texts, Does.Contain("득점 기계 · MVP 1회 · 우승 2회 (파이널 MVP 1)"));
            string miami = p.League.Teams.First(t => t.Identity.Abbr == "MIA").Identity.KoreanName;
            Assert.That(texts, Does.Contain($"영구결번 · {miami} {p.Jersey}번"));
            Assert.That(texts, Does.Contain("명예의 전당 헌액 (시즌 19)"));
            Assert.That(texts, Does.Contain("정규 시즌 MVP 1회 (시즌 7)"));
            Assert.That(texts, Does.Contain("파이널 MVP 1회 (시즌 10)"));
            Assert.That(texts, Does.Not.Contain("시즌 7 MVP"), "the raw award label is folded into the MVP line");

            Find(shell.Canvas, "ReplayCeremony").onClick.Invoke();

            Assert.That(record.Ceremony, Is.Not.Null);
            Assert.That(record.Ceremony.Index, Is.EqualTo(0));
            Assert.That(record.Ceremony.Scene, Is.EqualTo(CeremonyScene.Announce));
        }
    }
}
