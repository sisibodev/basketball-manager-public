using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;

namespace Basketball.Sim.PlayerMode
{
    // 육성 모드 선수의 플레이 스타일. 강점 능력치는 +12, 약점은 -12 (Archetypes.StrengthBonus)
    public enum PlayerBuild
    {
        AllAround,  // 고른 능력치
        Shooter,    // 3점·미드레인지·자유투
        Slasher,    // 골밑 마무리·스피드·점프
        Playmaker,  // 패스·드리블·IQ
        Lockdown,   // 외곽 수비·스틸·골밑 수비
        Rebounder,  // 공격·수비 리바운드·힘
    }

    public sealed class MyPlayerSpec
    {
        // 포인트 분배로 만든다: 모든 능력치가 같은 기본치(BaseRating)에서 능력치마다 0~MaxPointsPerRating, 합계 StartPoints 이하를 더한다 (빌드 없음)
        public MyPlayerSpec(string firstName, string lastName, Position position, IReadOnlyList<int> points, int? heightCm = null)
            : this(firstName, lastName, position, PlayerBuild.AllAround, heightCm)
        {
            Points = PlayerCareer.ValidatePoints(points, nameof(points));
        }

        // 옛 방식: 플레이 스타일(빌드)로 강점·약점을 정한다
        public MyPlayerSpec(string firstName, string lastName, Position position, PlayerBuild build, int? heightCm = null)
        {
            if (string.IsNullOrWhiteSpace(lastName)) throw new ArgumentException("last name is required", nameof(lastName));
            if (heightCm.HasValue && (heightCm < PlayerCareer.MinHeightCm || heightCm > PlayerCareer.MaxHeightCm))
            {
                throw new ArgumentOutOfRangeException(nameof(heightCm), heightCm, $"must be {PlayerCareer.MinHeightCm}-{PlayerCareer.MaxHeightCm}");
            }
            FirstName = firstName ?? string.Empty;
            LastName = lastName;
            Position = position;
            Build = build;
            HeightCm = heightCm;
        }

        public string FirstName { get; }
        public string LastName { get; }
        public Position Position { get; }
        public PlayerBuild Build { get; }
        public int? HeightCm { get; }   // null = 포지션 평균 키
        public IReadOnlyList<int>? Points { get; }   // 능력치별 분배 포인트 (RatingId 순서). null = 빌드 방식
        public IReadOnlyList<SkillId> StartSkills { get; set; } = Array.Empty<SkillId>();   // 만들 때 고른 스킬 (3개까지. 비면 나중에 무료로 고른다)
    }

    // 리그에 들어간 결과: 지명 순번과 소속 팀
    public readonly struct PlayerEntry
    {
        public PlayerEntry(Player player, int teamId, int pickNumber, int round)
        {
            Player = player;
            TeamId = teamId;
            PickNumber = pickNumber;
            Round = round;
        }

        public Player Player { get; }
        public int TeamId { get; }
        public int PickNumber { get; }   // 전체 순번 (1부터)
        public int Round { get; }
    }

    // 육성 모드: 내 선수를 만들어 리그에 넣고, 은퇴를 정한다
    public static class PlayerCareer
    {
        public const int StartAge = 19;
        public const int MinHeightCm = 180;
        public const int MaxHeightCm = 220;
        public static int PositionHeightCm(Position position) => Generation.Archetypes.HeightMean(position);
        public const int StartOvr = 62;            // 빌드·포지션과 상관없이 19세 OVR 62 (±1): 능력치 보정을 찾아 맞춘다
        public const int BaseRating = 50;          // 포인트 분배 방식: 포지션·체형과 상관없이 모든 능력치가 이 값에서 시작 (화면 종합 50). 포인트를 몰아 쓰면 화면 종합 72~80, 고르게 쓰면 약 62
        public const int StartPoints = 150;        // 처음에 나눠 줄 포인트 (1포인트 = 능력치 +1)
        public const int MaxPointsPerRating = 20;  // 한 능력치에 넣을 수 있는 최대 포인트
        public const int PotentialHeadroom = 22;   // 잠재력 = 처음 OVR + 22 (AI의 선수 가치 판단용. 내 선수 성장은 잠재력과 상관없다)
        private const int MinQualityAdjust = -20;
        private const int MaxQualityAdjust = 40;
        public const int DefaultDraftRounds = 2;   // 규정이 없는 리그
        public const int RetireAge = 38;
        public const int GentleRetireAge = 42;     // 규칙 판 34: 하락이 완만해져 AI 스타가 40세 안팎까지 뛰므로 내 선수 상한도 올린다 (확률 은퇴는 쓰지 않는다)
        public const int DeclineRetireAge = 34;    // 이 나이부터 OVR이 RetireOvr 아래로 떨어지면 은퇴
        public const int RetireOvr = 55;

