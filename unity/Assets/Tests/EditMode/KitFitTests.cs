using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 2026-11-15 플레이 테스트: 칸 제목 · 긴 이름이 두 줄로 넘어가 다른 글에 겹치던 문제 (순위 "우리 팀" 줄, 경기 MVP 이름, 시상식 상 이름)
    public sealed class KitFitTests
    {
        [TestCase("플레이인(10위)까지", "2경기")]
        [TestCase("직행(6위)까지", "4경기")]
        [TestCase("남은 경기", "66")]
        [TestCase("전적", "4승 12패")]
        public void TileWidth_FitsTheLabelAsTileDrawsIt(string label, string value)
        {
            const int valueSize = 28;
            const float pad = 14f * 2f;   // Kit.Tile 좌우 여백
            float w = Kit.TileWidth(label, value, valueSize);
            Assert.That(w - pad, Is.GreaterThanOrEqualTo(Kit.TextWidth(label, Kit.TileLabelSize)), "label stays on one line");
        }

        [Test]
        public void FitSize_ShrinksALongNameToOneLine_AndKeepsShortOnes()
        {
            const float w = 330f;
            int longSize = Kit.FitSize("샤루나스 마르치울리오니스", 36, 22, w);
            Assert.That(longSize, Is.LessThan(36));
            Assert.That(Kit.TextWidth("샤루나스 마르치울리오니스", longSize, FontStyle.Bold), Is.LessThanOrEqualTo(w));
            Assert.That(Kit.FitSize("레지 윌리엄스", 36, 22, w), Is.EqualTo(36));
            Assert.That(Kit.FitSize(new string('가', 60), 36, 22, w), Is.EqualTo(22), "never below the minimum");
        }
    }
}
