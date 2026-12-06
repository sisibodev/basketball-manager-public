using System.Collections.Generic;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 선발·교체 규칙. 데드볼마다 슬롯별로 "코트 위 선수 가치 vs 벤치 최고 가치"를 비교해 교체한다.
    // 가치 = OVR - 포지션 이탈 - 피로 - 파울 트러블 - 가비지 타임
    internal static class Rotation
    {
        // chosen: 감독이 고른 선발 (슬롯 순서, 없으면 자동). 규칙은 StartingLineup과 같다
        // firstStint: 선발도 방금 들어간 선수처럼 최소 출전 시간(MinStintDs) 동안 교체하지 않는다 (올스타전, 2026-11-16)
        // fit: 규칙 판 38 — 다섯 명의 자리를 다시 나눈다 (StartingLineup.FitSlots)
        public static void SetStarters(GameState g, TeamState t, IReadOnlyList<int>? chosen = null, bool firstStint = false, bool fit = false)
        {
            int[] lineup = StartingLineup.Pick(t.Team.Roster, id => !StateOf(t, id).IsOut, chosen, fit);
            t.Box.StartingSlots = lineup;
            for (int slot = 0; slot < lineup.Length; slot++)
            {
                PlayerState p = StateOf(t, lineup[slot]);
                PutOnCourt(t, p, slot);
                p.Line.Started = true;
                if (firstStint) p.LastSubDs = g.NowDs;
            }
        }

        // 감독 교체: 코트 위 outgoing 자리에 벤치의 incoming을 넣는다. 못 하면 false
        public static bool Manual(GameState g, TeamState t, int outId, int inId)
        {
            PlayerState? outgoing = Find(t, outId);
            PlayerState? incoming = Find(t, inId);
            if (outgoing == null || incoming == null || !outgoing.OnCourt || incoming.OnCourt || incoming.IsOut) return false;
            Swap(g, t, outgoing, incoming, outgoing.Slot);
            return true;
        }

        private static PlayerState StateOf(TeamState t, int id) =>
            Find(t, id) ?? throw new System.InvalidOperationException($"player {id} is not on {t.Team.Identity.Abbr}");

        private static PlayerState? Find(TeamState t, int id)
        {
            foreach (PlayerState p in t.Players)
            {
                if (p.Player.Id == id) return p;
            }
            return null;
        }

        // forcedOnly: 6반칙·부상처럼 데드볼이 아닌 순간에 빠지는 선수만 바꾸고 나머지 슬롯은 건드리지 않는다
        // 감독이 자동 교체를 끄면 6반칙·부상 교체만 한다
        public static void Check(GameState g, TeamState t, bool forcedOnly = false)
        {
            if (!t.AutoSubs) forcedOnly = true;
            for (int slot = 0; slot < Positions.Count; slot++)
            {
                PlayerState current = t.Court[slot];
                bool forced = current.IsOut;
                if (!forced && (forcedOnly || IsProtected(g, t, current))) continue;
                int currentValue = forced ? int.MinValue : Value(g, t, current, slot);

                PlayerState? best = null;
                int bestValue = int.MinValue;
                foreach (PlayerState p in t.Players)
                {
                    if (p.OnCourt || p.IsOut) continue;
                    if (!forced && Distance(p, slot) > 1) continue;
                    if (!forced && g.NowDs - p.LastSubDs < SimTuning.MinRestDs) continue;
                    int v = Value(g, t, p, slot);
                    if (v > bestValue)
                    {
                        best = p;
                        bestValue = v;
                    }
                }

                if (best == null) continue; // 교체 가능 인원이 없으면 그대로 (6반칙·부상 선수도 남는다)
                if (forced || bestValue > currentValue + SimTuning.SubMargin)
                {
                    Swap(g, t, current, best, slot);
                }
            }
        }

        public static bool HasOutPlayerOnCourt(TeamState t)
        {
            foreach (PlayerState p in t.Court)
            {
                if (p.IsOut) return true;
            }
            return false;
        }

        // 방금 들어간 선수는 최소 출전 시간을 채울 때까지 빼지 않는다. 파울 트러블·가비지 타임은 예외
        private static bool IsProtected(GameState g, TeamState t, PlayerState p)
        {
            if (g.NowDs - p.LastSubDs >= SimTuning.MinStintDs) return false;
            return !InFoulTrouble(g, p) && !IsGarbageTime(g, t);
        }

        private static int Value(GameState g, TeamState t, PlayerState p, int slot)
        {
            int value = p.Player.Ovr;
            value -= Distance(p, slot) * SimTuning.OutOfPositionPenalty;
            if (p.Energy < SimTuning.FatigueFreeEnergy) value -= (SimTuning.FatigueFreeEnergy - p.Energy) / SimTuning.FatigueDivisor;
            value -= OverPaceMinutes(g, t, p) * SimTuning.OverPacePenaltyPerMinute;
            if (InFoulTrouble(g, p)) value -= SimTuning.FoulTroublePenalty;
            if (IsGarbageTime(g, t) && p.RosterRank < SimTuning.GarbageTimeCoreRoster) value -= SimTuning.GarbageTimePenalty;
            return value;
        }

        // 로스터 순위별 목표 출전 시간을 경과 시간 비율로 나눈 "지금까지의 목표"보다 더 뛴 분 수.
        // 실력 차가 커도 스타가 40분 넘게 뛰지 않도록 하는 장치. 4쿼터 막판 접전과 연장은 제외
        private static int OverPaceMinutes(GameState g, TeamState t, PlayerState p)
        {
            if (g.Period > SimTuning.RegulationPeriods) return 0;
            if (g.Period == SimTuning.RegulationPeriods && g.RemainingDs <= SimTuning.LateGameFoulTroubleIgnoreDs) return 0;
            if (p.RosterRank >= SimTuning.TargetMinutesByRank.Length) return 0; // 벤치 출전 시간은 OVR·피로에 맡긴다

            int target = SimTuning.TargetMinutesByRank[p.RosterRank] + t.Mods.MinutesTargetDelta;
            int regulation = SimTuning.RegulationPeriods * SimTuning.QuarterDs;
            int expectedDs = (int)((long)target * 600 * g.NowDs / regulation);
            int over = (p.Line.TimeDs - expectedDs) / 600;
            return over > 0 ? over : 0;
        }

        // 1쿼터 2개, 2쿼터 3개, 3쿼터 4개, 4쿼터 5개 이상이면 쉰다. 4쿼터 막판과 연장은 예외
        private static bool InFoulTrouble(GameState g, PlayerState p)
        {
            if (g.Period > SimTuning.RegulationPeriods) return false;
            int ignoreDs = g.FoulManagement ? SimTuning.ManagedFoulTroubleIgnoreDs : SimTuning.LateGameFoulTroubleIgnoreDs;
            if (g.Period == SimTuning.RegulationPeriods && g.RemainingDs <= ignoreDs) return false;
            return p.Fouls >= g.Period + 1;
        }

        private static bool IsGarbageTime(GameState g, TeamState t)
        {
            if (g.Period < SimTuning.RegulationPeriods) return false;
            if (g.RemainingDs > SimTuning.GarbageTimeRemainingDs) return false;
            int margin = g.Margin(t);
            return margin >= SimTuning.GarbageTimeMargin || margin <= -SimTuning.GarbageTimeMargin;
        }

        private static int Distance(PlayerState p, int slot) => StartingLineup.Distance(p.Player, slot);

        private static void PutOnCourt(TeamState t, PlayerState p, int slot)
        {
            p.OnCourt = true;
            p.Slot = slot;
            t.Court[slot] = p;
        }

        private static void Swap(GameState g, TeamState t, PlayerState outgoing, PlayerState incoming, int slot)
        {
            outgoing.OnCourt = false;
            outgoing.Slot = -1;
            outgoing.LastSubDs = g.NowDs;
            incoming.LastSubDs = g.NowDs;
            PutOnCourt(t, incoming, slot);
            g.Record(new GameEvent(g.NowDs, g.Period, GameEventType.Substitution, t.Side,
                incoming.Player.Id, outgoing.Player.Id));
        }
    }
}
