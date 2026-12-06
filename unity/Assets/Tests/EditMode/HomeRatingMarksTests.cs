using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 내 능력치 카드: 시즌 시작 때 깎인 능력치는 "−N" (다시 오르면 사라진다), 지금 훈련으로 오르는 능력치는 파란 이름.
    // 소리 설정은 경기 화면에서 '설정·저장'으로 옮겼다
    public sealed class HomeRatingMarksTests
    {
        private Camera _camera;

        [SetUp]
        public void SetUp() => _camera = new GameObject("Camera").AddComponent<Camera>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
                Object.DestroyImmediate(go);
        }

        private static PlayerCareerSession NewCareer() =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20);

        [Test]
        public void Drops_AreOnlyTheRatingsThatWentDown()
        {
            Assert.That(PlayerCareerSession.Drops(new[] { 70, 60, 50 }, new[] { 68, 61, 50 }), Is.EqualTo(new[] { 2, 0, 0 }));
        }

        [Test]
        public void SeasonDrop_Shows_UntilThatRatingRisesAgain()
        {
            PlayerCareerSession p = NewCareer();
            int value = p.Me.Ratings[RatingId.Speed];
            var drops = new int[RatingIds.Count];
            drops[(int)RatingId.Speed] = 3;
            p.Data.SeasonDrops = drops;
            p.Data.SeasonStart = p.Me.Ratings.ToArray().Select(v => v * 100).ToArray();
            Assert.That(p.SeasonDrop(RatingId.Speed), Is.EqualTo(3));
            Assert.That(p.SeasonDrop(RatingId.Pass), Is.EqualTo(0));

            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.PlayerHome);
            var names = shell.Canvas.GetComponentsInChildren<Transform>().Select(t => t.name).ToList();
            Assert.That(names, Does.Contain($"RatingDown {RatingId.Speed}"));

            p.Data.SeasonStart[(int)RatingId.Speed] = (value - 1) * 100;   // 이번 시즌에 한 번 올랐다
            Assert.That(p.SeasonDrop(RatingId.Speed), Is.EqualTo(0));
        }

        [Test]
        public void OptionsWindow_HasTheSoundTab()
        {
            PlayerCareerSession p = NewCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.Saves);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "Sound"), Is.False, "sound moved to the options window (작업 89)");
            shell.OpenOptions();
            shell.Options.Pick(Basketball.Unity.Options.OptionsTab.Sound);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "SoundAll"), "the sound tab has the on/off pill");
        }
    }
}
