using System.IO;
using System.Linq;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // TestCareers가 기대는 복사: 복사본은 원본과 같은 상태에서 출발해, 같은 조작을 하면 끝까지 같은 결과를 내고, 원본과 아무것도 나눠 쓰지 않는다
    public sealed class TestDeepCloneTests
    {
        [TearDown]
        public void TearDown() => JerseyNumbers.ClearPins();

        private static string Snapshot(PlayerCareerSession p)
        {
            string path = Path.Combine(Path.GetTempPath(), "bb-clone-" + System.Guid.NewGuid().ToString("N") + ".json");
            try
            {
                UnitySaveFile.WriteJson(path, p.Data);
                return UnitySaveFile.ToJson(p.ToSave()) + "\n" + File.ReadAllText(path);
            }
            finally
            {
                if (File.Exists(path)) File.Delete(path);
            }
        }

        // 시즌을 끝까지, 마무리, 다음 시즌 두 경기
        private static string Advance(PlayerCareerSession p)
        {
            while (!p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.PlayNextGame();
            }
            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            Assume.That(p.FinishSeason(), Is.False, "a 19-year-old does not retire");
            string last = "";
            for (int i = 0; i < 2; i++)
            {
                var r = p.PlayNextGame();
                if (r != null) last += string.Join(",", r.Home.Lines.Concat(r.Away.Lines).Select(l => $"{l.Player.Id}:{l.Points}"));
            }
            return last;
        }

        [Test]
        public void Clone_StartsTheSame_PlaysTheSame_AndSharesNothing()
        {
            PlayerCareerSession p = TestCareers.New("fictional", 2, 8);
            for (int i = 0; i < 3; i++)
            {
                p.SimulateDay();
                p.PlayNextGame();
            }
            PlayerCareerSession c = TestDeepClone.Of(p);
            string start = Snapshot(p);
            Assert.That(Snapshot(c), Is.EqualTo(start));

            string cGames = Advance(c);
            Assert.That(Snapshot(p), Is.EqualTo(start), "playing the copy leaves the original as it was");
            string pGames = Advance(p);
            Assert.That(cGames, Is.EqualTo(pGames));
            Assert.That(Snapshot(c), Is.EqualTo(Snapshot(p)));
        }
    }
}
