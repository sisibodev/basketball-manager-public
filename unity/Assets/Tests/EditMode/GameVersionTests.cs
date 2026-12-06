using System;
using Basketball.Unity.Data;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // 게임 버전 메인.마이너.패치: 패치 = 최신 패치노트의 날짜 + 그날 횟수
    public sealed class GameVersionTests
    {
        [TestCase("2026-11-11", 202611111L)]
        [TestCase("2026-11-11-2", 202611112L)]
        [TestCase("2026-11-11-10", 2026111110L)]
        [TestCase("2026-12-01", 202612011L)]
        public void PatchNumber_IsDatePlusCountOfThatDay(string noteId, long expected)
        {
            Assert.That(GameVersion.TryPatchNumber(noteId, out long patch), Is.True);
            Assert.That(patch, Is.EqualTo(expected));
        }

        [Test]
        public void FromPatchNoteId_UsesMajorAndMinor()
        {
            Assert.That(GameVersion.FromPatchNoteId("2026-11-11-2"), Is.EqualTo($"{GameVersion.Major}.{GameVersion.Minor}.202611112"));
        }

        [TestCase("")]
        [TestCase("2026-13-01")]
        [TestCase("2026-11-11-1")]
        [TestCase("2026-11-11-x")]
        [TestCase("notes")]
        public void FromPatchNoteId_RejectsOtherNames(string noteId)
        {
            Assert.Throws<FormatException>(() => GameVersion.FromPatchNoteId(noteId));
        }

        [TestCase("1.1.202611112", "1.1.202611111")]
        [TestCase("1.1.2026111110", "1.1.202611119")]   // 같은 날 열 번째 > 아홉 번째
        [TestCase("1.1.202611121", "1.1.2026111110")]   // 다음 날 첫 배포 > 전날 열 번째
        [TestCase("1.2.202611111", "1.1.202611129")]    // 마이너가 먼저
        [TestCase("2.0.202601011", "1.9.202612319")]    // 메인이 먼저
        [TestCase("1.1.202611111", "2026-11-11-2")]     // 새 형식 > 예전 날짜 id
        [TestCase("2026-11-11", "2026-11-10-3")]        // 예전 날짜 id끼리는 날짜·번호 순
        [TestCase("1.1.202611111", "")]
        public void Compare_OrdersVersions(string newer, string older)
        {
            Assert.That(GameVersion.Compare(newer, older), Is.GreaterThan(0));
            Assert.That(GameVersion.Compare(older, newer), Is.LessThan(0));
        }

        [Test]
        public void Compare_SameVersionIsZero()
        {
            Assert.That(GameVersion.Compare("1.1.202611112", "1.1.202611112"), Is.EqualTo(0));
        }

        [Test]
        public void Label_ShowsNewVersionAsIsAndOldIdsWithCount()
        {
            Assert.That(GameVersion.Label("1.1.202611112"), Is.EqualTo("1.1.202611112"));
            Assert.That(GameVersion.Label("2026-11-09-2"), Is.EqualTo("2026-11-09 (2)"));
        }
    }
}
