namespace Basketball.Sim.Game
{
    public enum CoachCommandKind
    {
        Timeout,       // 작전 타임: Card를 이 쿼터 끝(또는 다음 타임아웃)까지 쓴다. Card가 없으면 팀 기조로 돌아간다
        Substitution,  // OutId를 빼고 InId를 넣는다
        AutoSubs,      // Auto: 교체를 벤치(시뮬)에 맡길지
    }

    // 경기 중 감독 지시 하나. Period 쿼터 남은 시간 RemainingDs(0.1초)가 되는 순간에 낸다.
    // 같은 GameSetup에 같은 지시 목록이면 항상 같은 경기가 나온다 (관전 화면과 시즌 기록이 같다)
    public readonly struct CoachCommand
    {
        private CoachCommand(CoachCommandKind kind, int period, int remainingDs, TacticCardId? card, int outId, int inId, bool auto)
        {
            Kind = kind;
            Period = period;
            RemainingDs = remainingDs;
            Card = card;
            OutId = outId;
            InId = inId;
            Auto = auto;
        }

        public CoachCommandKind Kind { get; }
        public int Period { get; }
        public int RemainingDs { get; }
        public TacticCardId? Card { get; }
        public int OutId { get; }
        public int InId { get; }
        public bool Auto { get; }

        public static CoachCommand Timeout(int period, int remainingDs, TacticCardId? card) =>
            new CoachCommand(CoachCommandKind.Timeout, period, remainingDs, card, 0, 0, false);

        public static CoachCommand Substitution(int period, int remainingDs, int outId, int inId) =>
            new CoachCommand(CoachCommandKind.Substitution, period, remainingDs, null, outId, inId, false);

        public static CoachCommand AutoSubs(int period, int remainingDs, bool auto) =>
            new CoachCommand(CoachCommandKind.AutoSubs, period, remainingDs, null, 0, 0, auto);
    }

    // 경기 중 선수 상태 (교체 화면용)
    public readonly struct CourtPlayerStatus
    {
        public CourtPlayerStatus(int playerId, bool onCourt, int slot, int energyPct, int fouls, bool isOut, int points, int minutes)
        {
            PlayerId = playerId;
            OnCourt = onCourt;
            Slot = slot;
            EnergyPct = energyPct;
            Fouls = fouls;
            IsOut = isOut;
            Points = points;
            Minutes = minutes;
        }

        public int PlayerId { get; }
        public bool OnCourt { get; }
        public int Slot { get; }        // 코트 위면 0 PG ~ 4 C, 아니면 -1
        public int EnergyPct { get; }   // 지금 체력 (0~100)
        public int Fouls { get; }
        public bool IsOut { get; }      // 6반칙·부상·결장
        public int Points { get; }
        public int Minutes { get; }
    }
}
