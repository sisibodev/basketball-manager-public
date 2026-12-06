using System.Linq;
using Basketball.Sim.Game;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;

namespace Basketball.Unity.Tests
{
    // 작업 90: 명경기 보관함은 좌표 기록도 남겨 경기 화면과 같은 좌표 재생으로 다시 본다. 기록이 없는 옛 보관 경기는 이벤트 재생 그대로
    public sealed partial class PlayerModeTests
    {
        [Test]
        public void KeepingAGame_StoresItsTrace()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();
            Assert.That(r.Trace, Is.Not.Null, "my team's games record positions");

            KeptGames.Keep(p, r);

            KeptGame g = p.Data.KeptGames.Single();
            Assert.That(KeptGames.HasTrace(g), Is.True);
            GameResult back = KeptGames.Open(g);
            Assert.That(back.Hash, Is.EqualTo(r.Hash));
            Assert.That(back.Trace.FrameCount, Is.EqualTo(r.Trace.FrameCount));
        }

        [Test]
        public void KeptGame_WithTrace_OpensTheSamePlaybackAsTheLiveGame()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();
            KeptGames.Keep(p, r);
            Shell shell = Build(p);
            shell.Navigate(Page.ReplayBox);

            MyGameScreen screen = shell.PlayerRewatch(KeptGames.Open(p.Data.KeptGames[0]), Page.ReplayBox);

            Assert.That(screen.View.TraceMode, Is.True, "position playback, like the live game screen");
            screen.SkipToEnd();
            Assert.That(shell.Current, Is.EqualTo(Page.ReplayBox));
        }

        [Test]
        public void OldKeptGame_WithoutTrace_StillOpensEventOnly()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();
            KeptGames.Keep(p, r);
            p.Data.KeptGames[0].Game.Trace = "";   // 이 기능 전에 보관한 경기
            Shell shell = Build(p);
            shell.Navigate(Page.ReplayBox);

            MyGameScreen screen = shell.PlayerRewatch(KeptGames.Open(p.Data.KeptGames[0]), Page.ReplayBox);

            Assert.That(screen.View.TraceMode, Is.False, "event playback as before");
            screen.SkipToEnd();
            Assert.That(shell.Current, Is.EqualTo(Page.ReplayBox));
        }

        [Test]
        public void KeepingAnOlderGame_WhoseTraceWasDropped_KeepsItEventOnly()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();

            KeptGames.Keep(p, r.WithoutTrace());

            KeptGame g = p.Data.KeptGames.Single();
            Assert.That(KeptGames.HasTrace(g), Is.False);
            Assert.That(KeptGames.Open(g).Trace, Is.Null);
            Assert.That(KeptGames.Open(g).Hash, Is.EqualTo(r.Hash));
        }

        [Test]
        public void KeptTrace_SurvivesTheSave_AndOldSavesReadWithoutIt()
        {
            (PlayerCareerSession p, GameResult r) = CareerWhereIPlay();
            KeptGames.Keep(p, r);
            int without = MsgPackMapper.Pack(new PlayerSaveData { KeptGames = { Copy(p.Data.KeptGames[0], "") } }).Length;
            int with = MsgPackMapper.Pack(new PlayerSaveData { KeptGames = { p.Data.KeptGames[0] } }).Length;
            TestContext.WriteLine($"one kept game in the save: {without / 1024} KB event-only, {with / 1024} KB with its trace (+{(with - without) / 1024} KB)");
            var five = new PlayerSaveData();
            var fiveOld = new PlayerSaveData();
            for (int i = 0; i < KeptGames.Max; i++)
            {
                five.KeptGames.Add(p.Data.KeptGames[0]);
                fiveOld.KeptGames.Add(Copy(p.Data.KeptGames[0], ""));
            }
            int full = MsgPackMapper.Pack(five).Length, fullOld = MsgPackMapper.Pack(fiveOld).Length;
            TestContext.WriteLine($"five kept games: {fullOld / 1024} KB event-only, {full / 1024} KB with traces (+{(full - fullOld) / 1024} KB)");

            PlayerSaveData back = MsgPackMapper.Unpack<PlayerSaveData>(MsgPackMapper.Pack(p.Data));
            KeptGame g = back.KeptGames.Single();
            Assert.That(g.Game.Trace, Is.EqualTo(p.Data.KeptGames[0].Game.Trace));
            Assert.That(KeptGames.Open(g).Trace.FrameCount, Is.EqualTo(r.Trace.FrameCount));

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kept_trace_" + System.Guid.NewGuid().ToString("N") + ".json");
            UnitySaveFile.WriteJson(path, p.Data);
            string json = System.IO.File.ReadAllText(path);
            Assert.That(json, Does.Contain("\"trace\":\""), "JSON saves name it in camelCase");
            System.IO.File.WriteAllText(path, System.Text.RegularExpressions.Regex.Replace(json, ",\\s*\"trace\"\\s*:\\s*\"[^\"]*\"", ""));   // 이 칸이 없던 옛 세이브
            PlayerSaveData old = UnitySaveFile.ReadJson<PlayerSaveData>(path);
            System.IO.File.Delete(path);
            Assert.That(old.KeptGames.Single().Game.Trace, Is.EqualTo(""));
            Assert.That(KeptGames.Open(old.KeptGames.Single()).Trace, Is.Null);
            Assert.That(KeptGames.Open(old.KeptGames.Single()).Hash, Is.EqualTo(r.Hash));
        }

        private static KeptGame Copy(KeptGame g, string trace) => new KeptGame
        {
            Id = g.Id, When = g.When, Stage = g.Stage, Match = g.Match, Score = g.Score, Won = g.Won, Line = g.Line, Tag = g.Tag,
            Game = new ArchivedGame { Seed = g.Game.Seed, Periods = g.Game.Periods, Home = g.Game.Home, Away = g.Game.Away, Events = g.Game.Events, Injuries = g.Game.Injuries, Trace = trace },
        };
    }
}
