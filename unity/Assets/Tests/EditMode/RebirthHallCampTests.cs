using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 2026-11-16 확정 시안 (ui-handover 5 · 6 · 7장): 환생 알림창 B안(여러 명이면 한 명씩, 지명 자리), 명예의 전당 "환생 · 지금 있는 팀" 열,
    // 오프시즌 유료 훈련의 돈 줄 위치, 상이 하나인 시상식의 우승 팀과 플레이오프 길
    public sealed class RebirthHallCampTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-rebirth-hall-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private static Button Find(Component root, string name) => root.GetComponentsInChildren<Button>().First(b => b.name == name);

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>().Select(t => t.text).ToArray();

        private static Transform Named(Component root, string name) => root.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name == name);

        // 새 커리어에 환생 신인 둘(황금 세대)을 넣는다: 명예의 전당 줄 · 이번 오프시즌 환생 Id · 드래프트 결과(1라운드 3순위, 2라운드 2순위)
        private static (PlayerCareerSession p, Player a, Player b) GoldenCareer()
        {
            PlayerCareerSession p = TestCareers.New("fictional", 1, Games);
            p.Data.FirstRunGuidePending = false;
            Player a = p.League.Teams[2].Roster.OrderBy(x => x.Age).First();
            Player b = p.League.Teams[4].Roster.OrderBy(x => x.Age).First();
            Player[] back = { a, b };
            for (int i = 0; i < back.Length; i++)
            {
                p.League.HallOfFame.Add(new HallEntry
                {
                    PlayerId = 90000 + i, FirstName = back[i].FirstName, LastName = back[i].LastName, Primary = back[i].Primary, HeightCm = back[i].HeightCm,
                    PeakOvr = 95, Mvps = 1, Seasons = 12, RetiredSeason = 1, LastTeam = p.League.Teams[0].Identity.KoreanName, Reborn = true, RebornPlayerId = back[i].Id,
                    Strengths = new[] { RatingId.Three, RatingId.MidRange, RatingId.Speed },
                });
            }
            p.Data.RebornPlayerId = a.Id;
            p.Data.RebornPlayerIds = new[] { a.Id, b.Id };
            p.Data.DraftResults = new List<DraftResult>
            {
                new DraftResult { Round = 1, Pick = 1, PlayerId = -1 },
                new DraftResult { Round = 1, Pick = 2, PlayerId = -2 },
                new DraftResult { Round = 1, Pick = 3, PlayerId = a.Id, TeamId = p.League.TeamOf(a.Id).Id, Name = a.Name },
                new DraftResult { Round = 2, Pick = 31, PlayerId = -3 },
                new DraftResult { Round = 2, Pick = 32, PlayerId = b.Id, TeamId = p.League.TeamOf(b.Id).Id, Name = b.Name },
            };
            p.SeeDraft();
            return (p, a, b);
        }

        [Test]
        public void GoldenGeneration_ShowsOneWindowPerPlayer_WithTheDraftSlot_ThenConfirm()
        {
            (PlayerCareerSession p, Player a, Player b) = GoldenCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.PlayerHome);

            string[] first = Texts(shell.Canvas);
            Assert.That(first, Does.Contain("오프시즌 드래프트 소식 · 황금 세대"));
            Assert.That(first, Does.Contain("전설 2명이 신인으로 돌아왔습니다"));
            Assert.That(first, Does.Contain("1 / 2"));
            Assert.That(first, Does.Contain("1라운드 3순위 지명"));
            Assert.That(first, Does.Contain("다음 선수 ▶"));
            Assert.That(first, Does.Contain(a.KoreanName));
            Assert.That(first.Any(t => t.Contains("지명 팀은")), Is.False, "the drafted team lives in the band, not in the sentence");
            Assert.That(Named(Named(shell.Canvas, "RebornName"), "TeamMark"), Is.Null, "no team mark in the name box");
            Assert.That(Named(Named(shell.Canvas, "DraftBand"), "TeamMark"), Is.Not.Null, "the drafting team's mark is in the band");
            Assert.That(shell.Canvas.GetComponentsInChildren<Image>().Single(i => i.name == "RebirthDialog").color, Is.EqualTo(FixedPalette.Ink), "ink window, not team colour");

            Find(shell.Canvas, "RebirthConfirm").onClick.Invoke();
            string[] second = Texts(shell.Canvas);
            Assert.That(p.PendingRebirth?.Id, Is.EqualTo(b.Id), "the second legend comes next");
            Assert.That(second, Does.Contain("2 / 2"));
            Assert.That(second, Does.Contain("2라운드 2순위 지명"), "the pick is counted inside its round");
            Assert.That(second, Does.Contain("확인"));
            Assert.That(second, Does.Not.Contain("다음 선수 ▶"));

            Find(shell.Canvas, "RebirthConfirm").onClick.Invoke();
            Assert.That(p.PendingRebirth, Is.Null);
            Assert.That(p.Data.SeenAlerts, Does.Contain(p.RebirthKey));
            Assert.That(Named(shell.Canvas, "RebirthDialog"), Is.Null);
        }

        [Test]
        public void DraftSlotAndRebornIds_SurviveSaveAndLoad()
        {
            (PlayerCareerSession p, Player a, Player b) = GoldenCareer();
            SaveSlots.Save(1, p);
            PlayerCareerSession back = SaveSlots.LoadPlayer(1);

            Assert.That(back.PendingRebirth?.Id, Is.EqualTo(a.Id));
            Assert.That(RebirthDialog.PickLabel(back.DraftSlotOf(a.Id)), Is.EqualTo("1라운드 3순위 지명"));
            Assert.That(RebirthDialog.PickLabel(back.DraftSlotOf(b.Id)), Is.EqualTo("2라운드 2순위 지명"));
            Assert.That(back.League.HallOfFame.Where(e => e.Reborn).Select(e => e.RebornPlayerId), Is.EquivalentTo(new[] { a.Id, b.Id }));

            back.SeeRebirth();
            SaveSlots.Save(1, back);
            Assert.That(SaveSlots.LoadPlayer(1).PendingRebirth?.Id, Is.EqualTo(b.Id), "the next legend is still waiting after a reload");
        }

        [Test]
        public void OldSave_WithOnlyOneRebornId_StillShowsTheSingleWindow()
        {
            (PlayerCareerSession p, _, _) = GoldenCareer();
            p.Data.RebornPlayerIds = System.Array.Empty<int>();   // 판 26 전 세이브: RebornPlayerId 한 명
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.PlayerHome);

            Assert.That(Texts(shell.Canvas), Does.Contain("전설이 신인으로 돌아왔습니다"));
            Assert.That(Texts(shell.Canvas), Does.Contain("확인"));
            Assert.That(Named(shell.Canvas, "Pager"), Is.Null);
            Find(shell.Canvas, "RebirthConfirm").onClick.Invoke();
            Assert.That(p.PendingRebirth, Is.Null);
        }

        [Test]
        public void HallOfFame_HighlightsTheActiveRebornRow_AndGreysTheOneWhoRetiredAgain()
        {
            (PlayerCareerSession p, Player a, _) = GoldenCareer();
            p.SeeRebirth();
            p.SeeRebirth();
            HallEntry again = p.League.HallOfFame.Single(e => e.RebornPlayerId != a.Id && e.Reborn);
            again.ReRetiredSeason = 9;
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.HallOfFame);

            Assert.That(Texts(shell.Canvas), Does.Contain("환생 · 지금 있는 팀"));
            Image Row(string text) => shell.Canvas.GetComponentsInChildren<Text>().First(t => t.text == text).transform.parent.GetComponent<Image>();
            Image live = Row($"{a.Age}세 · 종합 {a.DisplayOvr}");
            Assert.That(live.color, Is.EqualTo(FixedPalette.PickedRow));
            Assert.That(live.GetComponentsInChildren<Text>().Select(t => t.text), Does.Contain("선수 정보 ›"));
            Assert.That(live.GetComponentsInChildren<Text>().Select(t => t.text), Does.Contain(p.League.TeamOf(a.Id).Identity.KoreanName));
            Assert.That(live.GetComponentsInChildren<Image>().First(i => i.name == "Reborn").color, Is.EqualTo(FixedPalette.Gold));

            Image grey = Row("다시 은퇴 · 시즌 9");
            Assert.That(grey.color, Is.Not.EqualTo(FixedPalette.PickedRow), "retired again: not highlighted");
            Assert.That(grey.GetComponentsInChildren<Image>().First(i => i.name == "Reborn").color, Is.Not.EqualTo(FixedPalette.Gold));
            Assert.That(grey.GetComponentsInChildren<Text>().Select(t => t.text), Does.Not.Contain("선수 정보 ›"));

            Find(live, $"PlayerLink {a.Id}").onClick.Invoke();
            Assert.That(shell.Current, Is.EqualTo(Page.PlayerInfo));
            Assert.That(shell.ShownPlayerId, Is.EqualTo(a.Id));
        }

        [Test]
        public void OffseasonCamp_PutsTheMoneyLinesAtTheBottom_AndSaysWhyATierIsOff()
        {
            PlayerCareerSession p = TestCareers.Finished(1, Games);
            p.Data.Money = p.CampBasePrice + 100_000 - p.PendingSeasonIncome;   // 쓸 수 있는 돈 = 기본 캠프 + $0.1M
            Shell shell = Shell.BuildPlayer(_camera, p, OffseasonCampTests.Pages());
            shell.PlayerFinishSeason();
            Assert.That(shell.Current, Is.EqualTo(Page.OffseasonCamp));

            Transform card = Named(shell.Canvas, "CampSummary");
            Transform money = Named(card, "MoneyLeft"), games = Named(card, "Games"), confirm = Named(shell.Canvas, "CampConfirm");
            Assert.That(money.position.y, Is.LessThan(games.position.y), "the money lines sit under the training summary");
            Assert.That(confirm.position.y, Is.LessThan(money.position.y), "right above the buttons");
            Assert.That(Texts(card).Any(t => t.StartsWith("쓸 수 있는 돈 = 보유 자금")), Is.True);
            Assert.That(Texts(card), Does.Contain("남는 돈"));
            Assert.That(money.GetComponent<Image>().color, Is.EqualTo(FixedPalette.Ink));

            Button off = Find(shell.Canvas, "Focus ThreePoint Premium");
            Assert.That(off.interactable, Is.False);
            Assert.That(off.GetComponentInChildren<Text>().text, Does.Contain("부족"));
            Assert.That(off.targetGraphic.color, Is.EqualTo(FixedPalette.Disabled), "same shape, grey");
        }

        [Test]
        public void OffseasonCamp_FullAreas_SayThreeAreFull_AndPickedTilesAreGold()
        {
            PlayerCareerSession p = TestCareers.Finished(1, Games);
            p.Data.Money = 50_000_000;
            Shell shell = Shell.BuildPlayer(_camera, p, OffseasonCampTests.Pages());
            shell.PlayerFinishSeason();
            Find(shell.Canvas, "Focus ThreePoint Basic").onClick.Invoke();
            Find(shell.Canvas, "Focus Physical Basic").onClick.Invoke();
            Find(shell.Canvas, "Focus Mental Basic").onClick.Invoke();

            Assert.That(Find(shell.Canvas, "Focus Rebounding Basic").GetComponentInChildren<Text>().text, Does.Contain("3곳 다 참"));
            Assert.That(Find(shell.Canvas, "Focus ThreePoint Basic").targetGraphic.color, Is.EqualTo(FixedPalette.Gold));
            Assert.That(shell.Canvas.GetComponentsInChildren<Image>().First(i => i.name == $"Line {TrainingLine.ThreePoint}").color, Is.EqualTo(FixedPalette.PickedRow));
            Assert.That(shell.Canvas.GetComponentsInChildren<Image>().First(i => i.name == "BaseBox").color, Is.EqualTo(FixedPalette.PickedRow));
        }

        [Test]
        public void PlayoffMvpAlone_ShowsTheChampionAndItsPlayoffPath()
        {
            PlayerCareerSession p = TestCareers.AtPlayoffBracket(1, Games);
            p.SeeAwards(p.PendingAwards);
            while (!p.IsFinished) p.SimulateDay();
            if (p.CurrentPlayoffAlert is { } gone && PlayerHomePage.IsOut(gone)) p.SeePlayoffAlert();   // 탈락 알림이 시상식보다 먼저 뜬다 (2026-11-18)
            Assume.That(p.PendingAwards.Count, Is.EqualTo(1));
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            AwardsCeremony c = ((PlayerHomePage)shell.PageOf(Page.PlayerHome)).Ceremony;
            c.ShowAll();

            Assert.That(c.ShowsChampion, Is.True);
            Assert.That(Named(c, "ChampionCard"), Is.Not.Null);
            IReadOnlyList<ChampionRound> path = ChampionPath.Of(p.Season.Playoffs, p.League);
            Assert.That(path.Count, Is.EqualTo(p.Season.Playoffs.Rounds.Count), "one series per round");
            Assert.That(path.All(r => r.Wins == Basketball.Sim.Seasons.PlayoffSeries.WinsNeeded && r.Losses < r.Wins), Is.True);
            Assert.That(path.Last().Final, Is.True);
            Assert.That(path.Last().Name, Is.EqualTo("파이널"));
            Assert.That(c.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("PathRound ")), Is.EqualTo(path.Count));
            int champ = p.Season.ChampionId.Value;
            Assert.That(Texts(c), Does.Contain(p.League.Teams[champ].Identity.KoreanName));
            Assert.That(Texts(c), Does.Contain(p.League.Teams[path.Last().OpponentId].Identity.KoreanName));
            Assert.That(Texts(c), Does.Contain($"{path.Last().Wins} – {path.Last().Losses}"));
            Assert.That(Named(c, "AwardsDone"), Is.Not.Null);
        }
    }
}