        private static readonly Dictionary<PlayerBuild, (RatingId[] strong, RatingId[] weak)> Builds =
            new Dictionary<PlayerBuild, (RatingId[], RatingId[])>
            {
                [PlayerBuild.AllAround] = (Array.Empty<RatingId>(), Array.Empty<RatingId>()),
                [PlayerBuild.Shooter] = (new[] { RatingId.Three, RatingId.MidRange, RatingId.FreeThrow }, new[] { RatingId.Strength, RatingId.InsideD }),
                [PlayerBuild.Slasher] = (new[] { RatingId.Inside, RatingId.Speed, RatingId.Jump }, new[] { RatingId.Three, RatingId.FreeThrow }),
                [PlayerBuild.Playmaker] = (new[] { RatingId.Pass, RatingId.Dribble, RatingId.IQ }, new[] { RatingId.Block, RatingId.Strength }),
                [PlayerBuild.Lockdown] = (new[] { RatingId.PerimeterD, RatingId.Steal, RatingId.InsideD }, new[] { RatingId.Three, RatingId.MidRange }),
                [PlayerBuild.Rebounder] = (new[] { RatingId.OffReb, RatingId.DefReb, RatingId.Strength }, new[] { RatingId.Speed, RatingId.Three }),
            };

        public static IReadOnlyList<RatingId> StrengthsOf(PlayerBuild build) => Builds[build].strong;
        public static IReadOnlyList<RatingId> WeaknessesOf(PlayerBuild build) => Builds[build].weak;

        // 미리보기: 리그에 넣지 않고 같은 seed로 만든 선수 (Id 0). Enter와 같은 능력치가 나온다
        public static Player Preview(MyPlayerSpec spec, ulong seed) => Build(spec, seed, 0);

        private const ulong BuildSalt = 1;
        private const ulong TeamSalt = 2;

        // 시즌을 만들기 전에 부른다 (시즌 시작 리그에 내 선수가 들어 있어야 저장·불러오기가 같은 상태가 된다).
        // 드래프트 순번(1 ~ 라운드 수 × 팀 수)과 지명 팀을 seed로 무작위로 정하고, 순번에 맞는 신인 계약을 준다
        // (1라운드 루키 스케일 안이면 루키 계약 + 팀 옵션, 아니면 최저 연봉). 로스터가 꽉 차 있으면 가장 약한 선수를 방출한다
        public static PlayerEntry Enter(League league, MyPlayerSpec spec, ulong seed)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            Player me = Build(spec, seed, league.AllocatePlayerId()).WithSkills(spec.StartSkills.Distinct().Take(SkillCatalog.StartCount).ToList());

            LeagueRules? r = league.Rules;
            int teams = league.Teams.Count;
            int rounds = r?.DraftRounds ?? DefaultDraftRounds;
            Rng draw = Rng.Derive(seed, TeamSalt);
            int pick = 1 + draw.NextInt(rounds * teams);
            int round = 1 + (pick - 1) / teams;
            Team team = league.Teams[draw.NextInt(teams)];

