using System.IO;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // 메시지팩 세이브 (2026-11-10): 저장은 .sav, 그 슬롯에 .sav가 없으면 옛 .json을 읽고 다음 저장부터 .sav로 바꾼다
    public sealed class SaveFormatTests
    {
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-save-format-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private static PlayerCareerSession CareerWithKeptGame()
        {
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20);
            Basketball.Sim.Game.GameResult last = null;
            for (int i = 0; i < 6; i++) last = p.PlayNextGame() ?? last;
            KeptGames.Keep(p, last);
            return p;
        }

        // 화면 쪽 기록은 JSON 규칙(UnitySaveFile.WriteJson)으로 글자로 바꿔 비교한다
        private static string AsJson(PlayerSaveData data)
        {
            string path = Path.Combine(Path.GetTempPath(), "bb-save-format-" + System.Guid.NewGuid().ToString("N") + ".json");
            UnitySaveFile.WriteJson(path, data);
            string text = File.ReadAllText(path);
            File.Delete(path);
            return text;
        }

        [Test]
        public void Packed_RoundTrip_GivesBackExactlyTheSameSave()
        {
            PlayerCareerSession p = CareerWithKeptGame();
            SaveGame save = p.ToSave();
            byte[] packed = MsgPackMapper.Pack(save);
            SaveGame back = MsgPackMapper.Unpack<SaveGame>(packed);
            Assert.That(UnitySaveFile.ToJson(back), Is.EqualTo(UnitySaveFile.ToJson(save)), "same content as the JSON save");

            Assert.That(p.Data.KeptGames.Count, Is.EqualTo(1));
            PlayerSaveData data = MsgPackMapper.Unpack<PlayerSaveData>(MsgPackMapper.Pack(p.Data));
            Assert.That(AsJson(data), Is.EqualTo(AsJson(p.Data)), "my player's record with the kept game");
            TestContext.WriteLine($"packed {packed.Length / 1024} KB vs JSON {UnitySaveFile.ToJson(save).Length / 1024} KB");
        }

        [Test]
        public void OldJsonSlot_Loads_ThenTheNextSaveIsPacked_AndTheJsonIsGone()
        {
            PlayerCareerSession p = CareerWithKeptGame();
            // 옛 세이브: slot1.json + slot1.player.json
            UnitySaveFile.WriteJson(SaveSlots.JsonSidecarOf(1), p.Data);
            UnitySaveFile.Write(SaveSlots.JsonPathOf(1), p.ToSave());
            Assert.That(SaveSlots.FileOf(1), Is.EqualTo(SaveSlots.JsonPathOf(1)));
            Assert.That(SaveSlots.IsPlayerSave(1), Is.True);
            Assert.That(SaveSlots.Peek(1).Day, Is.EqualTo(p.Season.Day));

            PlayerCareerSession loaded = SaveSlots.LoadPlayer(1);
            Assert.That(loaded.Season.Day, Is.EqualTo(p.Season.Day));
            Assert.That(loaded.Data.KeptGames.Count, Is.EqualTo(1), "the record beside the old save");

            SaveSlots.Save(1, loaded);
            Assert.That(File.Exists(SaveSlots.PathOf(1)), Is.True);
            Assert.That(File.Exists(SaveSlots.SidecarOf(1)), Is.True);
            Assert.That(File.Exists(SaveSlots.JsonPathOf(1)), Is.False, "the old JSON is replaced");
            Assert.That(File.Exists(SaveSlots.JsonSidecarOf(1)), Is.False);
            Assert.That(MsgPackMapper.HasMagic(File.ReadAllBytes(SaveSlots.PathOf(1))), Is.True);

            PlayerCareerSession again = SaveSlots.LoadPlayer(1);
            Assert.That(again.Season.Day, Is.EqualTo(p.Season.Day));
            Assert.That(again.Data.KeptGames.Count, Is.EqualTo(1));
            Assert.That(UnitySaveFile.ToJson(again.ToSave()), Is.EqualTo(UnitySaveFile.ToJson(p.ToSave())), "the same season after JSON → MessagePack");
        }

        [Test]
        public void BrokenPackedFile_IsReportedAsUnreadable()
        {
            Directory.CreateDirectory(_root);
            var bytes = new byte[40];
            System.Array.Copy(MsgPackMapper.Magic, bytes, MsgPackMapper.Magic.Length);
            bytes[MsgPackMapper.Magic.Length] = 0x8f;   // 맵 15칸이라고 해 놓고 끝난다
            File.WriteAllBytes(SaveSlots.PathOf(2), bytes);
            Assert.Throws<InvalidDataException>(() => UnitySaveFile.Read(SaveSlots.PathOf(2)));
            Assert.That(SaveSlots.Peek(2).IsReadable, Is.False);
        }
    }
}
