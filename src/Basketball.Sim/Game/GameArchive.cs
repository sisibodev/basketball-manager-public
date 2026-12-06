using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Game
{
    // 다시 볼 경기 한 판. 시드로 다시 시뮬하지 않고 기록 자체를 남긴다 (나중에 시뮬이 바뀌어도 그 경기 그대로 재생된다)
    public sealed class ArchivedGame
    {
        public ulong Seed { get; set; }
        public int Periods { get; set; }
        public ArchivedSide Home { get; set; } = new ArchivedSide();
        public ArchivedSide Away { get; set; } = new ArchivedSide();
        public int[] Events { get; set; } = Array.Empty<int>();     // 이벤트 하나에 EventStride칸
        public int[] Injuries { get; set; } = Array.Empty<int>();   // 부상 하나에 InjuryStride칸

        // 좌표 기록 (TraceCodec 글자, 명경기 보관함만 남긴다). 비어 있으면 이벤트로만 다시 본다 (이 칸이 생기기 전에 보관한 경기도 빈 글자)
        public string Trace { get; set; } = "";
    }

    public sealed class ArchivedSide
    {
        public TeamSave Team { get; set; } = new TeamSave();        // Roster는 이 경기 명단 순서
        public int[] Lines { get; set; } = Array.Empty<int>();      // 선수 하나에 LineStride칸
        public int[] PeriodPoints { get; set; } = Array.Empty<int>();
        public int[] StartingSlots { get; set; } = Array.Empty<int>();
        public int Possessions { get; set; }
        public int TeamFga { get; set; }   // 규칙 판 33: 팀 야투 시도로만 센 헤이브 (옛 보관 경기는 0)
        public int TeamTpa { get; set; }

        // 선수별 경기 전·후 컨디션 (bp, 명단 순서). 이 칸이 생기기 전에 보관한 경기는 비어 있고 화면에는 컨디션이 안 나온다
        public int[] ConditionBefore { get; set; } = Array.Empty<int>();
        public int[] ConditionAfter { get; set; } = Array.Empty<int>();
    }

    public static class GameArchive
    {
        private const int EventStride = 12, LineStride = 18, InjuryStride = 4;
        private const int MadeBit = 1, OffensiveBit = 2, LiveBit = 4, FastBreakBit = 8, DunkBit = 16, TeamShotBit = 32;
        private const int NoCard = -1;

        // withTrace: 좌표 기록도 줄여 넣는다 (경기 화면과 같은 좌표 재생으로 다시 보도록. 기록이 없는 경기는 빈 글자)
        public static ArchivedGame Capture(GameResult r, bool withTrace = false)
        {
            if (r == null) throw new ArgumentNullException(nameof(r));
            var events = new int[r.Events.Count * EventStride];
            for (int i = 0; i < r.Events.Count; i++) Write(events, i * EventStride, r.Events[i]);
            var injuries = new int[r.Injuries.Count * InjuryStride];
            for (int i = 0; i < r.Injuries.Count; i++)
            {
                InjuryReport x = r.Injuries[i];
                int at = i * InjuryStride;
                injuries[at] = x.PlayerId;
                injuries[at + 1] = x.Side;
                injuries[at + 2] = x.GamesOut;
                injuries[at + 3] = x.TimeDs;
            }
            return new ArchivedGame
            {
                Seed = r.Seed, Periods = r.Periods, Home = Capture(r.Home), Away = Capture(r.Away), Events = events, Injuries = injuries,
                Trace = withTrace ? TraceCodec.Encode(r.Trace) : "",
            };
        }

        public static GameResult Restore(ArchivedGame g)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            var events = new GameEvent[g.Events.Length / EventStride];
            for (int i = 0; i < events.Length; i++) events[i] = Read(g.Events, i * EventStride);
            var injuries = new InjuryReport[g.Injuries.Length / InjuryStride];
            for (int i = 0; i < injuries.Length; i++)
            {
                int at = i * InjuryStride;
                injuries[i] = new InjuryReport(g.Injuries[at], g.Injuries[at + 1], g.Injuries[at + 2], g.Injuries[at + 3]);
            }
            return new GameResult(g.Seed, Restore(g.Home), Restore(g.Away), events, g.Periods, injuries, TraceOf(g, events.Length));
        }

        // 좌표 기록이 있고 이 경기의 이벤트와 맞을 때만 (못 읽거나 이벤트보다 앞서 가면 이벤트로만 다시 본다)
        private static SpatialTrace? TraceOf(ArchivedGame g, int eventCount)
        {
            SpatialTrace? trace = TraceCodec.Decode(g.Trace);
            if (trace == null || trace.FrameCount == 0) return null;
            return trace.EventCount(trace.FrameCount - 1) <= eventCount ? trace : null;
        }

        private static ArchivedSide Capture(TeamBox box)
        {
            TeamIdentity id = box.Team.Identity;
            var lines = new int[box.Lines.Count * LineStride];
            for (int i = 0; i < box.Lines.Count; i++) Write(lines, i * LineStride, box.Lines[i]);
            return new ArchivedSide
            {
                Team = new TeamSave
                {
                    Id = box.Team.Id, Abbr = id.Abbr, City = id.City, Nickname = id.Nickname, CityKo = id.CityKo, NicknameKo = id.NicknameKo,
                    PrimaryColor = id.PrimaryColor, SecondaryColor = id.SecondaryColor, Conference = id.Conference,
                    Roster = LeagueSnapshot.Capture(box.Lines.Select(l => l.Player).ToList()),
                },
                Lines = lines,
                PeriodPoints = box.PeriodPoints.ToArray(),
                StartingSlots = box.StartingSlots.ToArray(),
                Possessions = box.Possessions,
                TeamFga = box.TeamFga,
                TeamTpa = box.TeamTpa,
                ConditionBefore = box.Lines.Select(l => l.ConditionBeforeBp).ToArray(),
                ConditionAfter = box.Lines.Select(l => l.ConditionAfterBp).ToArray(),
            };
        }

        private static TeamBox Restore(ArchivedSide s)
        {
            TeamSave t = s.Team;
            List<Player> players = LeagueSnapshot.Restore(t.Roster);
            var team = new Team(t.Id, new TeamIdentity(t.Abbr, t.City, t.Nickname, t.Conference, t.CityKo, t.NicknameKo, t.PrimaryColor, t.SecondaryColor), players);
            var lines = new List<PlayerLine>(players.Count);
            for (int i = 0; i < players.Count; i++)
            {
                PlayerLine line = Read(s.Lines, i * LineStride, players[i]);
                line.ConditionBeforeBp = At(s.ConditionBefore, i);
                line.ConditionAfterBp = At(s.ConditionAfter, i);
                lines.Add(line);
            }
            var box = new TeamBox(team, lines) { Possessions = s.Possessions, StartingSlots = s.StartingSlots, TeamFga = s.TeamFga, TeamTpa = s.TeamTpa };
            foreach (int points in s.PeriodPoints)
            {
                box.StartPeriod();
                box.AddPeriodPoints(points);
            }
            return box;
        }

        // 옛 보관 경기(칸 없음·null·짧음)는 0 = 기록 없음
        private static int At(int[]? values, int i) => values != null && i < values.Length ? values[i] : 0;

        private static void Write(int[] to, int at, PlayerLine l)
        {
            int[] v = { l.Started ? 1 : 0, l.TimeDs, l.Fgm, l.Fga, l.Tpm, l.Tpa, l.Ftm, l.Fta, l.Orb, l.Drb, l.Ast, l.Stl, l.Blk, l.Tov, l.Pf, l.PlusMinus, l.Injured ? 1 : 0, l.OutInjured ? 1 : 0 };
            Array.Copy(v, 0, to, at, LineStride);
        }

        private static PlayerLine Read(int[] from, int at, Player player) => new PlayerLine(player)
        {
            Started = from[at] != 0, TimeDs = from[at + 1], Fgm = from[at + 2], Fga = from[at + 3], Tpm = from[at + 4], Tpa = from[at + 5], Ftm = from[at + 6], Fta = from[at + 7],
            Orb = from[at + 8], Drb = from[at + 9], Ast = from[at + 10], Stl = from[at + 11], Blk = from[at + 12], Tov = from[at + 13], Pf = from[at + 14], PlusMinus = from[at + 15],
            Injured = from[at + 16] != 0, OutInjured = from[at + 17] != 0,
        };

        private static void Write(int[] to, int at, GameEvent e)
        {
            int flags = (e.Made ? MadeBit : 0) | (e.Offensive ? OffensiveBit : 0) | (e.IsLive ? LiveBit : 0) | (e.FastBreak ? FastBreakBit : 0) | (e.Dunk ? DunkBit : 0) | (e.TeamShot ? TeamShotBit : 0);
            int[] v = { e.TimeDs, e.Period, (int)e.Type, e.Team, e.PlayerId, e.OtherId, (int)e.Zone, (int)e.ZoneTo, (int)e.Shot, flags, e.Card.HasValue ? (int)e.Card.Value : NoCard, (int)e.Style };
            Array.Copy(v, 0, to, at, EventStride);
        }

        private static GameEvent Read(int[] v, int at)
        {
            int flags = v[at + 9];
            return new GameEvent(v[at], v[at + 1], (GameEventType)v[at + 2], v[at + 3], v[at + 4], v[at + 5], (CourtZone)v[at + 6], (CourtZone)v[at + 7], (ShotKind)v[at + 8],
                (flags & MadeBit) != 0, (flags & OffensiveBit) != 0, v[at + 10] == NoCard ? (TacticCardId?)null : (TacticCardId)v[at + 10], (flags & LiveBit) != 0, (flags & FastBreakBit) != 0,
                (PlayStyle)v[at + 11], (flags & DunkBit) != 0, (flags & TeamShotBit) != 0);
        }
    }
}
