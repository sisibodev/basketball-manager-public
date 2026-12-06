using System;
using System.Collections.Generic;

namespace Basketball.Sim.Game
{
    // 경기 한 판을 끝까지 시뮬 (스킵). 같은 GameSetup(시드 포함)이면 항상 같은 GameResult를 낸다.
    // 단계 진행·경기 중 카드가 필요하면 GameSession을 직접 쓴다
    public static class GameSimulator
    {
        public static GameResult Simulate(GameSetup setup)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            return new GameSession(setup).RunToEnd();
        }

        // period 쿼터 남은 시간 remainingDs(0.1초)가 되는 순간 side 팀이 경기 중 카드를 낸다.
        // 그 순간까지는 Simulate와 똑같이 진행된다 (관전 화면에서 본 경기와 시즌에 기록되는 경기가 같다)
        public static GameResult SimulateWithLiveCard(GameSetup setup, int side, TacticCardId card, int period, int remainingDs)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            var session = new GameSession(setup);
            while (!session.IsFinished && !session.HasReached(period, remainingDs)) session.Step();
            if (!session.IsFinished) session.PlayLiveCard(side, card);
            return session.RunToEnd();
        }

        // side 팀 감독 지시를 시각 순서대로 내리며 끝까지 진행한다. 각 지시의 순간까지는 Simulate와 똑같다
        public static GameResult SimulateWithCommands(GameSetup setup, int side, IReadOnlyList<CoachCommand> commands)
        {
            GameSession session = SessionWithCommands(setup, side, commands, untilPeriod: int.MaxValue, untilRemainingDs: 0);
            return session.RunToEnd();
        }

        // 지시를 내리며 period 쿼터 남은 시간 remainingDs 순간까지 진행한 세션 (관전 화면의 교체 패널이 지금 체력·파울을 읽는다)
        public static GameSession SessionAt(GameSetup setup, int side, IReadOnlyList<CoachCommand> commands, int period, int remainingDs) =>
            SessionWithCommands(setup, side, commands, period, remainingDs);

        private static GameSession SessionWithCommands(GameSetup setup, int side, IReadOnlyList<CoachCommand> commands,
            int untilPeriod, int untilRemainingDs)
        {
            if (setup == null) throw new ArgumentNullException(nameof(setup));
            if (commands == null) throw new ArgumentNullException(nameof(commands));
            List<CoachCommand> inOrder = InTimeOrder(commands);
            var session = new GameSession(setup);
            int next = 0;
            RunUntil(session, side, inOrder, ref next, untilPeriod, untilRemainingDs);
            return session;
        }

        // 시각 순서로 낸다 (같은 시각이면 받은 순서). 순서가 뒤섞인 목록이어도 관전 화면과 시즌이 같은 경기를 낸다
        private static List<CoachCommand> InTimeOrder(IReadOnlyList<CoachCommand> commands)
        {
            var sorted = new List<CoachCommand>(commands);
            var order = new List<int>(sorted.Count);
            for (int i = 0; i < sorted.Count; i++) order.Add(i);
            order.Sort((a, b) =>
            {
                int byTime = CompareTime(sorted[a], sorted[b]);
                return byTime != 0 ? byTime : a.CompareTo(b);
            });
            var inOrder = new List<CoachCommand>(order.Count);
            foreach (int i in order) inOrder.Add(sorted[i]);
            return inOrder;
        }

        // 지시를 내리며 그 순간까지 진행한다. 멈춘 세션에 더 늦은 순간을 주고 다시 부르면 처음부터 돌린 것과 같은 자리에 선다
        // (멈추는 조건만 다르고 진행 순서는 같다. HasReached는 늦은 순간에 닿았으면 이른 순간에도 닿은 것이다)
        private static void RunUntil(GameSession session, int side, IReadOnlyList<CoachCommand> commands, ref int next, int untilPeriod, int untilRemainingDs)
        {
            while (!session.IsFinished)
            {
                while (next < commands.Count && session.HasReached(commands[next].Period, commands[next].RemainingDs))
                {
                    session.Apply(side, commands[next++]);
                }
                if (session.HasReached(untilPeriod, untilRemainingDs)) break;
                session.Step();
            }
        }

        // 관전 화면처럼 같은 지시로 점점 늦은 순간을 계속 물을 때: 세션 하나를 이어서 진행한다 (매번 경기 처음부터 다시 돌리지 않는다).
        // 더 이른 순간을 물으면(되감기) 처음부터 다시 돌린다. 결과는 SessionAt과 같다. 지시가 바뀌면 새로 만든다
        public sealed class SessionCursor
        {
            private readonly GameSetup _setup;
            private readonly int _side;
            private readonly List<CoachCommand> _commands;
            private GameSession? _session;
            private int _next;
            private int _period = int.MinValue, _remainingDs;

            public SessionCursor(GameSetup setup, int side, IReadOnlyList<CoachCommand> commands)
            {
                _setup = setup ?? throw new ArgumentNullException(nameof(setup));
                if (commands == null) throw new ArgumentNullException(nameof(commands));
                _side = side;
                _commands = InTimeOrder(commands);
            }

            public int Restarts { get; private set; }   // 처음부터 다시 돌린 횟수 (테스트용)

            // period 쿼터 남은 시간 remainingDs 순간의 세션. 돌려준 세션은 다음 호출에서 이어서 진행되므로 읽기만 한다
            public GameSession At(int period, int remainingDs)
            {
                bool earlier = _session != null && (period < _period || (period == _period && remainingDs > _remainingDs));
                if (_session == null || earlier)
                {
                    _session = new GameSession(_setup);
                    _next = 0;
                    Restarts++;
                }
                _period = period;
                _remainingDs = remainingDs;
                RunUntil(_session, _side, _commands, ref _next, period, remainingDs);
                return _session;
            }
        }

        // 이른 지시가 앞 (쿼터가 작을수록, 같은 쿼터면 남은 시간이 많을수록)
        public static int CompareTime(CoachCommand a, CoachCommand b) =>
            a.Period != b.Period ? a.Period.CompareTo(b.Period) : b.RemainingDs.CompareTo(a.RemainingDs);
    }
}
