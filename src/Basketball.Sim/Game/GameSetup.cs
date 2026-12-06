using System;
using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    public sealed class GameSetup
    {
        private readonly Dictionary<int, int> _conditions = new Dictionary<int, int>();
        private readonly HashSet<int> _hurt = new HashSet<int>();   // 판 35 통증: 뛰지만 능력치 −5%
        private readonly HashSet<int> _unavailable = new HashSet<int>();
        private readonly int[] _injuryRiskBp;
        private readonly int[]?[] _starters;

        // conditions: 선수 Id → 경기 전 컨디션(bp). 없는 선수는 100%
        // unavailable: 경기 전부터 결장하는 선수 Id (부상자 명단)
        // injuries: false면 이 경기에서는 새 부상이 생기지 않는다
        public GameSetup(
            Team home,
            Team away,
            ulong seed,
            TacticPlan? homePlan = null,
            TacticPlan? awayPlan = null,
            IReadOnlyDictionary<int, int>? conditions = null,
            IEnumerable<int>? unavailable = null,
            bool injuries = true,
            bool homeAiCoach = false,
            bool awayAiCoach = false,
            int homeInjuryRiskBp = Bp.Scale,
            int awayInjuryRiskBp = Bp.Scale,
            IReadOnlyList<int>? homeStarters = null,
            IReadOnlyList<int>? awayStarters = null,
            bool roleBasedPlay = false,
            bool blockOutOfBounds = false,
            bool quarterlyCoaching = false,
            int styledPlayerId = -1,
            OffenseStyle styledOffense = OffenseStyle.Balanced,
            DefenseStyle styledDefense = DefenseStyle.Balanced,
            bool foulManagement = false,
            bool slumpRelief = false,
            bool inboundPasses = false,
            bool spatialBalance12 = false,
            bool lastShotsAndDeepThrees = false,
            bool quarterSpread = false,
            bool catchFirst = false,
            bool nbaSubs = false,
            bool passTravel = false,
            bool lowerInjuries = false,
            bool reactiveDefense = false,
            bool reboundCarom = false,
            bool bodySpacing = false,
            bool inertia = false,
            bool matchups = false,
            bool shotSense = false,
            bool staminaInjuryCare = false,
            bool tacticBalance19 = false,
            bool stoppageInbounds = false,
            bool coachStyleBonus = false,
            bool timeoutInbounds = false,
            bool driveFinish = false,
            bool rimFinishRates = false,
            bool paintZones = false,
            bool threeBalance = false,
            bool positionRoles = false,
            bool heaveStats = false,
            bool freeThrowLane = false,
            bool skillMoves = false,
            bool startersPlayFirstStint = false,
            IEnumerable<int>? playingHurt = null,
            bool lineupFit = false,
            bool freeThrowTouch = false)
        {
            LineupFit = lineupFit;
            FreeThrowTouch = freeThrowTouch;
            HeaveStats = heaveStats;
            FreeThrowLane = freeThrowLane;
            SkillMoves = skillMoves;
            StartersPlayFirstStint = startersPlayFirstStint;
            if (playingHurt != null) _hurt.UnionWith(playingHurt);
            PositionRoles = positionRoles;
            ThreeBalance = threeBalance;
            PaintZones = paintZones;
            RimFinishRates = rimFinishRates;
            DriveFinish = driveFinish;
            TimeoutInbounds = timeoutInbounds;
            CoachStyleBonus = coachStyleBonus;
            StoppageInbounds = stoppageInbounds;
            TacticBalance19 = tacticBalance19;
            StaminaInjuryCare = staminaInjuryCare;
            ShotSense = shotSense;
            Matchups = matchups;
            Inertia = inertia;
            BodySpacing = bodySpacing;
            ReboundCarom = reboundCarom;
            ReactiveDefense = reactiveDefense;
            PassTravel = passTravel;
            LowerInjuries = lowerInjuries;
            CatchFirst = catchFirst;
            NbaSubs = nbaSubs;
            QuarterSpread = quarterSpread;
            InboundPasses = inboundPasses;
            SpatialBalance12 = spatialBalance12;
            LastShotsAndDeepThrees = lastShotsAndDeepThrees;
            FoulManagement = foulManagement;
            SlumpRelief = slumpRelief;
            RoleBasedPlay = roleBasedPlay;
            BlockOutOfBounds = blockOutOfBounds;
            QuarterlyCoaching = quarterlyCoaching;
            StyledPlayerId = styledPlayerId;
            StyledOffense = styledOffense;
            StyledDefense = styledDefense;
            _starters = new[] { CopyIds(homeStarters), CopyIds(awayStarters) };
            if (homeInjuryRiskBp < 0 || awayInjuryRiskBp < 0) throw new ArgumentOutOfRangeException(nameof(homeInjuryRiskBp), "injury risk must be >= 0");
            HomeAiCoach = homeAiCoach;
            AwayAiCoach = awayAiCoach;
            _injuryRiskBp = new[] { homeInjuryRiskBp, awayInjuryRiskBp };
            Home = home ?? throw new ArgumentNullException(nameof(home));
            Away = away ?? throw new ArgumentNullException(nameof(away));
            if (home.Id == away.Id) throw new ArgumentException("home and away must be different teams", nameof(away));

            Seed = seed;
            HomePlan = homePlan ?? TacticPlan.None;
            AwayPlan = awayPlan ?? TacticPlan.None;
            InjuriesEnabled = injuries;
            if (conditions != null)
            {
                // 호출자의 사전을 참조하지 않고 두 팀 선수 값만 복사해 둔다
                CopyConditions(home, conditions);
                CopyConditions(away, conditions);
            }
            if (unavailable != null)
            {
                foreach (int id in unavailable) _unavailable.Add(id);
            }
        }

        public Team Home { get; }
        public Team Away { get; }
        public ulong Seed { get; }
        public TacticPlan HomePlan { get; }
        public TacticPlan AwayPlan { get; }
        public bool InjuriesEnabled { get; }

        // 시즌 규칙 판 4부터: 슛 선택에 주 능력치를 더 반영하고, 슈팅 파울에 수비 능력을 반영한다 (기본 꺼짐: 옛 세이브와 같은 결과)
        public bool RoleBasedPlay { get; }

        // 시즌 규칙 판 5부터: 블록된 공이 라인 밖으로 나갈 수 있고, 내 선수 플레이 스타일이 적용된다
        public bool BlockOutOfBounds { get; }
        // 시즌 규칙 판 6부터: AI 감독이 2쿼터부터 쿼터 시작마다 작전을 판단한다 (전·후반 계획과 경기 중 1회 카드 대신)
        public bool QuarterlyCoaching { get; }
        public bool FoulManagement { get; }   // 규칙 판 8: 파울이 많은 선수는 조심하고, 4쿼터 파울 관리를 남은 3분까지
        public bool SlumpRelief { get; }      // 규칙 판 9: 야투가 안 풀리는 선수는 멘탈에 비례해 슛 성공률이 오른다
        public bool SpatialBalance12 { get; } // 규칙 판 12 (위치 기반 시뮬): 득점 밸런스 (템포·3점 선호·슛 분배·카드 효과 세기)
        public bool InboundPasses { get; }
        public bool QuarterSpread { get; }   // 규칙 판 14 (위치 기반 시뮬): 2~4쿼터 시작 인바운드 대형
        public bool CatchFirst { get; }      // 규칙 판 15 (위치 기반 시뮬): 공을 잡은 그 순간에는 마지막 슛을 쏘지 않는다
        public bool ShotSense { get; }       // 규칙 판 16 (위치 기반 시뮬): 슛을 고를 때 성공률을 농구 IQ만큼만 안다 (IQ가 낮으면 붙은 수비를 얕보고 판단이 흔들린다)
        public bool Matchups { get; }        // 규칙 판 16 (위치 기반 시뮬): 스크린에 비슷한 체격끼리·스위치 수비는 맡을 선수를 바꾸고, 속공을 막으면 가까운 선수부터 잡는다
        public bool Inertia { get; }         // 규칙 판 16 (위치 기반 시뮬): 서 있다가 바로 최고 속도를 못 내고, 방향을 꺾으면 속도를 잃는다
        public bool BodySpacing { get; }     // 규칙 판 16 (위치 기반 시뮬): 선수끼리 몸이 겹치지 않는다 (움직인 뒤 가까운 둘을 떼어 놓는다)
        public bool ReboundCarom { get; }    // 규칙 판 16 (위치 기반 시뮬): 빗나간 슛은 쏜 자리의 반대편으로 많이 튄다
        public bool ReactiveDefense { get; } // 규칙 판 16 (위치 기반 시뮬): 공을 막는 수비는 공격수가 가려는 곳이 아니라 직전에 움직인 방향을 보고 따라간다
        public bool LowerInjuries { get; }   // 규칙 판 16: 경기 중 부상 확률을 낮춘다 (Injuries.LowerPerPossessionPpm)
        public bool PassTravel { get; }      // 규칙 판 16 (위치 기반 시뮬): 리드 패스는 받는 선수가 뛰어 들어가 받는다 (순간 이동 없음)
        public bool CoachStyleBonus { get; }  // 규칙 판 22: AI 감독의 쿼터 판단에서 팀 기조 카드(1쿼터 카드)에 AiCoach.StyleCardBonus를 얹는다
        public bool StartersPlayFirstStint { get; }   // 친선 경기(올스타전): 정해 준 선발은 처음 최소 출전 시간을 채운 뒤에 교체한다 (규칙 판과 무관)
        public bool FreeThrowLane { get; }    // 규칙 판 36 (위치 기반 시뮬): NBA 자유투 대형, 리바운드를 잡는 선수는 순간 이동하지 않고 뛰어가 잡는다
        public bool SkillMoves { get; }       // 규칙 판 36 (위치 기반 시뮬): 사이드스텝·핸드오프·유로스텝·드롭스텝 등 기술 동작
        public bool FreeThrowTouch { get; }   // 규칙 판 41: 자유투 70 위쪽 가파르게, 상한 99%
        public bool LineupFit { get; }        // 규칙 판 38: 선발 다섯의 자리를 다시 나눈다 (어긋남 최소, 같으면 키 큰 선수가 큰 자리)
        public bool HeaveStats { get; }       // 규칙 판 33 (위치 기반 시뮬): 빗나간 장거리 버저 헤이브는 슈터가 아닌 팀 야투 시도로 센다
        public bool PositionRoles { get; }    // 규칙 판 32 (위치 기반 시뮬): 포지션 역할·클러치 템포·제자리 골밑슛·NBA식 어시스트
        public bool ThreeBalance { get; }     // 규칙 판 31 (위치 기반 시뮬): 3점 성공률 기울기를 낮추고 한 경기 3점 시도를 나눈다
        public bool PaintZones { get; }       // 규칙 판 30 (위치 기반 시뮬): 골밑 슛은 림 4ft 안만, 그 밖 페인트는 플로터·훅슛
        public bool RimFinishRates { get; }   // 규칙 판 29 (위치 기반 시뮬): 골밑 마무리 성공률을 NBA 쪽으로, 림 앞에서 받아 꽂은 덩크는 앨리웁
        public bool DriveFinish { get; }      // 규칙 판 28 (위치 기반 시뮬): 빈 길 마무리, 레이업·골밑슛·풋백 구분과 성공률, 레이업 도움 블록
        public bool TimeoutInbounds { get; }  // 규칙 판 27 (위치 기반 시뮬): 라이브 볼 작전 타임은 공을 가진 팀만, 부르면 가까운 사이드라인 인바운드로 다시 시작
        public bool StoppageInbounds { get; } // 규칙 판 19 (위치 기반 시뮬): 테크니컬·플래그런트·수비 3초 자유투 뒤 사이드라인 인바운드로 다시 시작
        public bool TacticBalance19 { get; }  // 규칙 판 19 (위치 기반 시뮬): 작전 카드 밸런스 (슛 비중·공격 리바운드·스위치·프레스 턴오버)
        public bool StaminaInjuryCare { get; } // 규칙 판 17: 체력이 높을수록 경기 중 부상 위험이 낮다 (체력 60 = 그대로)
        public bool NbaSubs { get; }         // 규칙 판 15 (위치 기반 시뮬): 필드골 성공 뒤에는 교체하지 않는다 (4쿼터·연장 마지막 2분만 된다)
        public bool LastShotsAndDeepThrees { get; }   // 규칙 판 13 (위치 기반 시뮬): 쿼터 막판 마지막 슛 계산, 딥 쓰리 자리·표기    // 규칙 판 11 (위치 기반 시뮬): 라인 밖 선수가 인바운드 패스를 하고, 보너스 전 수비 파울도 멈췄다 사이드라인에서 넣는다

        public int StyledPlayerId { get; }
        public OffenseStyle StyledOffense { get; }
        public DefenseStyle StyledDefense { get; }

        public PlayStyleEffect StyleEffectOf(int playerId) =>
            playerId == StyledPlayerId ? PlayStyleCatalog.EffectOf(StyledOffense, StyledDefense) : PlayStyleEffect.None;

        // AI 감독이 지휘하는 쪽은 지고 있을 때 경기 중 카드를 스스로 쓴다 (스킵·관전 모두 같은 판단)
        public bool HomeAiCoach { get; }
        public bool AwayAiCoach { get; }

        public bool IsAiCoached(int side) => side == GameResult.HomeSide ? HomeAiCoach : AwayAiCoach;

        // 팀별 부상 위험 배율 (bp, 10000 = 기본). 강도 높은 훈련을 한 팀은 올라간다
        public int InjuryRiskBp(int side) => _injuryRiskBp[side];

        // 감독이 고른 선발 (슬롯 0 PG ~ 4 C). null이면 자동
        public IReadOnlyList<int>? StartersOf(int side) => _starters[side];

        private static int[]? CopyIds(IReadOnlyList<int>? ids)
        {
            if (ids == null) return null;
            var copy = new int[ids.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = ids[i];
            return copy;
        }

        public int ConditionOf(int playerId) =>
            _conditions.TryGetValue(playerId, out int c) ? Condition.Clamp(c) : Condition.Full;

        public bool IsUnavailable(int playerId) => _unavailable.Contains(playerId);

        public bool IsHurt(int playerId) => _hurt.Contains(playerId);

        private void CopyConditions(Team team, IReadOnlyDictionary<int, int> conditions)
        {
            foreach (Player p in team.Roster)
            {
                if (conditions.TryGetValue(p.Id, out int c)) _conditions[p.Id] = c;
            }
        }
    }
}
