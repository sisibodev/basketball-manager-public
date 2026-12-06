using System.Linq;
using Basketball.Sim.Data;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    public sealed class ReplayTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            // 카메라·UI·EventSystem 등 장면에 만든 최상위 오브젝트를 모두 지운다 (목록을 먼저 만들고 지운다)
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
            _root = null;
        }

        [TestCase("fictional")]
        [TestCase("parody")]
        public void Packs_LoadFromStreamingAssets(string packId)
        {
            DataPack pack = UnityPackLoader.Load(packId);
            Assert.That(pack.Teams.Count, Is.EqualTo(30));
        }

        [Test]
        public void UnknownKeyInPack_IsRejected()
        {
            Assert.Throws<DataPackException>(() => UnityPackLoader.Parse("{\"id\":\"x\",\"typo\":1}", "inline"));
        }

        [Test]
        public void CourtZones_MirrorWhenAttackingLeft()
        {
            Vector2 right = CourtLayout.Zone(CourtZone.LeftCorner, +1);
            Vector2 left = CourtLayout.Zone(CourtZone.LeftCorner, -1);
            Assert.That(left, Is.EqualTo(-right));
            Assert.That(Mathf.Abs(right.x), Is.LessThan(CourtLayout.HalfLength));
            Assert.That(Mathf.Abs(right.y), Is.LessThan(CourtLayout.HalfWidth));
        }

        [Test]
        public void JerseyNumbers_AreUniqueWithinATeam()
        {
            League league = LeagueGenerator.Generate(UnityPackLoader.Load("fictional"), new LeagueOptions(0), 1);
            foreach (var team in league.Teams)
            {
                var numbers = JerseyNumbers.Assign(team.Roster);
                Assert.That(numbers.Values.Distinct().Count(), Is.EqualTo(team.Roster.Count));
                Assert.That(numbers.Values.All(n => n >= 0 && n < 100));
            }
        }

        [Test]
        public void Bootstrap_ShowsTenPlayersInsideTheCourt_AtAnyTime()
        {
            _root = new GameObject("Replay");
            var bootstrap = _root.AddComponent<ReplayBootstrap>();
            bootstrap.Build();

            foreach (float seconds in new[] { 0f, 300f, 1500f, 2400f, 2880f })
            {
                bootstrap.View.Seek(seconds * 10f);
                var visible = bootstrap.View.Tokens.Where(t => t.Visible).ToList();
                Assert.That(visible.Count, Is.EqualTo(10), $"at {seconds}s");
                foreach (PlayerToken t in visible)
                {
                    Assert.That(Mathf.Abs(t.Position.x), Is.LessThanOrEqualTo(CourtLayout.HalfLength), $"{t.PlayerId} x at {seconds}s");
                    Assert.That(Mathf.Abs(t.Position.y), Is.LessThanOrEqualTo(CourtLayout.HalfWidth), $"{t.PlayerId} y at {seconds}s");
                }
            }
            bootstrap.Hud.Refresh();
        }

        [Test]
        public void SeekingToTheEnd_ShowsTheFinalScore()
        {
            _root = new GameObject("Replay");
            var bootstrap = _root.AddComponent<ReplayBootstrap>();
            bootstrap.Build();

            bootstrap.View.Seek(bootstrap.View.Timeline.LengthDs);
            GameResult r = bootstrap.View.Timeline.Result;
            Assert.That(bootstrap.View.Finished, Is.True);
            Assert.That(bootstrap.View.Frame.HomeScore, Is.EqualTo(r.HomeScore));
            Assert.That(bootstrap.View.Frame.AwayScore, Is.EqualTo(r.AwayScore));
        }
    }
}
