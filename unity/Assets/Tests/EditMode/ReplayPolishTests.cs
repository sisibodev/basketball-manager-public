using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 자유투 전 시계 멈춤, 블록 공 궤적, 딥 쓰리 자리
    public sealed class ReplayPolishTests
    {
        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private ReplayView NewView()
        {
            _root = new GameObject("Replay");
            var bootstrap = _root.AddComponent<ReplayBootstrap>();
            bootstrap.Build();
            bootstrap.View.Playing = false;
            return bootstrap.View;
        }

        private static PlayScript ScriptOf(int seed)
        {
            League league = LeagueGenerator.Generate(UnityPackLoader.Load("fictional"), new LeagueOptions(0), 1);
            return PlayScript.Build(ReplayTimeline.Build(GameSimulator.Simulate(new GameSetup(league.Teams[0], league.Teams[1], (ulong)seed))));
        }

        private static Beat FirstFreeThrow(ReplayView view) => view.Script.Beats.First(b => b.WalkToLine && b.EndDs > b.StartDs && b.StartDs > 100);

        [Test]
        public void FreeThrow_ClockStops_UntilPlayersAreOnTheLine_ThenTheShooterIsAtTheLine()
        {
            ReplayView view = NewView();
            Beat first = FirstFreeThrow(view);

            view.Seek(first.StartDs - 1);
            view.Step(0.2f);

            Assert.That(view.Holding, Is.True, "the clock stops at the first free throw");
            Assert.That(view.TimeDs, Is.EqualTo((float)first.StartDs), "stops exactly when the free throw beat starts");
            int clock = ReplayHud.ClockDs(view);

            int steps = 0;
            while (view.Holding && steps++ < 200)
            {
                Assert.That(ReplayHud.ClockDs(view), Is.EqualTo(clock), "the game clock does not run during the walk");
                view.Step(0.1f);
            }

            Assert.That(view.Holding, Is.False, "the hold always ends");
            Assert.That(steps, Is.LessThanOrEqualTo(Mathf.CeilToInt(ReplayView.HoldMaxSeconds / 0.1f) + 2));
            PlayerToken shooter = view.Tokens.First(t => t.PlayerId == first.Holder);
            Assert.That(Vector2.Distance(shooter.Position, first.From), Is.LessThan(3f), "the shooter is at the line before the ball leaves");
        }

        [Test]
        public void FreeThrow_ResultIsNotInTheFeed_BeforeTheBallIsThrown()
        {
            ReplayView view = NewView();
            Beat first = FirstFreeThrow(view);

            view.Seek(first.StartDs - 1);
            view.Step(0.2f);

            Assert.That(view.Holding, Is.True);
            for (int i = view.FeedIndex; i >= 0 && view.Timeline.Frames[i].TimeDs >= first.EventDs; i--)
            {
                Assert.That(view.Timeline.Frames[i].Event.Type, Is.Not.EqualTo(GameEventType.FreeThrow));
            }
        }

        [Test]
        public void Seek_DoesNotHold_AtTheSpotItJumpedTo()
        {
            ReplayView view = NewView();
            Beat first = FirstFreeThrow(view);

            view.Seek(first.StartDs);
            view.Step(0.1f);

            Assert.That(view.Holding, Is.False);
            Assert.That(view.TimeDs, Is.GreaterThan((float)first.StartDs));
        }

        [Test]
        public void BlockedShot_FliesTowardTheRim_NotTowardTheBlocker()
        {
            int blocks = 0;
            for (int seed = 1; seed <= 3; seed++)
            {
                foreach (Beat b in ScriptOf(seed).Beats.Where(x => x.Ball == BallAct.Shot && x.Blocker != 0))
                {
                    blocks++;
                    Vector2 toRim = CourtLayout.Basket(b.Dir) - b.From, toContact = b.DefSpots[b.Blocker] - b.From;
                    Assert.That(toContact.magnitude, Is.LessThanOrEqualTo(toRim.magnitude), "the block is between the shooter and the rim");
                    Assert.That(Vector2.Angle(toRim, toContact), Is.LessThan(25f), "the ball heads for the rim");
                }
            }
            Assert.That(blocks, Is.GreaterThan(0));
        }

        [TestCase(1)]
        [TestCase(-1)]
        public void DeepThree_LandsFurtherOut_AboveTheBreak_AndKeepsCorners(int dir)
        {
            Vector2 wing = CourtLayout.ShotWorld(CourtLayout.ToWorld(new Vector2(25f, 16f), dir), true, dir);
            Vector2 deep = CourtLayout.DeepThreeWorld(wing, dir);
            Assert.That(CourtLayout.ThreeGap(deep, dir), Is.EqualTo(CourtLayout.ThreeMargin + CourtLayout.DeepThreeExtra).Within(0.05f));

            Vector2 corner = CourtLayout.ShotWorld(CourtLayout.ToWorld(new Vector2(42f, 23f), dir), true, dir);
            Assert.That(CourtLayout.DeepThreeWorld(corner, dir), Is.EqualTo(corner));
        }
    }
}
