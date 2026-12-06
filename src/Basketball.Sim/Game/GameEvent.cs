namespace Basketball.Sim.Game
{
    public enum GameEventType
    {
        PeriodStart,
        PeriodEnd,
        Pass,
        Shot,
        Block,
        Rebound,
        Turnover,
        Steal,
        Foul,
        FreeThrow,
        Substitution,
        TacticCard, // 하프 시작 시 계획 카드, 또는 경기 중 1회 카드 (IsLive)
        Injury,
        Timeout,    // 작전 타임 (Card = 바꾼 작전, 없으면 팀 기조로)
        BlockedOut, // 블록된 공이 라인 밖으로 나갔다 (Team = 공을 그대로 갖는 공격 팀)
    }

    // 이벤트에 붙는 특별한 플레이 (중계·연출용, 해시에 넣는다)
    public enum PlayStyle
    {
        None,
        Charge,        // Foul: 공격자 파울 (턴오버와 함께, 팀 파울에 안 센다)
        Technical,     // Foul: 테크니컬 (자유투 1개, 개인·팀 파울에 안 센다)
        Flagrant,      // Foul: 플래그런트 (자유투 2개 + 공격권)
        OneManBreak,   // Shot: 스틸한 선수가 혼자 달려 마무리
        AlleyOop,      // Shot: 앨리웁 (성공한 골밑 슛)
        BuzzerBeater,  // Shot: 쿼터 종료 버저와 함께 쏜 슛
        ThreeSeconds,  // Turnover: 공격 3초 바이올레이션 (위치 기반 시뮬만)
        NoCharge,      // Foul: 노 차지 존 안에서 부딪힌 수비자 파울 (위치 기반 시뮬만)
        BlockedOut,    // Block: 블록된 공이 라인 밖으로 나갔다 (위치 기반 시뮬만)
        Backcourt,     // Turnover: 넘어온 공을 하프라인 뒤로 다시 몰고 갔다 (위치 기반 시뮬만)
        ThreeSecondsJammed, // Turnover: 수비에 막혀 페인트를 못 빠져나온 3초 바이올레이션 (위치 기반 시뮬만)
        ChaseBlock,    // Block: 제쳐진 수비가 뒤에서 따라와 쳐냈다 (위치 기반 시뮬만)
        DefensiveThreeSeconds, // Foul: 수비 3초 (테크니컬 자유투 1개, 공격권 유지. 위치 기반 시뮬만)
        StepBack,      // Shot: 한 걸음 뒤로 빠져 쏜 점퍼 (위치 기반 시뮬만)
        Fadeaway,      // Shot: 뒤로 뛰며 쏜 점퍼 (위치 기반 시뮬만)
        LeadPass,      // Pass: 뛰어드는 동료 앞 빈 공간으로 찔러 넣은 패스 (위치 기반 시뮬만)
        DeepThree,     // Shot: 27ft 넘게 떨어진 딥 쓰리 (위치 기반 시뮬 규칙 판 13부터)
        Layup,         // Shot: 골대 쪽으로 달려가며 올려 놓은 골밑 슛 (위치 기반 시뮬 규칙 판 28부터)
        CloseShot,     // Shot: 골밑에서 제자리로 뛰어 쏜 골밑 슛 (위치 기반 시뮬 규칙 판 28부터)
        Putback,       // Shot: 공격 리바운드를 잡자마자 바로 쏜 골밑 슛 (위치 기반 시뮬 규칙 판 28부터)
        Floater,       // Shot: 골밑(4ft) 밖 페인트에서 골대 쪽으로 움직이며 띄워 올린 슛 (위치 기반 시뮬 규칙 판 30부터)
        Hook,          // Shot: 골밑(4ft) 밖 페인트에서 제자리로 쏜 훅슛 (위치 기반 시뮬 규칙 판 30부터)
        SideStep,      // Shot: 옆으로 한 걸음 빠져 쏜 점퍼 (위치 기반 시뮬 규칙 판 36부터)
        EuroStep,      // Shot: 길목의 수비를 지그재그 두 걸음으로 피해 올린 레이업 (규칙 판 36부터. 마무리 종류는 레이업)
        DropStep,      // Shot: 포스트업에서 수비 옆으로 반원을 돌아 들어가 올린 골밑 슛 (규칙 판 36부터. 마무리 종류는 골밑슛)
        Handoff,       // Pass: 손에서 손으로 건네주는 핸드오프 (규칙 판 36부터. 건넨 선수는 받은 선수의 수비에 스크린을 건다)
        Turnaround,    // Shot: 등지고 받아 돌며 쏜 턴어라운드 점퍼 (규칙 판 36부터. 연출 표시, 계산은 중거리 그대로)
    }

    public enum ShotKind
    {
        None,
        Rim, // 골밑 (레이업·덩크·플로터)
        Mid,
        Three,
    }

    // 시각화용 대략적 위치 (브리프 5.3). 좌표 변환은 뷰가 한다
    public enum CourtZone
    {
        None,
        Backcourt,
        TopOfKey,
        LeftWing,
        RightWing,
        LeftCorner,
        RightCorner,
        LeftElbow,
        RightElbow,
        LeftBaseline,
        RightBaseline,
        Paint,
        Rim,
    }

    // 이벤트 로그 한 줄. 시각화 단계의 입력이다.
    // PlayerId = 행동한 선수 (패스한 선수, 슈터, 블로커, 리바운더, 턴오버·스틸·파울한 선수, 자유투 슈터, 교체 투입 선수)
    // OtherId  = 상대 선수 (패스 받은 선수, 블록·스틸당한 선수, 파울당한 선수, 교체 아웃 선수). 없으면 0
    public readonly struct GameEvent
    {
        public GameEvent(
            int timeDs,
            int period,
            GameEventType type,
            int team,
            int playerId,
            int otherId = 0,
            CourtZone zone = CourtZone.None,
            CourtZone zoneTo = CourtZone.None,
            ShotKind shot = ShotKind.None,
            bool made = false,
            bool offensive = false,
            TacticCardId? card = null,
            bool isLive = false,
            bool fastBreak = false,
            PlayStyle style = PlayStyle.None,
            bool dunk = false,
            bool teamShot = false)
        {
            TeamShot = teamShot;
            Dunk = dunk;
            FastBreak = fastBreak;
            Style = style;
            Card = card;
            IsLive = isLive;
            TimeDs = timeDs;
            Period = period;
            Type = type;
            Team = team;
            PlayerId = playerId;
            OtherId = otherId;
            Zone = zone;
            ZoneTo = zoneTo;
            Shot = shot;
            Made = made;
            Offensive = offensive;
        }

        public int TimeDs { get; }          // 경기 시작부터 경과 시간 (0.1초 단위)
        public int Period { get; }          // 1~4 쿼터, 5 이상 연장
        public GameEventType Type { get; }
        public int Team { get; }            // 0 = 홈, 1 = 원정, -1 = 없음 (쿼터 시작·종료)
        public int PlayerId { get; }
        public int OtherId { get; }
        public CourtZone Zone { get; }
        public CourtZone ZoneTo { get; }    // 패스 도착 위치
        public ShotKind Shot { get; }
        public bool Made { get; }           // Shot·FreeThrow 성공 여부
        public bool Offensive { get; }      // Rebound: 공격 리바운드, Foul: 슈팅 파울
        public TacticCardId? Card { get; }  // TacticCard 이벤트의 카드
        public bool IsLive { get; }         // TacticCard: 경기 중 1회 카드면 true, 하프 계획 카드면 false
        public bool FastBreak { get; }      // Pass·Shot: 속공 중 (연출용, 해시에는 넣지 않는다)
        public bool Dunk { get; }           // Shot: 들어간 골밑 슛이 덩크였다 (연출용, 해시에는 넣지 않는다)
        public bool TeamShot { get; }       // Shot: 규칙 판 33 빗나간 장거리 버저 헤이브. 슈터가 아닌 팀 야투 시도로 센다 (해시에 넣는다)
        public PlayStyle Style { get; }     // Foul: 차징·테크니컬·플래그런트, Shot: 원맨 속공·앨리웁·버저비터
    }
}
