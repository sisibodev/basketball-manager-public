using Basketball.Sim.Core;
using Xunit;

namespace Basketball.Sim.Tests.Core
{
    public class JosaTests
    {
        [Theory]
        [InlineData("보스턴", "보스턴이")]
        [InlineData("시카고", "시카고가")]
        [InlineData("Boston", "Boston가")]
        [InlineData("", "가")]
        [InlineData("<b>보스턴</b>", "<b>보스턴</b>이")]
        [InlineData("<b>시카고</b>", "<b>시카고</b>가")]
        public void Of_PicksByTheFinalConsonant(string word, string expected)
        {
            Assert.Equal(expected, Josa.Of(word, "이", "가"));
        }

        [Theory]
        [InlineData("컨퍼런스 준결승", "컨퍼런스 준결승이다")]
        [InlineData("파이널", "파이널이다")]
        [InlineData("1라운드", "1라운드다")]
        public void Of_MakesARoundNameIntoASentenceEnd(string word, string expected)
        {
            Assert.Equal(expected, Josa.Of(word, "이다", "다"));
        }

        [Theory]
        [InlineData("시카고", "시카고로")]
        [InlineData("서울", "서울로")]
        [InlineData("보스턴", "보스턴으로")]
        public void Ro_TreatsRieulLikeNoFinal(string word, string expected)
        {
            Assert.Equal(expected, Josa.Ro(word));
        }
    }
}
