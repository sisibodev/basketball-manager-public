using System;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Saves
{
    // 저장 파일 모델. 어떤 직렬화기(System.Text.Json, Unity의 Newtonsoft 등)든 그대로 다룰 수 있게 공개 속성·배열·열거형만 쓴다.
    // 시즌은 저장 시점 상태(SeasonSave.State)를 그대로 저장하고 불러온다 (2026-11-09부터).
    // "시즌 시작 때 리그 + 시드 + 사람의 결정 기록"도 같이 남는다: 상태가 없는 옛 세이브는 이것으로 같은 날까지 다시 진행한다 (시뮬이 결정론적이라 결과가 같다)
    public sealed class SaveGame
    {
        public const int CurrentVersion = 1;

        // 파일에 version이 없으면 0으로 읽혀 거부된다
        public int Version { get; set; }
        public string PackId { get; set; } = "";
        public string RulesId { get; set; } = "";
        public SeasonSave Season { get; set; } = new SeasonSave();
        public CareerSave? Career { get; set; }
    }

    public sealed class CareerSave
    {
        public int HumanTeamId { get; set; }
        public int Year { get; set; }
        public int TotalSeasons { get; set; }
        public ulong Seed { get; set; }
        public OwnerSave Owner { get; set; } = new OwnerSave();
    }

    public sealed class OwnerSave
    {
        public int TeamId { get; set; }
        public int Security { get; set; }
        public OwnerGoal Goal { get; set; }
        public bool Fired { get; set; }
        public OwnerVerdictSave[] History { get; set; } = Array.Empty<OwnerVerdictSave>();
    }

    public sealed class OwnerVerdictSave
    {
        public OwnerGoal Goal { get; set; }
        public bool Met { get; set; }
        public int Change { get; set; }
        public int Security { get; set; }
        public bool Fired { get; set; }
        public string Summary { get; set; } = "";
    }

    public sealed class SeasonSave
    {
        public ulong Seed { get; set; }
        public int GamesPerTeam { get; set; }
        public int PlayoffTeamsPerConference { get; set; }
        public bool Injuries { get; set; }
        public int HumanTeamId { get; set; } = -1;
        public bool AiCoaches { get; set; }
        public int MyPlayerId { get; set; } = -1;   // 육성 모드 내 선수 (-1 = 감독 모드)
        public int MyGrowthPct { get; set; } = 100;
        public bool Rebirth { get; set; } = true;   // 환생 켜기/끄기 (저장 시점 값. 필드가 없는 옛 세이브 = 켜짐)
        public int[] MyGrowthCarry { get; set; } = Array.Empty<int>();   // 옛 세이브의 성장 누적치 (1점 = 10000). 새 세이브는 MyExpCarry
        public int[] MyExpCarry { get; set; } = Array.Empty<int>();      // 시즌 시작 때 능력치별 쌓인 경험치 (0.01 단위)
        public PlayerBuild MyBuild { get; set; }
        public LegacyDrill? MyDrill { get; set; }     // 옛 세이브: 시즌 시작 때 내 선수 훈련 1개
        public Game.OffenseStyle MyOffense { get; set; }   // 시즌 시작 때 내 선수 플레이 스타일
        public Game.DefenseStyle MyDefense { get; set; }
        public TrainingDrill[] MyGear { get; set; } = Array.Empty<TrainingDrill>();   // 시즌 시작 때 집에 놓은 훈련 도구
        public PriorImpactSave[] PriorImpact { get; set; } = Array.Empty<PriorImpactSave>();   // 지난 시즌 활약 점수 (기량발전상 비교 기준)
        public TrainingDrill[] MyDrills { get; set; } = Array.Empty<TrainingDrill>();   // 시즌 시작 때 내 선수 훈련 3칸 (빈 배열 = MyDrill 또는 빌드 기본)
        public int RulesVersion { get; set; } = SeasonRules.Legacy;   // 시즌 규칙 판 (없는 옛 세이브 = 휴식기 없는 옛 규칙)
        public TacticCardId[] TeamStyles { get; set; } = Array.Empty<TacticCardId>();  // 팀 기조 (시즌을 넘어 이어진다)
        public LeagueSave StartLeague { get; set; } = new LeagueSave();
        public SeasonActionSave[] Actions { get; set; } = Array.Empty<SeasonActionSave>();
        public int Day { get; set; }
        public SeasonPhase Phase { get; set; }
        public SeasonStateSave? State { get; set; }   // 저장 시점 상태 (없는 옛 세이브는 시작 리그부터 다시 진행한다)
    }

    public sealed class PriorImpactSave
    {
        public int PlayerId { get; set; }
        public int Impact { get; set; }
    }

    public enum SeasonActionKind
    {
        Plan,
        Training,
        Trade,
        LiveCard,
        Waive,
        Sign,
        Starters,      // 사람 팀 선발 5명 (Lineup, 바꿀 때까지 매 경기)
        Commands,      // 그날 사람 팀 경기의 감독 지시 (Commands)
        PlayerTraining, // 선수 개인 훈련 분야 (PlayerId, Focus). 옛 육성 모드 세이브는 내 선수 훈련도 이것으로 남겼다
        MyDrill,        // 옛 세이브: 육성 모드 내 선수 훈련 1개 (Drill)
        MyDrills,       // 육성 모드 내 선수 훈련 3칸 (Drills, 바꿀 때까지 매 경기)
        MyGear,         // 육성 모드 집에 놓은 훈련 도구 (Drills: 그 훈련들 경험치 +25%)
        MySkills,       // 육성 모드 내 선수 스킬 (Skills: 전체 목록)
        MyPlayStyle,    // 육성 모드 내 선수 플레이 스타일 (Offense, Defense)
    }

    // 경기 중 감독 지시 하나 (CoachCommand와 같은 모양)
    public sealed class CoachCommandSave
    {
        public CoachCommandKind Kind { get; set; }
        public int Period { get; set; }
        public int RemainingDs { get; set; }
        public TacticCardId? Card { get; set; }
        public int OutId { get; set; }
        public int InId { get; set; }
        public bool Auto { get; set; }
    }

    // 시즌 중 사람의 결정 하나. Day는 그날 경기 전에 내린 결정이라는 뜻
    public sealed class SeasonActionSave
    {
        public SkillId[] Skills { get; set; } = Array.Empty<SkillId>();   // MySkills
        public int Day { get; set; }
        public SeasonActionKind Kind { get; set; }
        public int TeamId { get; set; }

        // Plan
        public TacticCardId[] FirstHalf { get; set; } = Array.Empty<TacticCardId>();
        public TacticCardId[] SecondHalf { get; set; } = Array.Empty<TacticCardId>();

        // Training
        public TrainingFocus Focus { get; set; }
        public TrainingIntensity Intensity { get; set; }

        // Trade: TeamId가 Sends를 주고 OtherTeamId가 Receives를 준다
        public int OtherTeamId { get; set; }
        public int[] Sends { get; set; } = Array.Empty<int>();
        public int[] Receives { get; set; } = Array.Empty<int>();

        // LiveCard: 그날 사람 팀 경기의 Period 쿼터 남은 시간 RemainingDs(0.1초)에 Card를 낸다
        public TacticCardId Card { get; set; }
        public int Period { get; set; }
        public int RemainingDs { get; set; }

        // MyDrill (옛 세이브)
        public LegacyDrill Drill { get; set; }

        // MyDrills
        public TrainingDrill[] Drills { get; set; } = Array.Empty<TrainingDrill>();

        // MyPlayStyle
        public Game.OffenseStyle Offense { get; set; }
        public Game.DefenseStyle Defense { get; set; }

        // Waive·Sign: 사람 팀(TeamId)이 방출하거나 최저 연봉으로 영입한 선수
        public int PlayerId { get; set; }

        // Starters: 슬롯 0 PG ~ 4 C 선수 Id (빈 배열 = 자동)
        public int[] Lineup { get; set; } = Array.Empty<int>();

        // Commands: 그날 사람 팀 경기의 감독 지시 (시각 순)
        public CoachCommandSave[] Commands { get; set; } = Array.Empty<CoachCommandSave>();
    }

    public sealed class LeagueSave
    {
        public int SeasonNumber { get; set; }
        public int StartYear { get; set; }   // 시즌 1이 시작하는 해 (2026-11-15부터. 0 = 옛 세이브 → 2026)
        public Offseasons.TeamChange[] TeamChanges { get; set; } = Array.Empty<Offseasons.TeamChange>();   // 시작 연도 실제 리그의 팀 변화
        public int NextPlayerId { get; set; }
        public TeamSave[] Teams { get; set; } = Array.Empty<TeamSave>();
        public PlayerSave[] FreeAgents { get; set; } = Array.Empty<PlayerSave>();
        public ContractSave[] Contracts { get; set; } = Array.Empty<ContractSave>();
        public DeadMoneySave[] DeadMoney { get; set; } = Array.Empty<DeadMoneySave>();
        public Offseasons.CareerPeak[] Careers { get; set; } = Array.Empty<Offseasons.CareerPeak>();
        public Offseasons.HallEntry[] HallOfFame { get; set; } = Array.Empty<Offseasons.HallEntry>();
        public Seasons.SeasonSummary[] SeasonHistory { get; set; } = Array.Empty<Seasons.SeasonSummary>();   // 옛 세이브에는 없다
        public int SeasonsSinceRebirth { get; set; }   // 지난 환생 뒤 오프시즌 수 (옛 세이브에는 없어 0)
        public bool LegendsSeeded { get; set; }        // 구단 전설을 명예의 전당에 올렸다 (옛 세이브에는 없어 false)
        public CoachSave[] Coaches { get; set; } = Array.Empty<CoachSave>();   // 팀 감독 (규칙 판 22부터, 옛 세이브에는 없다)
        public Trades.TeamDirection[] Directions { get; set; } = Array.Empty<Trades.TeamDirection>();   // 팀 방향 (규칙 판 23부터, 팀 Id 순)
        public FormerNameSave[] FormerNames { get; set; } = Array.Empty<FormerNameSave>();   // 떠난 선수 이름 장부 (2026-11-20부터, 옛 세이브에는 없다)
        public Offseasons.SharedOrigin[] SharedOrigins { get; set; } = Array.Empty<Offseasons.SharedOrigin>();   // 드래프트에 나온 서버 선수 (작업 69, 옛 세이브에는 없다)
        public Coaching.CoachChange[] CoachChanges { get; set; } = Array.Empty<Coaching.CoachChange>();   // 감독 교체 · 기조 변경 기록 (작업 84, 옛 세이브에는 없다)
    }

    public sealed class FormerNameSave
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
    }

    public sealed class CoachSave
    {
        public int TeamId { get; set; }
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public TacticCardId Style { get; set; }
        public int Tenure { get; set; }           // 판 25: 이 팀에서 마친 시즌 수 (옛 세이브는 0)
        public int LowSeasons { get; set; }       // 승률 .350 미만 연속 시즌
        public int MissedPlayoffs { get; set; }   // 플레이오프 탈락 연속 시즌
    }

    public sealed class TeamSave
    {
        public int Id { get; set; }
        public string Abbr { get; set; } = "";
        public string City { get; set; } = "";
        public string Nickname { get; set; } = "";
        public string CityKo { get; set; } = "";
        public string NicknameKo { get; set; } = "";
        public string PrimaryColor { get; set; } = "";     // 팀 색 (예전 세이브는 비어 있고 Unity가 팩에서 채운다)
        public string SecondaryColor { get; set; } = "";
        public Conference Conference { get; set; }
        public string Franchise { get; set; } = "";   // 구단 (비면 Abbr. 2026-11-15부터)
        public PlayerSave[] Roster { get; set; } = Array.Empty<PlayerSave>();
    }

    public sealed class PlayerSave
    {
        public int Id { get; set; }
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public int Age { get; set; }
        public int HeightCm { get; set; }
        public int WeightKg { get; set; }
        public Position Primary { get; set; }
        public Position? Secondary { get; set; }
        public int[] Ratings { get; set; } = Array.Empty<int>();
        public int Potential { get; set; }
        public SkillId[] Skills { get; set; } = Array.Empty<SkillId>();   // 옛 세이브는 비어 있다 (시즌을 만들 때 채운다)
        public bool Reborn { get; set; }
    }

    public sealed class ContractSave
    {
        public int PlayerId { get; set; }
        public int SeasonsWithTeam { get; set; }
        public long[] Salaries { get; set; } = Array.Empty<long>();
        public ContractKind Kind { get; set; }
        public ContractOption FinalYearOption { get; set; }
    }

    // 팀이 부담하는 데드 머니 (웨이브한 선수의 남은 연봉)
    public sealed class DeadMoneySave
    {
        public int TeamId { get; set; }
        public ContractSave[] Contracts { get; set; } = Array.Empty<ContractSave>();
    }
}
