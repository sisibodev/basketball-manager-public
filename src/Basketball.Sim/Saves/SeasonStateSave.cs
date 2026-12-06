using System;
using Basketball.Sim.Game;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Saves
{
    // 저장 시점의 시즌 상태 그대로 (2026-11-09부터). 있으면 불러올 때 지난 경기를 다시 돌리지 않고 이 값으로 바로 이어 간다.
    // 시작 리그·결정 기록(SeasonSave.StartLeague·Actions)도 계속 같이 남겨, 이 항목을 모르는 예전 빌드도 다시 진행해서 읽을 수 있다
    public sealed class SeasonStateSave
    {
        public LeagueSave League { get; set; } = new LeagueSave();   // 지금 리그 (트레이드·성장·영입 반영)
        public int NextScheduled { get; set; }                       // 치른 정규 시즌 경기 수 (Schedule 순서)
        public int GameCounter { get; set; }                         // 경기 seed 번호
        public int NextPlayoffDay { get; set; }
        public GameScoreSave[] Scores { get; set; } = Array.Empty<GameScoreSave>();               // 치른 정규 시즌 경기 점수 (순위는 이것으로 다시 센다)
        public PlayoffGameSave[] PlayoffGames { get; set; } = Array.Empty<PlayoffGameSave>();     // 플레이인(Round 0)·플레이오프 경기 (대진은 이것으로 다시 짠다)
        public StatLineSave[] RegularSeasonStats { get; set; } = Array.Empty<StatLineSave>();
        public StatLineSave[] PlayoffStats { get; set; } = Array.Empty<StatLineSave>();
        public ConditionSave[] Condition { get; set; } = Array.Empty<ConditionSave>();            // 등록 순서
        public IdCountSave[] Injuries { get; set; } = Array.Empty<IdCountSave>();                 // 선수별 남은 결장 경기 수
        public IdCountSave[] Pains { get; set; } = Array.Empty<IdCountSave>();                    // 판 35 통증: 선수별 남은 경기 수 (옛 세이브는 없음)
        public TrainingAccSave[] TrainingAcc { get; set; } = Array.Empty<TrainingAccSave>();      // 주간 훈련 누적 (1점이 안 된 값)
        public TeamTrainingSave[] TrainingPlans { get; set; } = Array.Empty<TeamTrainingSave>();
        public PlayerTrainingSave[] PlayerTraining { get; set; } = Array.Empty<PlayerTrainingSave>();
        public string[] Transactions { get; set; } = Array.Empty<string>();
        public NewsSave[] News { get; set; } = Array.Empty<NewsSave>();
        public int[] AllStarEast { get; set; } = Array.Empty<int>();   // 올스타 (뽑힌 순서, 앞 5명이 선발). 아직 안 뽑았으면 빈 배열
        public int[] AllStarWest { get; set; } = Array.Empty<int>();

        // 사람 팀: 작전, 선발 (빈 배열 = 자동), 그날 경기에 낼 경기 중 카드·감독 지시 (저장하고 아직 경기를 안 치렀을 때)
        public TacticCardId[] PlanFirstHalf { get; set; } = Array.Empty<TacticCardId>();
        public TacticCardId[] PlanSecondHalf { get; set; } = Array.Empty<TacticCardId>();
        public int[] HumanStarters { get; set; } = Array.Empty<int>();
        public bool HasLiveCard { get; set; }
        public TacticCardId LiveCard { get; set; }
        public int LiveCardPeriod { get; set; }
        public int LiveCardRemainingDs { get; set; }
        public bool HasCommands { get; set; }
        public CoachCommandSave[] Commands { get; set; } = Array.Empty<CoachCommandSave>();

        // 육성 모드 내 선수: 지금 경험치, 지난 경기 성장, 지난 경기 뒤 쌓인 경험치, 훈련·도구·플레이 스타일
        public int[] MyExp { get; set; } = Array.Empty<int>();
        public RatingGainSave[] LastGrowth { get; set; } = Array.Empty<RatingGainSave>();
        public RatingGainSave[] SinceLastGame { get; set; } = Array.Empty<RatingGainSave>();
        public TrainingDrill[] MyDrills { get; set; } = Array.Empty<TrainingDrill>();
        public TrainingDrill[] MyGear { get; set; } = Array.Empty<TrainingDrill>();
        public OffenseStyle MyOffense { get; set; }
        public DefenseStyle MyDefense { get; set; }
    }

    // 이적 소식 한 건 (LeagueNewsItem과 같은 값. 계산 속성 없이 저장 칸만)
    public sealed class NewsSave
    {
        public int Day { get; set; }
        public NewsKind Kind { get; set; }
        public int TeamId { get; set; }
        public int OtherTeamId { get; set; } = -1;
        public NewsPlayer[] ToTeam { get; set; } = Array.Empty<NewsPlayer>();
        public NewsPlayer[] ToOther { get; set; } = Array.Empty<NewsPlayer>();
        public int Years { get; set; }
        public long FirstYear { get; set; }
        public bool Big { get; set; }
    }

    public sealed class GameScoreSave
    {
        public int Home { get; set; }
        public int Away { get; set; }
    }

    public sealed class PlayoffGameSave
    {
        public int Day { get; set; }
        public int Round { get; set; }
        public int GameNumber { get; set; }
        public int HomeId { get; set; }
        public int AwayId { get; set; }
        public int HomeScore { get; set; }
        public int AwayScore { get; set; }
    }

    // 선수 시즌 누적 한 줄. 줄의 선수는 그 줄을 처음 만들 때의 선수다 (시즌 시작 로스터 또는 처음 뛴 경기 때).
    // 시즌 시작 리그의 그 선수와 같으면 Player는 비우고(null) PlayerId만 남긴다
    public sealed class StatLineSave
    {
        public int PlayerId { get; set; }
        public PlayerSave? Player { get; set; }
        public int TeamId { get; set; }
        public int[] Totals { get; set; } = Array.Empty<int>();   // PlayerSeasonLine.Totals 순서
        public int[]? Extras { get; set; }                          // PlayerSeasonLine.Extras 순서 (예전 세이브는 없다)
    }

    public sealed class ConditionSave
    {
        public int PlayerId { get; set; }
        public int Condition { get; set; }
        public int Stamina { get; set; }
    }

    public sealed class IdCountSave
    {
        public int Id { get; set; }
        public int Count { get; set; }
    }

    public sealed class TrainingAccSave
    {
        public int PlayerId { get; set; }
        public int[] Values { get; set; } = Array.Empty<int>();
    }

    public sealed class TeamTrainingSave
    {
        public int TeamId { get; set; }
        public TrainingFocus Focus { get; set; }
        public TrainingIntensity Intensity { get; set; }
    }

    public sealed class PlayerTrainingSave
    {
        public int PlayerId { get; set; }
        public TrainingFocus Focus { get; set; }
    }

    public sealed class RatingGainSave
    {
        public Model.RatingId Id { get; set; }
        public int ExpUnits { get; set; }
        public int Points { get; set; }
    }
}
