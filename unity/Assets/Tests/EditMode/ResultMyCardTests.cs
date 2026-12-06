using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Results;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 경기 요약 내 활약: 고정 4칸(득점·리바·어시·출전) + 0이 아닌 기록만 칩 (턴오버·파울은 뛰었으면 항상)
    public sealed class ResultMyCardTests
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

        private static PlayerLine MineIn(GameResult r, int myId) =>
            r.Home.Lines.Concat(r.Away.Lines).FirstOrDefault(l => l.Player.Id == myId);

        [Test]
        public void MyCard_ShowsFourFixedCells_AndOnlyNonZeroExtras()
        {
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20);
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            for (int game = 0; game < 10; game++)
            {
                GameResult r = p.PlayNextGame();
                PlayerLine mine = MineIn(r, p.MyId);
                if (mine == null || !mine.Played) continue;
                shell.ShowResult(r, 0);
                List<string> names = shell.Canvas.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();

                Assert.That(names.Where(n => n.StartsWith("Mine ")), Is.EquivalentTo(new[] { "Mine 득점", "Mine 리바", "Mine 어시", "Mine 출전" }));
                Assert.That(names, Does.Contain("Extra 턴오버"), "turnovers show as a chip whenever I played");
                Assert.That(names.Contains("Doubles"), Is.EqualTo(mine.DoubleDigits >= 2), "a double-double (or more) shows as a pill");

                IReadOnlyList<(string k, string v)> extras = ResultPage.TodayExtras(mine);
                Assert.That(names.Where(n => n.StartsWith("Extra ")), Is.EquivalentTo(extras.Select(e => $"Extra {e.k}")));
                Assert.That(names.Contains("ExtraHead"), Is.EqualTo(extras.Count > 0), "the chip row hides when nothing is in it");
                Assert.That(extras.Any(e => e.k == "스틸"), Is.EqualTo(mine.Stl > 0));
                Assert.That(extras.Any(e => e.k == "블록"), Is.EqualTo(mine.Blk > 0));
                Assert.That(extras.Any(e => e.k == "3점"), Is.EqualTo(mine.Tpa > 0));
                Assert.That(extras.Any(e => e.k == "공격 리바"), Is.EqualTo(mine.Reb > 0), "rebounds split into offensive and defensive chips");
                if (mine.Reb > 0) Assert.That(extras.Take(2).Select(e => e.v), Is.EqualTo(new[] { mine.Orb.ToString(), mine.Drb.ToString() }));
                return;
            }
            Assert.Inconclusive("never played in 10 games");
        }

        // 더블더블·트리플더블은 경기마다 세어 시즌이 끝나면 시즌별 기록으로 넘어가고, 커리어 기록·수상 태그에 통산으로 보인다
        [Test]
        public void Doubles_AreCountedEachGame_AndCarriedIntoTheCareerRecord()
        {
            PlayerCareerSession p = null;
            int[] expected = null;
            // 더블더블이 나오는 시즌을 찾는다 (센터 리바운더라도 신인 첫 시즌은 없을 수 있다)
            for (ulong seed = 1; seed <= 8 && (expected == null || expected.Sum() == 0); seed++)
            {
                p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                    new MyPlayerSpec("", "강도윤", Position.C, PlayerBuild.Rebounder, 211), 7, seed, 20);
                expected = new int[MultiDoubles.Kinds];
                while (!p.IsFinished)
                {
                    GameResult r = p.SimulateDay();
                    if (r == null) continue;
                    PlayerLine mine = MineIn(r, p.MyId);
                    int kind = mine == null || !mine.Played ? -1 : MultiDoubles.KindOf(mine.DoubleDigits);
                    if (kind >= 0) expected[kind]++;
                }
                Assert.That(p.Data.SeasonDoubles.Length == 0 ? new int[MultiDoubles.Kinds] : p.Data.SeasonDoubles, Is.EqualTo(expected), $"seed {seed}");
            }
            if (expected.Sum() == 0) Assert.Inconclusive("no double-double in 8 seasons");

            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            p.FinishSeason();
            CareerSeasonLine last = p.Data.Seasons.Last();
            Assert.That(new[] { last.DoubleDoubles, last.TripleDoubles, last.QuadrupleDoubles }, Is.EqualTo(expected));
            Assert.That(p.Data.SeasonDoubles.Sum(), Is.EqualTo(0), "the new season starts from zero");
            List<string> tags = CareerRecordPage.Doubles(p.Data.Seasons).ToList();
            for (int k = 0; k < MultiDoubles.Kinds; k++)
            {
                Assert.That(tags.Contains($"{MultiDoubles.Names[k]} 통산 {expected[k]}회"), Is.EqualTo(expected[k] > 0));
            }
        }
    }
}