            if (r != null && team.Roster.Count >= r.MaxRoster)
            {
                Player cut = team.Roster.OrderBy(p => p.Ovr).ThenBy(p => p.Id).First();
                RosterCuts.Waive(league, team, cut.Id, new List<string>());
            }
            team.Add(me);
            if (r != null)
            {
                Contract contract = round == 1 && pick <= r.RookieScale.Count
                    ? Contract.WithRaises(r.RookieScale[pick - 1], r.RookieYears, r.RookieRaiseBp, ContractKind.Rookie, ContractOption.Team)
                    : Contract.WithRaises(CapMath.MinSalary(r, 0), r.SecondRoundYears, 0, ContractKind.Minimum);
                league.Contracts.Set(me.Id, contract, 0);
            }
            return new PlayerEntry(me, team.Id, pick, round);
        }

        // 오프시즌 성장·노화 뒤에 본다
        public static bool ShouldRetire(Player p, bool gentleAging = false) =>
            p.Age >= (gentleAging ? GentleRetireAge : RetireAge) || (p.Age >= DeclineRetireAge && p.Ovr < RetireOvr);

        // 분배 포인트 검사: 능력치 수만큼, 각 0~MaxPointsPerRating, 합계 StartPoints 이하
        public static int[] ValidatePoints(IReadOnlyList<int> points, string paramName)
        {
            if (points == null) throw new ArgumentNullException(paramName);
            if (points.Count != RatingIds.Count) throw new ArgumentException($"needs {RatingIds.Count} values, got {points.Count}", paramName);
            if (points.Any(p => p < 0 || p > MaxPointsPerRating)) throw new ArgumentOutOfRangeException(paramName, $"each must be 0-{MaxPointsPerRating}");
            int total = points.Sum();
            if (total > StartPoints) throw new ArgumentOutOfRangeException(paramName, total, $"total must be <= {StartPoints}");
            return points.ToArray();
        }

        // 분배 전 기본 능력치 (포인트를 0으로 둔 선수). 화면 미리보기에 쓴다
        public static Player Base(Position position, int? heightCm, ulong seed) =>
            Preview(new MyPlayerSpec("", "-", position, new int[RatingIds.Count], heightCm), seed);

        // 분배 방식: 이름·키 등은 같은 seed로 만든 선수에서 가져오고, 능력치는 모두 BaseRating + 내가 넣은 포인트.
        // 빌드 방식: 같은 seed로 능력치 보정만 바꿔 가며 만들어 OVR이 StartOvr에 가장 가까운 선수를 고른다 (무작위 값은 보정과 상관없이 같다)
        private static Player Build(MyPlayerSpec spec, ulong seed, int id)
        {
            if (spec.Points != null)
            {
                Player made = Create(spec, seed, id, 0);
                var values = new int[RatingIds.Count];
                for (int i = 0; i < values.Length; i++) values[i] = Math.Min(RatingIds.Max, BaseRating + spec.Points[i]);
                var ratings = new Ratings(values);
                return made.Developed(made.Age, ratings, Math.Min(RatingIds.Max, Ovr.At(ratings, made.Primary) + PotentialHeadroom));
            }
            Player best = Create(spec, seed, id, MinQualityAdjust);
            for (int adjust = MinQualityAdjust + 1; adjust <= MaxQualityAdjust && best.Ovr < StartOvr; adjust++)
            {
                Player next = Create(spec, seed, id, adjust);
                if (Math.Abs(next.Ovr - StartOvr) < Math.Abs(best.Ovr - StartOvr)) best = next;
                else if (next.Ovr > StartOvr) break;
            }
            return best.Developed(best.Age, best.Ratings, Math.Min(RatingIds.Max, best.Ovr + PotentialHeadroom));
        }

        private static Player Create(MyPlayerSpec spec, ulong seed, int id, int qualityAdjust)
        {
            var (strong, weak) = Builds[spec.Build];
            return PlayerFactory.Create(Rng.Derive(seed, BuildSalt), id, spec.FirstName, spec.LastName, spec.Position, null,
                PlayerTier.Bench, StartAge, spec.HeightCm, strong, weak, qualityAdjust);
        }
    }
}
