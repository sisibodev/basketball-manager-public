using System.Linq;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 사운드 옵션: 기본값, 종류별 끄기, 림 소리 고르기, 사운드 패널 (육성 모드·감독 모드 경기 화면)
    public sealed class SoundTests
    {
        [Test]
        public void UiSounds_AreShortAndAudible_AndSelectIsLongerThanClick()
        {
            float[] click = Basketball.Unity.UI.UiSound.ClickSamples(), select = Basketball.Unity.UI.UiSound.SelectSamples();
            Assert.That(click.Length, Is.LessThan(44100 / 10));
            Assert.That(select.Length, Is.GreaterThan(click.Length));
            Assert.That(System.Linq.Enumerable.Max(click, x => Mathf.Abs(x)), Is.GreaterThan(0.1f));
            Assert.That(System.Linq.Enumerable.Max(select, x => Mathf.Abs(x)), Is.GreaterThan(0.1f));
        }

        private static readonly string[] Keys =
        {
            SoundSettings.Key, SoundSettings.VolumeKey, SoundSettings.CrowdKey, SoundSettings.RimKey,
            "sound.kind.dribble", "sound.kind.shot", "sound.kind.whistle", "sound.kind.applause",
        };

        private (string key, bool had, int value)[] _saved;
        private GameObject _root, _hud;

        [SetUp]
        public void SetUp()
        {
            _saved = Keys.Select(k => (k, PlayerPrefs.HasKey(k), PlayerPrefs.GetInt(k))).ToArray();
            foreach (string k in Keys) PlayerPrefs.DeleteKey(k);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
            if (_hud != null) Object.DestroyImmediate(_hud);
            foreach ((string key, bool had, int value) in _saved)
            {
                if (had) PlayerPrefs.SetInt(key, value);
                else PlayerPrefs.DeleteKey(key);
            }
        }

        [Test]
        public void Defaults_SoundOnAt80_CrowdOff_MediumRim()
        {
            Assert.That(SoundSettings.On, Is.True);
            Assert.That(SoundSettings.Volume, Is.EqualTo(SoundSettings.DefaultVolume).And.EqualTo(80));
            Assert.That(SoundSettings.IsOn(SoundKind.Dribble) && SoundSettings.IsOn(SoundKind.Shot) && SoundSettings.IsOn(SoundKind.Whistle) && SoundSettings.IsOn(SoundKind.Applause), Is.True);
            Assert.That(SoundSettings.IsOn(SoundKind.Crowd), Is.False, "the crowd murmur starts off");
            Assert.That(SoundSettings.Rim, Is.EqualTo(0));
            SoundSettings.Volume = 150;
            Assert.That(SoundSettings.Volume, Is.EqualTo(100), "clamped");
        }

        [Test]
        public void EveryRimChoice_HasItsSounds()
        {
            for (int i = 0; i < SoundSettings.RimNames.Length; i++)
            {
                Assert.That(ReplaySound.RimSample(i), Is.Not.Null, SoundSettings.RimNames[i]);
            }
            foreach (string prefix in new[] { "rim_real", "impactMetal_medium", "impactMetal_heavy", "impactTin_medium" })
            {
                int count = prefix == "rim_real" ? ReplaySound.RealRimClips : 3;   // 실제 림 (녹음)은 다섯 가지
                for (int n = 0; n < count; n++) Assert.That(Resources.Load<AudioClip>($"Audio/{prefix}_00{n}"), Is.Not.Null, $"{prefix}_00{n}");
            }
            Assert.That(SoundSettings.Rim, Is.EqualTo(0), "림 소리는 실제 림 (녹음)으로 고정 (작업 89)");
            Assert.That(ReplaySound.RimClips.Length, Is.EqualTo(ReplaySound.RealRimClips), "실제 림 (녹음)은 rim_real_000~004 다섯 가지");
        }

        [Test]
        public void TurningEveryKindOff_IsSilent_TurningOneBackOn_PlaysOnlyThat()
        {
            ReplayBootstrap bootstrap = NewReplay();
            ReplayView view = bootstrap.View;
            ReplaySound sound = view.GetComponent<ReplaySound>();
            foreach (SoundKind k in new[] { SoundKind.Dribble, SoundKind.Shot, SoundKind.Whistle, SoundKind.Applause }) SoundSettings.Set(k, false);
            Run(view, sound, 300);
            Assert.That(sound.Played, Is.EqualTo(0), "every kind off");

            SoundSettings.Set(SoundKind.Dribble, true);
            Run(view, sound, 300);
            TestContext.WriteLine($"dribbles only: {sound.Played}");
            Assert.That(sound.Played, Is.GreaterThan(0), "dribbles come back");
        }

        [Test]
        public void Panel_TogglesKinds_HasNoRimPicker_SetsVolume()
        {
            _root = new GameObject("Panel");
            Canvas canvas = Ui.Root("SoundCanvas", null);
            canvas.transform.SetParent(_root.transform, false);
            RectTransform stage = Ui.Stage(canvas.transform, "Stage");
            int changed = 0, closed = 0;
            SoundPanel.Build(stage, 100f, 100f, ThemeSettings.Current, () => changed++, () => closed++);

            Button(stage, "Toggle Dribble").onClick.Invoke();
            Assert.That(SoundSettings.IsOn(SoundKind.Dribble), Is.False);
            Button(stage, "Toggle Crowd").onClick.Invoke();
            Assert.That(SoundSettings.Crowd, Is.True);
            Assert.That(stage.GetComponentsInChildren<Button>().Any(b => b.name.StartsWith("Rim ")), Is.False, "the rim sound is fixed (작업 89)");
            Button(stage, "All").onClick.Invoke();
            Assert.That(SoundSettings.On, Is.False);
            Assert.That(changed, Is.EqualTo(3), "each change asks for a redraw");

            stage.GetComponentsInChildren<Slider>().Single(s => s.name == "Volume").value = 35;
            Assert.That(SoundSettings.Volume, Is.EqualTo(35));
            Assert.That(stage.GetComponentsInChildren<Text>().Any(t => t.name == "VolumeValue" && t.text == "35"), Is.True);

            Button(stage, "SoundBlocker").onClick.Invoke();
            Assert.That(closed, Is.EqualTo(1), "a click outside closes it");
        }

        [Test]
        public void ManagerReplay_SoundButton_OpensThePanel()
        {
            ReplayBootstrap bootstrap = NewReplay();
            ReplayHud hud = bootstrap.Hud;
            Assert.That(hud.SoundOpen, Is.False);
            hud.ToggleSoundPanel();
            Assert.That(hud.SoundOpen, Is.True);
            Assert.That(hud.GetComponentsInChildren<Transform>().Any(t => t.name == "SoundPanel"), Is.True);
            Assert.That(hud.GetComponentsInChildren<Text>().Any(t => t.text == "소리 ▲"), Is.True);
            hud.ToggleSoundPanel();
            Assert.That(hud.SoundOpen, Is.False);
        }

        private ReplayBootstrap NewReplay()
        {
            _root = new GameObject("Replay");
            var bootstrap = _root.AddComponent<ReplayBootstrap>();
            bootstrap.Build();
            bootstrap.View.Playing = false;
            _hud = bootstrap.Hud.gameObject;
            return bootstrap;
        }

        private static void Run(ReplayView view, ReplaySound sound, int steps)
        {
            sound.Tick();
            for (int i = 0; i < steps; i++)
            {
                view.Step(0.2f);
                sound.Tick();
            }
        }

        private static Button Button(Component root, string name) =>
            root.GetComponentsInChildren<Button>().First(b => b.name == name);
    }
}
