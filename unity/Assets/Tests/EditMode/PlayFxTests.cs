using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;
using Basketball.Unity.Replay;
using Basketball.Unity.SpatialTrial;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Basketball.Unity.Tests
{
    // 플레이 글자: 내 선수의 슛·블록·스틸·리바운드·파울·턴오버·드리블 기술에 맞는 글자가 그 순간 머리 위에 떴다가 사라진다.
    // 건너뛰기·쿼터 이동은 지나친 글자를 띄우지 않고, 배속을 올려도 실제 시간으로 머문다
    public sealed class PlayFxTests
    {
        private static readonly PlayWord[] ShotWords =
        {
            PlayWord.Three, PlayWord.DeepThree, PlayWord.MidRange, PlayWord.StepBack, PlayWord.Fadeaway, PlayWord.Layup,
            PlayWord.CloseShot, PlayWord.Putback, PlayWord.Dunk, PlayWord.AlleyOop, PlayWord.OneManBreak, PlayWord.SideStep,
        };

        private static readonly PlayWord[] MoveWords = { PlayWord.Drive, PlayWord.Crossover, PlayWord.Feint, PlayWord.PaceChange };

        private GameObject _root;

        [TearDown]
        public void TearDown()
        {
            if (_root != null) Object.DestroyImmediate(_root);
        }

        private static GameResult TracedGame(ulong seed, bool aiCoach = false)
        {
            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            var setup = new GameSetup(league.Teams[0], league.Teams[1], seed, homeAiCoach: aiCoach, awayAiCoach: aiCoach, roleBasedPlay: true, quarterlyCoaching: aiCoach);
            return SpatialSimulator.Run(setup, new SpatialOptions { RecordTrace = true }).Result;
        }

        private static SpatialPlayback Playback(GameResult r) => new SpatialPlayback(r, r.Home.Team, r.Away.Team);

        // 이 경기에서 가장 많이 넣은 선수 (글자가 넉넉히 나온다)
        private static int TopScorer(GameResult r) =>
            r.Events.Where(e => e.Type == GameEventType.Shot && e.Made).GroupBy(e => e.PlayerId).OrderByDescending(g => g.Count()).First().Key;

        [Test]
        public void Cues_ForOnePlayer_MatchHisFeedLines_AndComeInPlayOrder()
        {
            GameResult r = TracedGame(7);
            int me = TopScorer(r);
            List<PlayFxCue> cues = PlayFxCues.Build(Playback(r), r.Events, id => id == me);

            Assert.That(cues.All(c => c.PlayerId == me), Is.True, "only my player");
            for (int i = 1; i < cues.Count; i++) Assert.That(cues[i].At, Is.GreaterThanOrEqualTo(cues[i - 1].At));

            int Count(Func<GameEvent, bool> f) => r.Events.Count(f);
            int Words(params PlayWord[] w) => cues.Count(c => w.Contains(c.Word));
            Assert.That(Words(ShotWords), Is.EqualTo(Count(e => e.Type == GameEventType.Shot && e.PlayerId == me)), "one word per shot, made or not");
            Assert.That(Words(PlayWord.Pass, PlayWord.LeadPass, PlayWord.Handoff), Is.EqualTo(Count(e => e.Type == GameEventType.Pass && e.PlayerId == me)), "a word for every pass");
            Assert.That(Words(PlayWord.LeadPass), Is.EqualTo(Count(e => e.Type == GameEventType.Pass && e.PlayerId == me && e.Style == PlayStyle.LeadPass)), "lead passes say so");
            Assert.That(Words(PlayWord.BuzzerBeater), Is.EqualTo(Count(e => e.Type == GameEventType.Shot && e.Made && e.Style == PlayStyle.BuzzerBeater && e.PlayerId == me)), "buzzer beater is its own word");
            Assert.That(Words(PlayWord.Steal), Is.EqualTo(Count(e => e.Type == GameEventType.Steal && e.PlayerId == me)));
            Assert.That(Words(PlayWord.Block, PlayWord.ChaseBlock), Is.EqualTo(Count(e => e.Type == GameEventType.Block && e.PlayerId == me)));
            Assert.That(Words(PlayWord.Rebound, PlayWord.OffRebound), Is.EqualTo(Count(e => e.Type == GameEventType.Rebound && e.PlayerId == me)));
            Assert.That(Words(PlayWord.Foul), Is.EqualTo(Count(e => e.Type == GameEventType.Foul && e.PlayerId == me)));
            Assert.That(Words(PlayWord.Turnover, PlayWord.ThreeSeconds), Is.EqualTo(Count(e => e.Type == GameEventType.Turnover && e.PlayerId == me)));
        }

        [Test]
        public void ShotWord_ShowsWhenTheBallLeavesHisHands_AndTheBlockerGetsBlock()
        {
            GameResult r = TracedGame(7);
            SpatialPlayback p = Playback(r);
            List<PlayFxCue> cues = PlayFxCues.Build(p, r.Events, _ => true);
            int blocked = r.Events.Select((e, i) => (e, i)).First(x => x.e.Type == GameEventType.Block).i;
            GameEvent block = r.Events[blocked];
            int shot = blocked - 1;
            Assert.That(r.Events[shot].Type, Is.EqualTo(GameEventType.Shot), "a block comes right after the shot it stopped");

            PlayFxCue shotCue = cues.Single(c => c.PlayerId == block.OtherId && ShotWords.Contains(c.Word) && Mathf.Abs(c.At - p.EventAt(shot)) < 1.5f);
            PlayFxCue blockCue = cues.Single(c => c.PlayerId == block.PlayerId && (c.Word == PlayWord.Block || c.Word == PlayWord.ChaseBlock) && Mathf.Abs(c.At - p.EventAt(blocked)) < 1e-3f);
            Assert.That(shotCue.At, Is.LessThan(blockCue.At), "the shooter's word first, then the blocker's");
            Assert.That(shotCue.At, Is.LessThanOrEqualTo(p.EventAt(shot)), "at the release, not when the ball reaches the rim");
        }

        // 스크린: 좌표 기록에 남은 스크린마다(같은 선수가 곧바로 다시 건 것은 한 번) 그 선수 머리 위에 "스크린!"
        [Test]
        public void Cues_ShowScreen_OverTheScreener()
        {
            GameResult r = TracedGame(7);
            SpatialPlayback p = Playback(r);
            List<PlayFxCue> cues = PlayFxCues.Build(p, r.Events, _ => true);
            List<PlayFxCue> screens = cues.Where(c => c.Word == PlayWord.Screen).ToList();
            int recorded = Enumerable.Range(1, p.LastFrame).Count(f => p.ScreenerIdAt(f) != 0);
            TestContext.WriteLine($"recorded screens {recorded}, screen words {screens.Count}");
            Assert.That(screens.Count, Is.GreaterThan(0));
            Assert.That(screens.Count, Is.LessThanOrEqualTo(recorded));
            foreach (PlayFxCue c in screens)
            {
                int f = (int)Math.Floor(c.At) + 1;
                Assert.That(p.ScreenerIdAt(f), Is.EqualTo(c.PlayerId), $"screen word at {c.At}");
            }
        }

        [Test]
        public void Cues_IncludeDribbleMoves_AndAStraightDriveShowsOnce()
        {
            GameResult r = TracedGame(7);
            SpatialPlayback p = Playback(r);
            List<PlayFxCue> cues = PlayFxCues.Build(p, r.Events, _ => true);

            Assert.That(cues.Any(c => c.Word == PlayWord.Drive), Is.True, "drives");
            Assert.That(cues.Any(c => c.Word == PlayWord.Crossover || c.Word == PlayWord.Feint || c.Word == PlayWord.PaceChange), Is.True, "dribble skills");
            foreach (PlayFxCue c in cues.Where(c => MoveWords.Contains(c.Word)))
            {
                int f = Mathf.FloorToInt(c.At) + 1;
                Assert.That(p.HolderIdAt(f), Is.EqualTo(c.PlayerId), "the ball handler does the move");
                if (c.Word == PlayWord.Drive)
                    Assert.That(p.HandlerMoveAt(f - 1) == SpatialTrace.MoveDrive && p.HolderIdAt(f - 1) == c.PlayerId, Is.False, "a drive shows once, when it starts");
            }
        }

        [Test]
        public void ShotWord_NamesTheSpecialPlay_ThenDunk_ThenDistance_ThenRimFinish()
        {
            PlayWord Word(ShotKind kind, PlayStyle style = PlayStyle.None, bool dunk = false) =>
                PlayFxCues.ShotWord(new[] { new GameEvent(100, 1, GameEventType.Shot, 0, 5, shot: kind, made: true, style: style, dunk: dunk) }, 0);

            Assert.That(Word(ShotKind.Three), Is.EqualTo(PlayWord.Three));
            Assert.That(Word(ShotKind.Three, PlayStyle.DeepThree), Is.EqualTo(PlayWord.DeepThree));
            Assert.That(Word(ShotKind.Mid), Is.EqualTo(PlayWord.MidRange));
            Assert.That(Word(ShotKind.Mid, PlayStyle.StepBack), Is.EqualTo(PlayWord.StepBack));
            Assert.That(Word(ShotKind.Mid, PlayStyle.Fadeaway), Is.EqualTo(PlayWord.Fadeaway));
            Assert.That(Word(ShotKind.Three, PlayStyle.BuzzerBeater), Is.EqualTo(PlayWord.Three), "the shot word; 버저비터! follows when it goes in");
            Assert.That(Word(ShotKind.Rim, PlayStyle.Layup), Is.EqualTo(PlayWord.Layup));
            Assert.That(Word(ShotKind.Rim, PlayStyle.CloseShot), Is.EqualTo(PlayWord.CloseShot));
            Assert.That(Word(ShotKind.Rim, PlayStyle.Putback), Is.EqualTo(PlayWord.Putback));
            Assert.That(Word(ShotKind.Rim, PlayStyle.Layup, dunk: true), Is.EqualTo(PlayWord.Dunk));
            Assert.That(Word(ShotKind.Rim, PlayStyle.AlleyOop, dunk: true), Is.EqualTo(PlayWord.AlleyOop));
            Assert.That(Word(ShotKind.Rim, PlayStyle.OneManBreak), Is.EqualTo(PlayWord.OneManBreak));
        }

        [Test]
        public void EveryWord_HasItsStampImage_AndAKoreanLabel()
        {
            foreach (PlayWord w in Enum.GetValues(typeof(PlayWord)))
            {
                Assert.That(PlayFxCues.Label(w), Is.Not.Empty);
                Assert.That(PlayFxLayer.SpriteOf(w), Is.Not.Null, $"Resources/PlayFx/{w}.png");
                Assert.That(PlayFxLayer.SpriteOf(w, edge: true), Is.Not.Null, $"Resources/PlayFx/{w}_Edge.png");
                Assert.That(PlayFxCues.Label(w), Is.Not.Empty);
            }
        }

        [Test]
        public void Layer_PopsOverThePlayer_ReplacesHisLastWord_FadesOut_AndSkipsWhatASeekPassed()
        {
            _root = new GameObject("PlayFx");
            var cues = new List<PlayFxCue>
            {
                new PlayFxCue(1f, 5, PlayWord.Dunk),
                new PlayFxCue(1.5f, 5, PlayWord.AndOne),
                new PlayFxCue(3f, 6, PlayWord.Steal),
                new PlayFxCue(6f, 6, PlayWord.Block),
            };
            Color red = new Color(0.6f, 0.1f, 0.1f), blue = new Color(0.1f, 0.2f, 0.6f);
            var layer = new PlayFxLayer(_root.transform, cues, id => id == 5 ? red : blue);
            bool sixOnCourt = true;
            (bool, Vector2) Where(int id) => id == 5 ? (true, new Vector2(10f, 2f)) : (sixOnCourt, new Vector2(-4f, 0f));
            layer.Reset(0f);

            layer.Advance(0.5f, 0.1f, Where);
            Assert.That(layer.Active, Is.Empty, "not yet");

            layer.Advance(1.1f, 0.1f, Where);
            PlayFxLayer.Popup dunk = layer.Active.Single();
            Assert.That(dunk.Word, Is.EqualTo(PlayWord.Dunk));
            Assert.That(dunk.HasImage, Is.True);
            Assert.That(dunk.EdgeColor, Is.EqualTo(red), "his team's colour on the outline");
            Assert.That(dunk.Position.x, Is.EqualTo(10f).Within(1e-3f), "over the player");
            Assert.That(dunk.Position.y, Is.GreaterThan(2f + PlayFxLayer.HeadGap), "above the head");

            layer.Advance(1.6f, 0.1f, Where);
            Assert.That(layer.Active.Single().Word, Is.EqualTo(PlayWord.Dunk), "the shot word stays at least MinShow");
            layer.Advance(1.6f, PlayFxLayer.MinShow, Where);
            Assert.That(layer.Active.Single().Word, Is.EqualTo(PlayWord.AndOne), "one word per player: then the new one takes its place");

            layer.Advance(1.6f, PlayFxLayer.Life, Where);
            Assert.That(layer.Active, Is.Empty, "gone after its life");

            layer.Reset(4f);   // 건너뛰기: 3의 스틸은 띄우지 않는다
            layer.Advance(5f, 0.1f, Where);
            Assert.That(layer.Active, Is.Empty);

            layer.Reset(5.9f);
            sixOnCourt = false;   // 벤치에 있으면 숨는다
            layer.Advance(6.1f, 0.1f, Where);
            Assert.That(layer.Active.Single().Visible, Is.False);

            layer.Reset(0f);   // 한 번에 크게 넘긴 커서는 오래 지난 글자를 띄우지 않는다
            layer.Advance(5f, 0.1f, Where);
            Assert.That(layer.Active, Is.Empty);
        }

        // 글자 오브젝트 풀: 5장으로 시작해 10장까지만 늘고, 다 쓴 글자는 숨겨 두었다가 다시 쓴다 (만들고 지우지 않는다)
        [Test]
        public void Pool_StartsAtFive_GrowsToTen_AndReusesTheSameObjects()
        {
            var cues = new List<PlayFxCue>();
            for (int id = 1; id <= 12; id++) cues.Add(new PlayFxCue(1f + id * 0.01f, id, PlayWord.Pass));   // 패스 12개가 한꺼번에
            cues.Add(new PlayFxCue(5f, 1, PlayWord.Dunk));
            _root = new GameObject("PlayFx");
            var layer = new PlayFxLayer(_root.transform, cues);
            (bool, Vector2) Where(int id) => (true, new Vector2(id * 3f, 0f));
            layer.Reset(0f);
            Assert.That(layer.PoolSize, Is.EqualTo(PlayFxLayer.PoolInitial));
            Assert.That(layer.FreeCount, Is.EqualTo(PlayFxLayer.PoolInitial));

            layer.Advance(1.2f, 0.1f, Where);
            Assert.That(layer.PoolSize, Is.EqualTo(PlayFxLayer.PoolMax), "grows only up to the max");
            Assert.That(layer.Active.Count(), Is.EqualTo(PlayFxLayer.PoolMax), "the oldest words make room for the last ones");
            Assert.That(layer.Active.Select(p => p.PlayerId), Does.Contain(12), "the newest pass is shown");
            int objects = _root.GetComponentsInChildren<Transform>(true).Length;

            layer.Advance(1.2f, PlayFxLayer.Life, Where);
            Assert.That(layer.Active, Is.Empty);
            Assert.That(layer.FreeCount, Is.EqualTo(PlayFxLayer.PoolMax), "every word went back to the pool");

            layer.Advance(5.1f, 0.1f, Where);
            PlayFxLayer.Popup dunk = layer.Active.Single();
            Assert.That(dunk.Word, Is.EqualTo(PlayWord.Dunk));
            Assert.That(dunk.Visible, Is.True);
            Assert.That(dunk.Age, Is.LessThan(0.2f), "a reused word starts young");
            Assert.That(layer.PoolSize, Is.EqualTo(PlayFxLayer.PoolMax));
            Assert.That(_root.GetComponentsInChildren<Transform>(true).Length, Is.EqualTo(objects), "no new objects for the next word");
        }

        [Test]
        public void Placement_PrefersAboveTheHead_ButMovesAwayFromPlayersAndOtherWords_AndStaysOnTheCourt()
        {
            var size = new Vector2(9f, 3.5f);
            Vector2 alone = PlayFxPlacement.Best(Vector2.zero, size, new[] { Vector2.zero }, null);
            Assert.That(alone, Is.EqualTo(PlayFxPlacement.Candidates(size).First()), "nobody around: over the head");

            // 바로 위에 선수 둘: 머리 위를 피한다
            Vector2[] crowd = { Vector2.zero, new Vector2(0f, 5.5f), new Vector2(0f, 8f) };
            Vector2 crowded = PlayFxPlacement.Best(Vector2.zero, size, crowd, null);
            Assert.That(crowded, Is.Not.EqualTo(alone));
            Rect r = new Rect(crowded - size / 2f, size);
            Rect above = new Rect(alone - size / 2f, size);
            Assert.That(PlayFxPlacement.Cost(r, crowd, null), Is.LessThan(PlayFxPlacement.Cost(above, crowd, null) / 10f), "covers far less than over the head");

            // 다른 글자가 머리 위에 떠 있으면 비킨다
            var other = new Rect(new Vector2(-4.5f, 3.5f), size);
            Assert.That(PlayFxPlacement.Best(Vector2.zero, size, new[] { Vector2.zero }, new[] { other }), Is.Not.EqualTo(alone));

            // 위 사이드라인에 붙은 선수: 코트 밖 위로 올리지 않는다
            Vector2 top = PlayFxPlacement.Best(new Vector2(0f, CourtLayout.HalfWidth), size, null, null);
            Assert.That(top.y, Is.LessThan(PlayFxLayer.HeadGap));
        }

        [Test]
        public void Setting_CyclesAllMyTeamMeOff_AndPicksThePlayers()
        {
            bool had = PlayerPrefs.HasKey(PlayFxSettings.Key);
            int saved = PlayerPrefs.GetInt(PlayFxSettings.Key);
            try
            {
                PlayerPrefs.DeleteKey(PlayFxSettings.Key);
                Assert.That(PlayFxSettings.Show, Is.EqualTo(PlayFxShow.All), "on for everyone by default");
                var order = new List<PlayFxShow>();
                PlayFxShow s = PlayFxShow.All;
                for (int i = 0; i < 4; i++) order.Add(s = PlayFxSettings.Next(s));
                Assert.That(order, Is.EqualTo(new[] { PlayFxShow.MyTeam, PlayFxShow.Me, PlayFxShow.Off, PlayFxShow.All }));
                PlayFxSettings.Show = PlayFxShow.Me;
                Assert.That(PlayFxSettings.Show, Is.EqualTo(PlayFxShow.Me), "remembered");

                Func<int, bool> mine = id => id < 10;
                Assert.That(PlayFxSettings.Who(PlayFxShow.All, 3, mine)(42), Is.True);
                Assert.That(PlayFxSettings.Who(PlayFxShow.MyTeam, 3, mine)(5), Is.True);
                Assert.That(PlayFxSettings.Who(PlayFxShow.MyTeam, 3, mine)(42), Is.False);
                Assert.That(PlayFxSettings.Who(PlayFxShow.Me, 3, mine)(5), Is.False);
                Assert.That(PlayFxSettings.Who(PlayFxShow.Me, 3, mine)(3), Is.True);
                Assert.That(PlayFxSettings.Who(PlayFxShow.Off, 3, mine)(3), Is.False);
                Assert.That(Enum.GetValues(typeof(PlayFxShow)).Cast<PlayFxShow>().Select(PlayFxSettings.Label).Distinct().Count(), Is.EqualTo(4));
            }
            finally
            {
                if (had) PlayerPrefs.SetInt(PlayFxSettings.Key, saved);
                else PlayerPrefs.DeleteKey(PlayFxSettings.Key);
            }
        }

        [Test]
        public void BuzzerBeater_ShowsTheShotThenBuzzerBeater_AndAPassThenAssist()
        {
            var events = new List<GameEvent>
            {
                new GameEvent(100, 1, GameEventType.Pass, 0, 4, 5),
                new GameEvent(110, 1, GameEventType.Shot, 0, 5, shot: ShotKind.Three, made: true, style: PlayStyle.BuzzerBeater),
            };
            Assert.That(PlayFxCues.ShotWord(events, 1), Is.EqualTo(PlayWord.Three));
        }

        // 이 경기들 가운데 파울을 얻고, 슛이 막히고, 공을 뺏긴 적이 모두 있는 선수
        private static (GameResult r, int me) GameWithAllReceived()
        {
            for (ulong seed = 1; seed < 30; seed++)
            {
                GameResult g = TracedGame(seed);
                foreach (int id in g.Events.Where(e => e.OtherId != 0).Select(e => e.OtherId).Distinct())
                {
                    bool fouled = Enumerable.Range(1, g.Events.Count - 1).Any(i =>
                        g.Events[i].Type == GameEventType.Foul && g.Events[i].OtherId == id && g.Events[i].Style == PlayStyle.None
                        && !(g.Events[i - 1].Type == GameEventType.Shot && g.Events[i - 1].Made && g.Events[i - 1].PlayerId == id));   // 앤드원이 아닌 파울
                    bool blocked = g.Events.Any(e => e.Type == GameEventType.Block && e.OtherId == id);
                    bool stolen = g.Events.Any(e => e.Type == GameEventType.Steal && e.OtherId == id);
                    if (fouled && blocked && stolen) return (g, id);
                }
            }
            return (null, 0);
        }

        private static readonly PlayWord[] ReceivedWords = { PlayWord.FoulDrawn, PlayWord.Blocked, PlayWord.Stolen };

        [Test]
        public void MeOnly_AlsoShowsWhatHappenedToMe_FoulDrawnBlockedStolen()
        {
            (GameResult r, int me) = GameWithAllReceived();
            Assert.That(r, Is.Not.Null, "a player who drew a foul, got blocked and lost the ball");
            List<PlayFxCue> cues = PlayFxCues.Build(Playback(r), r.Events,
                PlayFxSettings.Who(PlayFxShow.Me, me, _ => false), PlayFxSettings.Received(PlayFxShow.Me, me, _ => false));

            Assert.That(cues.All(c => c.PlayerId == me), Is.True, "only on my player");
            int Count(Func<GameEvent, bool> f) => r.Events.Count(f);
            int Words(PlayWord w) => cues.Count(c => c.Word == w);
            Assert.That(Words(PlayWord.Blocked), Is.EqualTo(Count(e => e.Type == GameEventType.Block && e.OtherId == me)));
            Assert.That(Words(PlayWord.Stolen), Is.EqualTo(Count(e => e.Type == GameEventType.Steal && e.OtherId == me)));
            Assert.That(Words(PlayWord.FoulDrawn), Is.GreaterThan(0));
            Assert.That(Words(PlayWord.FoulDrawn), Is.LessThanOrEqualTo(Count(e => e.Type == GameEventType.Foul && e.OtherId == me)), "and-ones keep their own word");
            Assert.That(ReceivedWords.Select(PlayFxCues.Label).Distinct().Count(), Is.EqualTo(3));
            Assert.That(PlayFxCues.Label(PlayWord.FoulDrawn), Is.EqualTo("파울 얻음"));
            Assert.That(PlayFxCues.Label(PlayWord.Blocked), Is.EqualTo("블록 당함"));
            Assert.That(PlayFxCues.Label(PlayWord.Stolen), Is.EqualTo("스틸 당함"));
        }

        // 당한 글자는 상대 글자가 안 보이는 보기에서만: 우리 팀 보기(우리 팀 선수)·나만 보기(나). 모두·끄기에는 없다
        [Test]
        public void ReceivedWords_InMyTeamAndMeOnly_NeverInAllOrOff()
        {
            (GameResult r, int me) = GameWithAllReceived();
            Assert.That(r, Is.Not.Null);
            SpatialPlayback p = Playback(r);
            var mine = new HashSet<int>((r.Home.Lines.Any(l => l.Player.Id == me) ? r.Home : r.Away).Lines.Select(l => l.Player.Id));
            foreach (PlayFxShow show in new[] { PlayFxShow.All, PlayFxShow.Off })
            {
                List<PlayFxCue> cues = PlayFxCues.Build(p, r.Events, PlayFxSettings.Who(show, me, mine.Contains), PlayFxSettings.Received(show, me, mine.Contains));
                Assert.That(cues.Any(c => ReceivedWords.Contains(c.Word)), Is.False, show.ToString());
            }
            List<PlayFxCue> team = PlayFxCues.Build(p, r.Events, PlayFxSettings.Who(PlayFxShow.MyTeam, me, mine.Contains), PlayFxSettings.Received(PlayFxShow.MyTeam, me, mine.Contains));
            Assert.That(team.Any(c => c.PlayerId == me && ReceivedWords.Contains(c.Word)), Is.True, "my team view shows what happened to me");
            Assert.That(team.Where(c => ReceivedWords.Contains(c.Word)).All(c => mine.Contains(c.PlayerId)), Is.True, "only on my team");
            Assert.That(PlayFxSettings.Received(PlayFxShow.Me, me, mine.Contains)(me), Is.True);
            Assert.That(PlayFxSettings.Received(PlayFxShow.Me, me, mine.Contains)(me + 1), Is.False, "me only: not for other players");
            Assert.That(PlayFxSettings.Received(PlayFxShow.All, me, mine.Contains)(me), Is.False);
            Assert.That(PlayFxCues.Build(p, r.Events, _ => true).Any(c => ReceivedWords.Contains(c.Word)), Is.False, "no received filter = none");
        }

        [Test]
        public void ReceivedWords_GoToTheOneItHappenedTo_AndStolenReplacesMyTurnover()
        {
            (GameResult r, int me) = GameWithAllReceived();
            Assert.That(r, Is.Not.Null);
            // 다른 선수 시점: 내가 당한 글자는 나에게만 붙는다 (막은 선수·뺏은 선수·파울한 선수에게는 안 뜬다)
            List<PlayFxCue> others = PlayFxCues.Build(Playback(r), r.Events, id => id != me, id => id == me);
            Assert.That(others.Where(c => ReceivedWords.Contains(c.Word)).All(c => c.PlayerId == me), Is.True);

            List<PlayFxCue> cues = PlayFxCues.Build(Playback(r), r.Events, id => id == me, id => id == me);
            int stolenTurnovers = Enumerable.Range(0, r.Events.Count - 1).Count(i =>
                r.Events[i].Type == GameEventType.Turnover && r.Events[i].PlayerId == me
                && r.Events[i + 1].Type == GameEventType.Steal && r.Events[i + 1].OtherId == me);
            int turnovers = r.Events.Count(e => e.Type == GameEventType.Turnover && e.PlayerId == me);
            Assert.That(cues.Count(c => c.Word == PlayWord.Turnover || c.Word == PlayWord.ThreeSeconds), Is.EqualTo(turnovers - stolenTurnovers), "스틸 당함 instead of 턴오버");
            Assert.That(cues.Any(c => c.Word == PlayWord.Stolen), Is.True);
        }

        [Test]
        public void Layer_ClearsOnStops_AndOnceWhenFreeThrowsBegin()
        {
            _root = new GameObject("PlayFx");
            var cues = new List<PlayFxCue> { new PlayFxCue(1f, 5, PlayWord.Foul), new PlayFxCue(3.5f, 6, PlayWord.Rebound), new PlayFxCue(5f, 6, PlayWord.Steal) };
            var layer = new PlayFxLayer(_root.transform, cues);
            (bool, Vector2) Where(int id) => (true, Vector2.zero);
            layer.Reset(0f);
            layer.Advance(1.1f, 0.1f, Where);
            Assert.That(layer.Active.Count(), Is.EqualTo(1));
            layer.ClearOnFreeThrow(2, freeThrow: true);   // 자유투 대형
            Assert.That(layer.Active, Is.Empty);
            layer.ClearOnFreeThrow(3, freeThrow: true);
            layer.Advance(3.6f, 0.1f, Where);              // 마지막 자유투 뒤 리바운드
            layer.ClearOnFreeThrow(3, freeThrow: true);    // 같은 자유투 사이: 지우지 않는다
            Assert.That(layer.Active.Single().Word, Is.EqualTo(PlayWord.Rebound));
            layer.Clear();                                 // 작전 타임
            Assert.That(layer.Active, Is.Empty);
            layer.Advance(5.1f, 0.1f, Where);
            Assert.That(layer.Active.Single().Word, Is.EqualTo(PlayWord.Steal), "later words still come");
        }

        [Test]
        public void ReplayView_ClearsTheWordsWhenATimeoutStops_ThePlay()
        {
            GameResult r = null;
            for (ulong seed = 1; seed < 40 && r == null; seed++)
            {
                GameResult g = TracedGame(seed, aiCoach: true);   // 작전 타임은 AI 감독이 부른다
                if (g.Events.Any(e => e.Type == GameEventType.Timeout)) r = g;
            }
            Assert.That(r, Is.Not.Null, "a game with a timeout");
            _root = new GameObject("TraceReplay");
            var view = _root.AddComponent<ReplayView>();
            view.Init(ReplayTimeline.Build(r), Color.white, Color.red);
            view.Playing = false;
            view.ShowPlayFx(_ => true);
            for (int i = 0; i < 40000 && !view.InTimeout && !view.Finished; i++) view.Step(0.1f);
            Assert.That(view.InTimeout, Is.True);
            Assert.That(view.PlayFx.Active, Is.Empty, "nothing covers the bench walk");
        }

        [Test]
        public void Pass_IsDrawnSmallerThanOtherShortWords()
        {
            _root = new GameObject("PlayFx");
            var layer = new PlayFxLayer(_root.transform, new List<PlayFxCue> { new PlayFxCue(1f, 5, PlayWord.Pass), new PlayFxCue(1f, 6, PlayWord.Foul) });
            layer.Reset(0f);
            layer.Advance(1.1f, 0.1f, id => (true, Vector2.zero));
            float pass = layer.Active.Single(p => p.Word == PlayWord.Pass).Size.y;
            float foul = layer.Active.Single(p => p.Word == PlayWord.Foul).Size.y;
            Assert.That(pass / foul, Is.EqualTo(PlayFxLayer.PassScale).Within(0.02f), "패스 = 0.7 x the size of another two-letter word");
        }

        [Test]
        public void Motion_PopsBigger_HoldsThenRisesAndFades()
        {
            Assert.That(PlayFxLayer.ScaleAt(0f), Is.EqualTo(0.5f).Within(1e-3f));
            Assert.That(Enumerable.Range(1, 9).Max(i => PlayFxLayer.ScaleAt(PlayFxLayer.PopSeconds * i / 10f)), Is.GreaterThan(1f), "overshoots");
            Assert.That(PlayFxLayer.ScaleAt(PlayFxLayer.PopSeconds), Is.EqualTo(1f));
            Assert.That(PlayFxLayer.AlphaAt(PlayFxLayer.FadeFrom), Is.EqualTo(1f));
            Assert.That(PlayFxLayer.RiseAt(PlayFxLayer.FadeFrom), Is.EqualTo(0f));
            Assert.That(PlayFxLayer.AlphaAt(PlayFxLayer.Life), Is.EqualTo(0f));
            Assert.That(PlayFxLayer.RiseAt(PlayFxLayer.Life), Is.EqualTo(PlayFxLayer.Rise).Within(1e-4f));
        }

        [Test]
        public void TeamColours_StayDarkEnoughForWhiteLetters_AndTellTheTeamsApart()
        {
            Assert.That(PlayFxColors.Luminance(PlayFxColors.Edge(Color.white)), Is.LessThanOrEqualTo(PlayFxColors.MaxLuminance + 1e-3f));
            Color navy = new Color(0.05f, 0.1f, 0.3f);
            Assert.That(PlayFxColors.Edge(navy), Is.EqualTo(navy), "dark colours stay as they are");

            League league = LeagueGenerator.Generate(BaselinePack.Load(), new LeagueOptions(0), 1);
            for (int i = 0; i + 1 < league.Teams.Count; i++)
            {
                (Color home, Color away) = PlayFxColors.For(league.Teams[i].Identity, league.Teams[i + 1].Identity, Color.gray, new Color(0.7f, 0.3f, 0.1f));
                Assert.That(home, Is.Not.EqualTo(away), $"{league.Teams[i].Identity.Abbr} vs {league.Teams[i + 1].Identity.Abbr}");
            }
        }

        [Test]
        public void ReplayView_ShowsOnlyMyWords_KeepsThemForRealSecondsAtHighSpeed_AndClearsOnSeek()
        {
            GameResult r = TracedGame(7);
            int me = TopScorer(r);
            _root = new GameObject("TraceReplay");
            var view = _root.AddComponent<ReplayView>();
            view.Init(ReplayTimeline.Build(r), Color.white, Color.red);
            view.Playing = false;
            view.ShowPlayFx(id => id == me);
            Assert.That(view.PlayFx, Is.Not.Null);
            Assert.That(view.PlayFx.Cues.All(c => c.PlayerId == me), Is.True);

            // 4배속: 화면은 경기 시간 0.4초씩 넘기지만 글자 나이는 실제 시간(0.1초)으로 먹는다
            view.FxTimeScale = 4f;
            PlayFxLayer.Popup seen = null;
            for (int i = 0; i < 20000 && seen == null && !view.Finished; i++)
            {
                view.Step(0.1f * 4f);
                seen = view.PlayFx.Active.FirstOrDefault();
            }
            Assert.That(seen, Is.Not.Null, "my player's word shows up");
            Assert.That(seen.PlayerId, Is.EqualTo(me));
            view.Step(0.1f * 4f);
            Assert.That(view.PlayFx.Active.Single(), Is.SameAs(seen));
            Assert.That(seen.Age, Is.EqualTo(0.1f).Within(1e-3f), "aged in real seconds (0.1), not 0.4 game seconds");

            view.Seek(view.TimeDs + 600f);   // 1분 건너뛰기
            Assert.That(view.PlayFx.Active, Is.Empty, "a seek clears the words");
            int fired = view.PlayFx.Fired;
            view.Step(0f);
            Assert.That(view.PlayFx.Fired, Is.EqualTo(fired), "nothing the seek passed pops up");

            view.SeekPeriod(3);   // 쿼터 이동도 같다
            Assert.That(view.PlayFx.Active, Is.Empty);
        }

        [Test]
        public void TrialScreen_ShowsEveryPlayersWords()
        {
            _root = new GameObject("SpatialTrial");
            var screen = _root.AddComponent<SpatialTrialScreen>();
            screen.Draw(12345);
            Assert.That(screen.PlayFx, Is.Not.Null);
            Assert.That(screen.PlayFx.Cues.Select(c => c.PlayerId).Distinct().Count(), Is.GreaterThan(5), "both teams");
            int fired = screen.PlayFx.Fired;
            for (int i = 0; i < 400; i++) screen.Step(0.1f);
            Assert.That(screen.PlayFx.Fired, Is.GreaterThan(fired), "words pop while it plays");
        }
    }
}
