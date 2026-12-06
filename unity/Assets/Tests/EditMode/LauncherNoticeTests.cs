using System.IO;
using Basketball.Unity.Data;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // 15런처가 남긴 새 버전 알림 읽기: Games\basketball\update-available.json (게임 폴더 한 단계 위)
    public sealed class LauncherNoticeTests
    {
        private string _root;
        private string _game;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-launcher-" + System.Guid.NewGuid().ToString("N"));
            _game = Path.Combine(_root, "2026-11-09-2");
            Directory.CreateDirectory(_game);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private void Notice(string json) => File.WriteAllText(Path.Combine(_root, LauncherNotice.NoticeFile), json);

        [Test]
        public void NewerVersion_IsShown()
        {
            Notice("{\"version\":\"2026-11-09-10\",\"name\":\"농구 선수 매니저\"}");

            Assert.That(LauncherNotice.Read(_game, "2026-11-09-2"), Is.EqualTo("2026-11-09-10"));
        }

        [Test]
        public void NewVersionFormat_IsComparedWithOldAndNewBuilds()
        {
            Notice("{\"version\":\"1.1.202611121\"}");
            Assert.That(LauncherNotice.Read(_game, "2026-11-11-2"), Is.EqualTo("1.1.202611121"), "old date-id build sees the first new-format version");
            Assert.That(LauncherNotice.Read(_game, "1.1.202611112"), Is.EqualTo("1.1.202611121"));
            Assert.That(LauncherNotice.Read(_game, "1.1.202611121"), Is.Null);
            Assert.That(LauncherNotice.Read(_game, "1.2.202611111"), Is.Null, "minor goes first");
        }

        [Test]
        public void SameOrOlderVersion_IsNotShown()
        {
            Notice("{\"version\":\"2026-11-09-2\"}");
            Assert.That(LauncherNotice.Read(_game, "2026-11-09-2"), Is.Null);

            Notice("{\"version\":\"2026-11-09\"}");
            Assert.That(LauncherNotice.Read(_game, "2026-11-09-2"), Is.Null);
        }

        [Test]
        public void MissingOrBrokenFile_IsNotShown()
        {
            Assert.That(LauncherNotice.Read(_game, "2026-11-09-2"), Is.Null, "no launcher (zip install)");

            Notice("not json");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            Assert.That(LauncherNotice.Read(_game, "2026-11-09-2"), Is.Null);
        }

        [Test]
        public void VersionFile_RoundTrips()
        {
            string path = Path.Combine(_root, LauncherNotice.VersionFile);
            File.WriteAllText(path, LauncherNotice.VersionJsonText("2026-11-09-2"));

            Assert.That(LauncherNotice.ReadVersion(path), Is.EqualTo("2026-11-09-2"));
            Assert.That(LauncherNotice.ReadVersion(Path.Combine(_root, "none.json")), Is.EqualTo(""));
        }
    }
}
