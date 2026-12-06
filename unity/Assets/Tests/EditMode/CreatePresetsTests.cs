using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 선수 만들기: 포지션 추천 스탯 버튼과 프리셋 5칸 (저장 → 다른 값으로 바꾼 뒤 불러오기)
    public sealed class CreatePresetsTests
    {
        private const int Games = 20;
        private readonly string[] _saved = new string[CreatePresets.Slots];
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            for (int i = 0; i < CreatePresets.Slots; i++)
            {
                _saved[i] = PlayerPrefs.GetString(CreatePresets.Key(i), null);
                PlayerPrefs.DeleteKey(CreatePresets.Key(i));
            }
            _camera = new GameObject("Camera").AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < CreatePresets.Slots; i++)
            {
                if (_saved[i] == null) PlayerPrefs.DeleteKey(CreatePresets.Key(i));
                else PlayerPrefs.SetString(CreatePresets.Key(i), _saved[i]);
            }
            PlayerPrefs.Save();
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
                Object.DestroyImmediate(go);
        }

        private PlayerCreateScreen Open() =>
            PlayerCreateScreen.Build(_camera, "fictional", UnityRulesLoader.DefaultRulesId, 3, Games, null, null);

        private static Button Find(Component root, string name) =>
            root.GetComponentsInChildren<Button>(true).First(b => b.name == name);

        [Test]
        public void RecommendButton_SpendsAllPoints_WithThePositionBuildAndHeight()
        {
            PlayerCreateScreen create = Open();
            create.PickPosition(Position.C);

            Find(create.Canvas, "Recommend").onClick.Invoke();

            RecommendedBuilds.Build build = RecommendedBuilds.For(Position.C);
            Assert.That(create.PointsLeft, Is.EqualTo(0));
            Assert.That(create.Points.ToArray(), Is.EqualTo(build.Points.ToArray()));
            Assert.That(create.HeightCm, Is.EqualTo(build.HeightCm));
            Assert.That(create.Position, Is.EqualTo(Position.C));
        }

        [Test]
        public void Preset_SavedThenLoaded_RestoresPositionHeightAndPoints_InANewScreen()
        {
            PlayerCreateScreen create = Open();
            create.PickPosition(Position.PF);
            create.SetHeight(204);
            create.SetPoints(RatingId.Three, 17);
            create.SetPoints(RatingId.Block, 9);
            create.SavePreset(2);
            int[] saved = create.Points.ToArray();
            Object.DestroyImmediate(create.Canvas.gameObject);

            PlayerCreateScreen next = Open();
            Assert.That(next.Position, Is.Not.EqualTo(Position.PF), "a new screen starts from the default");
            Find(next.Canvas, "Load").onClick.Invoke();   // 저장한 칸만 불러오기 버튼이 있다

            Assert.That(next.Position, Is.EqualTo(Position.PF));
            Assert.That(next.HeightCm, Is.EqualTo(204));
            Assert.That(next.Points.ToArray(), Is.EqualTo(saved));
            Assert.That(next.LoadPreset(0), Is.False, "an empty slot loads nothing");
        }

        [Test]
        public void Parse_RejectsBrokenOrOutOfRangeValues()
        {
            string ok = CreatePresets.Format(new CreatePresets.Preset(Position.SG, 195, new int[RatingIds.Count]));
            Assert.That(CreatePresets.Parse(ok), Is.Not.Null);
            Assert.That(CreatePresets.Parse("SG|195|1,2"), Is.Null, "wrong rating count");
            Assert.That(CreatePresets.Parse(ok.Replace("195", "250")), Is.Null, "height out of range");
            Assert.That(CreatePresets.Parse("XX|195|" + string.Join(",", new int[RatingIds.Count])), Is.Null);
            Assert.That(CreatePresets.Parse("SG|195|" + string.Join(",", Enumerable.Repeat(20, RatingIds.Count))), Is.Null, "more than the start points");
        }
    }
}
