using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Replay;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 내 기록 카드(턴오버 칸 · 이름 옆 +/−), 경기 수 표시, 우리 팀 부상 소식 (경기 뒤 알림 · 오늘 선발 이유 · 결장 중 한 줄)
    public sealed class TeamInjuryTests
    {
        private const int Games = 40;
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

        private static PlayerCareerSession NewCareer(ulong seed = 1) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);

        private static int MySide(GameResult r, int myId) =>
            r.Home.Lines.Any(l => l.Player.Id == myId) ? GameResult.HomeSide : GameResult.AwaySide;

        [Test]
        public void LiveBox_CountsTurnovers_LikeTheBoxScore()
        {
            PlayerCareerSession p = NewCareer();
            GameResult r = p.PlayNextGame();
            ReplayTimeline tl = ReplayTimeline.Build(r);
            var live = LiveBox.At(tl, tl.LengthDs);
            foreach (PlayerLine l in r.Home.Lines.Concat(r.Away.Lines))
            {
                Assert.That(live[l.Player.Id].Tov, Is.EqualTo(l.Tov), l.Player.KoreanName);
            }
            Assert.That(r.Home.Lines.Concat(r.Away.Lines).Sum(l => l.Tov), Is.GreaterThan(0));
        }

        [Test]
        public void SeasonGames_ShowsGamesPlayedOutOfTheSeason()
        {
            PlayerCareerSession p = NewCareer();
            for (int i = 0; i < 3; i++) p.PlayNextGame();
            int played = p.Season.Standings.Of(p.TeamId).Games;
            Assert.That(played, Is.EqualTo(3));
            Assert.That(Labels.SeasonGames(p.Season, p.TeamId), Is.EqualTo($"{Games}경기 중 3경기"));
        }

        [Test]
        public void PlusMinusColor_GreenUp_RedDown()
        {
            Theme t = ThemeSettings.Current;
            Assert.That(MyGameScreen.PlusMinusColor(5, t), Is.EqualTo(t.SideGood));
            Color down = MyGameScreen.PlusMinusColor(-3, t);
            Assert.That(down.r, Is.GreaterThan(down.g).And.GreaterThan(down.b), "red");
            Assert.That(MyGameScreen.PlusMinusText(5), Is.EqualTo("+5"));
            Assert.That(MyGameScreen.PlusMinusText(-3), Is.EqualTo("-3"));
        }

        [Test]
        public void TeammateInjury_IsListed_Drawn_AndShownAsOutAtHome()
        {
            for (ulong seed = 1; seed <= 6; seed++)
            {
                PlayerCareerSession p = NewCareer(seed);
                for (int i = 0; i < Games; i++)
                {
                    GameResult r = p.PlayNextGame();
                    if (r == null) break;
                    int side = MySide(r, p.MyId);
                    var rows = TeamInjuryNotice.ThisGame(r, side, p.MyId);
                    if (rows.Count == 0) continue;

                    TestContext.WriteLine($"seed {seed} game {i}: {string.Join(", ", rows.Select(x => $"{x.Player.KoreanName} {x.Report.GamesOut}"))}");
                    Assert.That(rows.All(x => x.Player.Id != p.MyId && x.Report.Side == side), Is.True, "teammates only");
                    TeamBox ours = side == GameResult.HomeSide ? r.Home : r.Away;
                    Assert.That(rows.All(x => ours.Lines.Any(l => l.Player.Id == x.Player.Id)), Is.True);

                    Canvas canvas = Ui.Root("InjuryCanvas", null);
                    RectTransform stage = Ui.Stage(canvas.transform, "Stage");
                    int closed = 0;
                    TeamInjuryNotice.Draw(stage, ThemeSettings.Current, ours.Team.Identity.KoreanName, rows, "SG 주전이 빠져", () => closed++);
                    string[] texts = stage.GetComponentsInChildren<Text>().Select(x => x.text).ToArray();
                    Assert.That(texts, Does.Contain("우리 팀 부상 소식"));
                    Assert.That(texts, Does.Contain(rows[0].Player.KoreanName));
                    stage.GetComponentsInChildren<Button>().First(b => b.name == "TeamInjuryOk").onClick.Invoke();
                    Assert.That(closed, Is.EqualTo(1));

                    TeamInjury longest = rows.OrderByDescending(x => x.Report.GamesOut).First();
                    if (longest.Report.GamesOut > 1)
                    {
                        Assert.That(TeamInjuryNotice.OutLine(p), Does.Contain(longest.Player.KoreanName), "still out at home");
                    }
                    return;
                }
            }
            Assert.Fail("no teammate was injured in any league");
        }

        [Test]
        public void StarterReason_OnlyWhenIMoveFromBenchToStarter()
        {
            int reasons = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                PlayerCareerSession p = NewCareer(seed);
                GameResult previous = null;
                for (int i = 0; i < Games; i++)
                {
                    GameResult r = p.PlayNextGame();
                    if (r == null) break;
                    string reason = TeamInjuryNotice.StarterReason(r, previous, p.MyId, p.Season);
                    if (reason != null)
                    {
                        reasons++;
                        TestContext.WriteLine($"seed {seed} game {i}: {reason}");
                        TeamBox now = MySide(r, p.MyId) == GameResult.HomeSide ? r.Home : r.Away;
                        TeamBox before = MySide(previous, p.MyId) == GameResult.HomeSide ? previous.Home : previous.Away;
                        Assert.That(now.Lines.First(l => l.Player.Id == p.MyId).Started, Is.True);
                        Assert.That(before.Lines.First(l => l.Player.Id == p.MyId).Started, Is.False);
                        Assert.That(reason, Does.StartWith("주전 "));
                    }
                    previous = r;
                }
            }
            TestContext.WriteLine($"{reasons} starter reasons");
        }

        [Test]
        public void MyScenes_NameMyFouls_InDetail()
        {
            PlayerCareerSession p = NewCareer();
            int checkedFouls = 0;
            for (int i = 0; i < Games && checkedFouls == 0; i++)
            {
                GameResult r = p.PlayNextGame();
                if (r == null) break;
                ReplayTimeline tl = ReplayTimeline.Build(r);
                var scenes = MyScenes.Find(tl, p.MyId);
                foreach (ReplayFrame f in tl.Frames.Where(f => f.Event.Type == GameEventType.Foul && f.Event.PlayerId == p.MyId))
                {
                    int at = MyScenes.At(scenes, f.TimeDs);
                    Assert.That(at, Is.GreaterThanOrEqualTo(0));
                    string name = ReplayTimeline.FoulName(f.Event);
                    TestContext.WriteLine($"{f.Text} → scene \"{scenes[at].Label}\"");
                    Assert.That(name, Does.StartWith("수비 파울 · ").Or.StartWith("공 없는 곳 파울 · ").Or.EqualTo("슈팅 파울").Or.StartWith("공격자 파울").Or.Contain("테크니컬").Or.Contain("플래그런트"));
                    if (scenes[at].Label == name || scenes[at].Label.Contains(name)) checkedFouls++;
                }
            }
            Assert.That(checkedFouls, Is.GreaterThan(0), "a foul of mine shows its kind in the scene name");
        }

        [Test]
        public void MyLineCard_ShowsThePositionPlayedNow_SameAsTheToken()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            for (MyGameScreen game = shell.PlayerPlayNextGame(); game != null; game = shell.PlayerPlayNextGame())
            {
                float stop = game.View.Timeline.LengthDs;
                for (float at = 0f; at < stop; at += 300f)
                {
                    if (!MyGameFlow.IsOnCourt(game.View.Timeline, (int)at, p.MyId)) continue;
                    game.View.Seek(at);
                    game.Advance(0f);
                    string label = game.View.Tokens.First(x => x.PlayerId == p.MyId).PositionLabel;
                    Assert.That(label, Is.Not.Null);
                    Assert.That(game.PositionNow(p.Me), Is.EqualTo(label));
                    return;
                }
                game.SkipToEnd();
            }
            Assert.Fail("my player never played");
        }

        [Test]
        public void MyLineCard_ShowsEveryStatInACell_AndMinutesBesideTheName()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            MyGameScreen game = shell.PlayerPlayNextGame();
            if (game.Mode != MyGameView.Court) game.WatchFromBench();
            game.Advance(0.1f);
            Transform card = game.Hud.GetComponentsInChildren<Transform>().First(x => x.name == "MyLine");
            string[] texts = card.GetComponentsInChildren<Text>().Select(x => x.text).ToArray();
            foreach (string head in MyGameScreen.MyLineHeads) Assert.That(texts, Does.Contain(head));
            Assert.That(texts.Any(x => x.Contains("출전")), Is.True, "minutes sit on the second line under my name");
            Assert.That(texts.Any(x => x.Contains("(+/−)")), Is.False, "+/- moved from beside the name into a cell");
            Assert.That(texts.Any(x => x.Contains("· 오늘")), Is.False);
        }
    }
}
