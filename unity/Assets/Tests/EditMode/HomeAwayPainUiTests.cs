using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Rankings;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 규칙 판 35 홈·원정 강세 · 통증 표시 (확정 시안 페이즈 53: 순위표 B · 다음 경기 카드 A · 경기 소개 A · 통증 B)
    public sealed class HomeAwayPainUiTests
    {
        private const int Games = 40;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-homeaway-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            JerseyNumbers.ClearPins();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
            {
                Object.DestroyImmediate(go);
            }
        }

        private static PlayerCareerSession NewCareer(ulong seed = 1) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);

        private Shell Build(PlayerCareerSession p) => Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());

        private static IEnumerable<string> Texts(Shell shell) => shell.Canvas.GetComponentsInChildren<Text>(true).Select(t => t.text);

        // 21번째 경기부터 강세가 생길 수 있다: 그만큼 치른다
        private static PlayerCareerSession Played(int games)
        {
            PlayerCareerSession p = NewCareer();
            Assume.That(p.Season.Options.UsesHomeAwayForm, Is.True, "player careers use rules 35");
            for (int i = 0; i < games && !p.IsFinished; i++) p.PlayNextGame();
            return p;
        }

        // ── 말 ──

        [Test]
        public void EffectWords_FollowTheSideOfTheGame()
        {
            Assert.That(HomeAwayText.EffectName(HomeAwayStrength.Home, true), Is.EqualTo("홈 강세"));
            Assert.That(HomeAwayText.EffectName(HomeAwayStrength.Home, false), Is.EqualTo("원정 약세"));
            Assert.That(HomeAwayText.EffectName(HomeAwayStrength.Away, false), Is.EqualTo("원정 강세"));
            Assert.That(HomeAwayText.EffectName(HomeAwayStrength.Away, true), Is.EqualTo("홈 약세"));
            Assert.That(HomeAwayText.EffectName(HomeAwayStrength.None, true), Is.Null);
            Assert.That(HomeAwayText.ShortTag(HomeAwayStrength.Home, true), Is.EqualTo("강세 +3%"));
            Assert.That(HomeAwayText.ShortTag(HomeAwayStrength.Home, false), Is.EqualTo("약세 −3%"));
            Assert.That(HomeAwayText.ShortTag(HomeAwayStrength.None, false), Is.Null);
            Assert.That(HomeAwayText.IntroChip(HomeAwayStrength.Away, false), Is.EqualTo("원정 강세 · 컨디션 +3%"));
            Assert.That(HomeAwayText.IntroChip(HomeAwayStrength.Away, true), Is.EqualTo("홈 약세 · 컨디션 −3%"));
            Assert.That(HomeAwayText.IntroChip(HomeAwayStrength.None, true), Is.Null);
            Assert.That(HomeAwayText.Pct(850), Is.EqualTo(".850"));
            Assert.That(HomeAwayText.Pct(1000), Is.EqualTo("1.000"));
            Assert.That(HomeAwayText.Pct(0), Is.EqualTo(".000"));
        }

        [Test]
        public void Strength_MatchesTheRule_TwentyGamesAndAGapOf150()
        {
            Assert.That(HomeAwayText.Of(10, 0, 0, 9), Is.EqualTo(HomeAwayStrength.None), "19 games: not yet");
            Assert.That(HomeAwayText.Of(18, 2, 13, 8), Is.EqualTo(HomeAwayStrength.Home), ".900 vs .619");
            Assert.That(HomeAwayText.Of(17, 3, 13, 8), Is.EqualTo(HomeAwayStrength.None), ".850 vs .619: home needs .250");
            Assert.That(HomeAwayText.Of(10, 10, 17, 4), Is.EqualTo(HomeAwayStrength.Away));
            Assert.That(HomeAwayText.Of(13, 7, 13, 8), Is.EqualTo(HomeAwayStrength.None), ".650 vs .619");
        }

        // ── 순위표 B안 ──

        [Test]
        public void Standings_StrongTeamsGetArrows_OthersStayPlain_AndTheLegendIsShown()
        {
            PlayerCareerSession p = Played(26);
            Shell shell = Build(p);
            shell.Navigate(Page.Standings);
            ((StandingsPage)shell.PageOf(Page.Standings)).SelectTab(StandingsTab.Conferences);

            List<TeamRecord> all = p.League.Teams.Select(t => p.Season.Standings.Of(t.Id)).ToList();
            List<TeamRecord> strong = all.Where(r => p.Season.StrengthOf(r.TeamId) != HomeAwayStrength.None).ToList();
            Assume.That(strong, Is.Not.Empty, "some team is strong after 26 games");
            Text[] cells = shell.Canvas.GetComponentsInChildren<Text>(true).Where(t => t.name.StartsWith("Cell") && (t.name.EndsWith(" 홈") || t.name.EndsWith(" 원정"))).ToArray();
            Assert.That(cells.Count(c => c.text.Contains("▲")), Is.EqualTo(strong.Count), "one ▲ per strong team");
            Assert.That(cells.Count(c => c.text.Contains("▼")), Is.EqualTo(strong.Count), "one ▼ per strong team");
            Assert.That(cells.Count(c => !c.text.Contains("▲") && !c.text.Contains("▼")), Is.EqualTo((all.Count - strong.Count) * 2), "the rest are plain records");
            Assert.That(Texts(shell).Any(t => t.Contains("강세 = 21번째 경기부터")), Is.True, "legend line");

            // 우리 팀 줄: 홈 · 원정 승률 칸, 강세면 꼬리표
            TeamRecord mine = p.Season.Standings.Of(p.TeamId);
            Assert.That(Texts(shell), Has.Some.EqualTo($"홈 · 승률 {HomeAwayText.Pct(HomeAwayForm.HomePermille(mine))}"));
            Assert.That(Texts(shell), Has.Some.EqualTo($"원정 · 승률 {HomeAwayText.Pct(HomeAwayForm.AwayPermille(mine))}"));
            bool hasTag = shell.Canvas.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "StrengthTag");
            Assert.That(hasTag, Is.EqualTo(p.Season.StrengthOf(p.TeamId) != HomeAwayStrength.None), "tag only for a strong team");
        }

        [Test]
        public void Standings_EarlySeason_HasNoArrows()
        {
            PlayerCareerSession p = Played(3);
            Shell shell = Build(p);
            shell.Navigate(Page.Standings);
            ((StandingsPage)shell.PageOf(Page.Standings)).SelectTab(StandingsTab.Conferences);
            Text[] cells = shell.Canvas.GetComponentsInChildren<Text>(true).Where(t => t.name.StartsWith("Cell") && (t.name.EndsWith(" 홈") || t.name.EndsWith(" 원정"))).ToArray();
            Assert.That(cells, Is.Not.Empty);
            Assert.That(cells.Any(t => t.text.Contains("▲") || t.text.Contains("▼")), Is.False, "no team has 20 games yet");
            Assert.That(shell.Canvas.GetComponentsInChildren<RectTransform>(true).Any(r => r.name == "StrengthTag"), Is.False);
        }

        // ── 다음 경기 카드 A안 ──

        [Test]
        public void HomeNextCard_ShowsTodaysSideRecord_ForBothTeams_AndATagOnlyWithAnEffect()
        {
            PlayerCareerSession p = Played(26);
            Shell shell = Build(p);
            shell.Navigate(Page.PlayerHome);
            RectTransform card = shell.Canvas.GetComponentsInChildren<RectTransform>().FirstOrDefault(r => r.name == "Next" && r.Find("MatchBand") != null);
            Assume.That(card, Is.Not.Null, "there is a next game");
            foreach (string side in new[] { "Mine", "Their" })
            {
                Text line = card.Find($"{side} HomeAway").GetComponent<Text>();
                Assert.That(line.text, Does.StartWith("홈 ").Or.StartWith("원정 "));
                Assert.That(card.Find($"{side} HomeAwayPct").GetComponent<Text>().text, Does.Match(@"^(1)?\.\d{3}$"));
            }
            ScheduledGame? next = p.NextScheduledGame();
            Assume.That(next.HasValue, Is.True);
            bool home = next.Value.HomeId == p.TeamId;
            int opp = home ? next.Value.AwayId : next.Value.HomeId;
            bool mineTag = HomeAwayText.ShortTag(p.Season.StrengthOf(p.TeamId), home) != null;
            bool theirTag = HomeAwayText.ShortTag(p.Season.StrengthOf(opp), !home) != null;
            Assert.That(card.Find("Mine HomeAwayTag") != null, Is.EqualTo(mineTag));
            Assert.That(card.Find("Their HomeAwayTag") != null, Is.EqualTo(theirTag));
            Assert.That(((RectTransform)card.Find("Role")).sizeDelta.y, Is.EqualTo(57f), "tiles shrank to keep the card size");
        }

        // ── 통증 B안 ──

        [Test]
        public void Roster_PainedPlayer_ShowsLoweredOvrInOrange_AndPainState()
        {
            PlayerCareerSession p = Played(26);
            Team team = p.League.Teams.FirstOrDefault(t => p.Season.HurtPlayers(t.Id).Any(id => p.Season.InjuryGamesRemaining(id) == 0));
            Assume.That(team, Is.Not.Null, "someone is playing hurt after 26 games");
            int id = p.Season.HurtPlayers(team.Id).First(x => p.Season.InjuryGamesRemaining(x) == 0);
            Player pl = team.Roster.First(x => x.Id == id);
            Shell shell = Build(p);
            shell.ShowTeamRoster(team.Id);

            Text ovr = shell.Canvas.GetComponentsInChildren<Text>(true).First(t => t.name == $"Cell {id} 종합");
            Assert.That(ovr.text, Is.EqualTo(PlayingHurt.DisplayOvr(pl).ToString()));
            Assert.That(PlayingHurt.DisplayOvr(pl), Is.LessThan(pl.DisplayOvr), "lowered");
            Assert.That(ovr.color, Is.EqualTo(HomeAwayText.Pain));
            Assert.That(shell.Canvas.GetComponentsInChildren<Text>(true).First(t => t.name == $"Cell {id} 종합 Was").text, Is.EqualTo(pl.DisplayOvr.ToString()));
            Text state = shell.Canvas.GetComponentsInChildren<Text>(true).First(t => t.name == $"Cell {id} 상태");
            Assert.That(state.text, Does.Contain($"통증 {p.Season.PainGamesLeft(id)}경기").And.Contain("뛴다"));
        }

        [Test]
        public void TeamInjuryNotice_PainRow_SaysNoAbsence()
        {
            PlayerCareerSession p = NewCareer();
            Player pl = p.Team.Roster.First(x => x.Id != p.MyId);
            var rows = new[] { new TeamInjury { Player = pl, Starter = true, PainGames = PlayingHurt.Games, Report = new InjuryReport(pl.Id, 0, 0, 0) } };
            Transform stage = Ui.Stage(Ui.Root("Root", _camera).transform, "Overlay");
            TeamInjuryNotice.Draw(stage, ThemeSettings.Current, p.Team.Identity.KoreanName, rows, null, () => { });
            Text[] texts = stage.GetComponentsInChildren<Text>(true);
            Text level = texts.First(t => t.name == "Level");
            Assert.That(level.text, Is.EqualTo("통증 · 결장 없음"));
            Assert.That(level.color, Is.EqualTo(HomeAwayText.Pain));
            Assert.That(texts.First(t => t.name == "Out").text, Does.Contain("경기 능력치 −5%"));
            Assert.That(TeamInjuryNotice.StartChance(rows, null, p.Me), Is.Null, "a pained starter keeps playing");
        }

        [Test]
        public void PainsThisGame_ListsOnlyFreshPains()
        {
            PlayerCareerSession p = NewCareer();
            for (int i = 0; i < 30 && !p.IsFinished; i++)
            {
                GameResult r = p.PlayNextGame();
                if (r == null) continue;
                int side = r.Home.Lines.Any(l => l.Player.Id == p.MyId) ? GameResult.HomeSide : GameResult.AwaySide;
                foreach (TeamInjury row in TeamInjuryNotice.PainsThisGame(r, side, p.MyId, p.Season))
                {
                    Assert.That(p.Season.PainGamesLeft(row.Player.Id), Is.EqualTo(PlayingHurt.Games));
                    Assert.That(row.Pain, Is.True);
                    Assert.That(row.Player.Id, Is.Not.EqualTo(p.MyId));
                }
            }
        }
    }
}
