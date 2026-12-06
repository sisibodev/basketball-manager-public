using System;
using System.Collections.Generic;

namespace Basketball.Sim.Game
{
    // 작전 카드 (브리프 5.4). 설계 표와 측정 결과는 Docs/tactic-cards.md.
    // 카드 추가는 enum + TacticCatalog 항목(+ 필요하면 상성) 추가로 끝나고, 새 종류의 효과가 필요할 때만 TacticModifiers에 필드를 늘린다
    public enum TacticCardId
    {
        ThreePointFocus,   // 공격
        RunAndGun,         // 공격
        AceIsolation,      // 공격
        ZoneDefense,       // 수비
        FullCourtPress,    // 수비
        RotationExpansion, // 운영
        BoxAndOne,         // 수비
        PostUpFocus,       // 공격
        TempoDown,         // 운영
        ReboundFocus,      // 공격
        SwitchDefense,     // 수비
        TwoManGame,        // 공격 (세이브가 번호로 저장하므로 끝에 더한다)
    }

    // 카드 효과 묶음. 모두 bp 단위(MinutesTargetDelta만 분)이며 여러 장이면 더한다.
    // 한 팀에 적용되는 최종 효과 = 자기 카드의 Self + 상대 카드의 Opponent + 상성 보너스
    public readonly struct TacticModifiers
    {
        public TacticModifiers(
            int paceBp = 0,
            int threeRateBp = 0,
            int rimRateBp = 0,
            int turnoverBp = 0,
            int fastBreakBp = 0,
            int staminaDrainBp = 0,
            int offRebBp = 0,
            int rimMakeBp = 0,
            int threeMakeBp = 0,
            int assistedBp = 0,
            int aceUsageBp = 0,
            int foulRateBp = 0,
            int minutesTargetDelta = 0,
            int duoUsageBp = 0)
        {
            PaceBp = paceBp;
            ThreeRateBp = threeRateBp;
            RimRateBp = rimRateBp;
            TurnoverBp = turnoverBp;
            FastBreakBp = fastBreakBp;
            StaminaDrainBp = staminaDrainBp;
            OffRebBp = offRebBp;
            RimMakeBp = rimMakeBp;
            ThreeMakeBp = threeMakeBp;
            AssistedBp = assistedBp;
            AceUsageBp = aceUsageBp;
            FoulRateBp = foulRateBp;
            MinutesTargetDelta = minutesTargetDelta;
            DuoUsageBp = duoUsageBp;
        }

        public static TacticModifiers None => default;

        public int PaceBp { get; }             // 공격 포제션 소요 시간 배율 변화 (음수 = 빨라짐)
        public int ThreeRateBp { get; }        // 3점 시도 가중치 배율 변화
        public int RimRateBp { get; }          // 골밑 시도 가중치 배율 변화
        public int TurnoverBp { get; }         // 턴오버 확률 배율 변화
        public int FastBreakBp { get; }        // 속공 확률 가산
        public int StaminaDrainBp { get; }     // 체력 소모 배율 변화
        public int OffRebBp { get; }           // 공격 리바운드 확률 가산
        public int RimMakeBp { get; }          // 골밑 슛 성공률 가산
        public int ThreeMakeBp { get; }        // 3점 성공률 가산
        public int AssistedBp { get; }         // 패스를 받아 쏘는 비율 가산
        public int AceUsageBp { get; }         // 코트 위 최고 선수의 공격 점유 배율 변화
        public int FoulRateBp { get; }         // 수비할 때 일반 파울 확률 배율 변화
        public int MinutesTargetDelta { get; } // 주전 5명의 목표 출전 시간 변화 (분)
        public int DuoUsageBp { get; }         // 코트 위 상위 2명의 공격 점유 배율 변화

        public TacticModifiers Plus(TacticModifiers o) => new TacticModifiers(
            PaceBp + o.PaceBp,
            ThreeRateBp + o.ThreeRateBp,
            RimRateBp + o.RimRateBp,
            TurnoverBp + o.TurnoverBp,
            FastBreakBp + o.FastBreakBp,
            StaminaDrainBp + o.StaminaDrainBp,
            OffRebBp + o.OffRebBp,
            RimMakeBp + o.RimMakeBp,
            ThreeMakeBp + o.ThreeMakeBp,
            AssistedBp + o.AssistedBp,
            AceUsageBp + o.AceUsageBp,
            FoulRateBp + o.FoulRateBp,
            MinutesTargetDelta + o.MinutesTargetDelta,
            DuoUsageBp + o.DuoUsageBp);
    }

    public sealed class TacticCard
    {
        public TacticCard(TacticCardId id, string name, string effect, string drawback,
            TacticModifiers self, TacticModifiers opponent = default)
        {
            Id = id;
            Name = name;
            Effect = effect;
            Drawback = drawback;
            Self = self;
            Opponent = opponent;
        }

        public TacticCardId Id { get; }
        public string Name { get; }
        public string Effect { get; }
        public string Drawback { get; }
        public TacticModifiers Self { get; }     // 카드를 쓴 팀에 적용
        public TacticModifiers Opponent { get; } // 상대 팀에 적용 (수비 카드)
    }

    // 상성: Holder 카드를 쓴 팀이 Versus 카드를 쓴 팀을 만났을 때 추가로 적용되는 효과
    public sealed class TacticMatchup
    {
        public TacticMatchup(TacticCardId holder, TacticCardId versus, string description,
            TacticModifiers onHolder, TacticModifiers onOpponent = default)
        {
            Holder = holder;
            Versus = versus;
            Description = description;
            OnHolder = onHolder;
            OnOpponent = onOpponent;
        }

        public TacticCardId Holder { get; }
        public TacticCardId Versus { get; }
        public string Description { get; }
        public TacticModifiers OnHolder { get; }
        public TacticModifiers OnOpponent { get; }
    }

    public static class TacticCatalog
    {
        public static readonly IReadOnlyList<TacticCard> All = Array.AsReadOnly(new[]
        {
            new TacticCard(TacticCardId.ThreePointFocus, "3점 집중", "3점 시도 비율 +, 스페이싱으로 3점 성공률 소폭 +", "골밑 시도 -, 공격 리바운드 -",
                new TacticModifiers(threeRateBp: 3000, threeMakeBp: 120, rimRateBp: -1500, offRebBp: -300)),
            new TacticCard(TacticCardId.RunAndGun, "런 앤 건", "페이스 +, 속공 +, 전환 공격 골밑 성공률 소폭 +", "턴오버 +, 체력 소모 +",
                new TacticModifiers(paceBp: -1200, fastBreakBp: 2000, rimMakeBp: 100, turnoverBp: 300, staminaDrainBp: 2000)),
            new TacticCard(TacticCardId.AceIsolation, "에이스 아이소", "에이스 공격 점유 +", "패스 플레이 -, 체력 소모 +",
                new TacticModifiers(aceUsageBp: 6000, assistedBp: -2000, staminaDrainBp: 1000)),
            new TacticCard(TacticCardId.ZoneDefense, "존 디펜스", "상대 골밑 성공률 -", "상대 3점 시도·성공률 +, 상대 공격 리바운드 +",
                self: TacticModifiers.None,
                opponent: new TacticModifiers(rimMakeBp: -430, threeRateBp: 1200, threeMakeBp: 60, offRebBp: 200)),
            new TacticCard(TacticCardId.FullCourtPress, "풀코트 프레스", "상대 턴오버 +", "파울 +, 체력 소모 +, 경기 템포 +",
                self: new TacticModifiers(staminaDrainBp: 3000, foulRateBp: 3000),
                opponent: new TacticModifiers(turnoverBp: 1900, paceBp: -600)),
            new TacticCard(TacticCardId.RotationExpansion, "로테이션 확대", "체력 소모 -, 벤치 출전 +", "주전 출전 시간 -",
                new TacticModifiers(staminaDrainBp: -2500, minutesTargetDelta: -4)),
            new TacticCard(TacticCardId.BoxAndOne, "박스앤원", "상대 에이스 공격 점유 -, 상대 턴오버 소폭 +", "상대 3점 성공률 +",
                self: TacticModifiers.None,
                opponent: new TacticModifiers(aceUsageBp: -3500, turnoverBp: 500, threeMakeBp: 60)),
            new TacticCard(TacticCardId.PostUpFocus, "포스트업 집중", "골밑 시도 비율 +", "3점 시도 -, 공격 시간 +",
                new TacticModifiers(rimRateBp: 2000, threeRateBp: -1200, paceBp: 600)),
            new TacticCard(TacticCardId.TempoDown, "템포 다운", "턴오버 -, 체력 소모 -", "경기 템포 -, 속공 -",
                new TacticModifiers(paceBp: 1500, turnoverBp: -500, staminaDrainBp: -500, fastBreakBp: -1500)),
            new TacticCard(TacticCardId.ReboundFocus, "리바운드 집중", "공격 리바운드 +", "상대 속공 +, 체력 소모 +",
                self: new TacticModifiers(offRebBp: 200, staminaDrainBp: 500),
                opponent: new TacticModifiers(fastBreakBp: 1500)),
            new TacticCard(TacticCardId.SwitchDefense, "스위치 디펜스", "상대 패스 플레이 -, 상대 턴오버 +", "상대 골밑 성공률 + (미스매치)",
                self: TacticModifiers.None,
                opponent: new TacticModifiers(assistedBp: -1500, turnoverBp: 600, rimMakeBp: 150)),
            new TacticCard(TacticCardId.TwoManGame, "투맨 게임", "상위 2명 공격 점유 +, 패스 플레이 +", "나머지 3명 공격 기회 -, 턴오버 +",
                new TacticModifiers(duoUsageBp: 2500, assistedBp: 800, turnoverBp: 300)),
        });

        public static readonly IReadOnlyList<TacticMatchup> Matchups = Array.AsReadOnly(new[]
        {
            new TacticMatchup(TacticCardId.ThreePointFocus, TacticCardId.ZoneDefense,
                "3점 집중이 존의 빈 외곽을 공략 (3점 성공률 +)",
                new TacticModifiers(threeMakeBp: 200)),
            new TacticMatchup(TacticCardId.AceIsolation, TacticCardId.ZoneDefense,
                "존이 에이스의 돌파를 막음 (골밑 성공률 -, 턴오버 +)",
                new TacticModifiers(rimMakeBp: -240, turnoverBp: 640)),
            new TacticMatchup(TacticCardId.AceIsolation, TacticCardId.FullCourtPress,
                "프레스가 공을 오래 쥔 에이스를 더블팀 (턴오버 +)",
                new TacticModifiers(turnoverBp: 1200)),
            new TacticMatchup(TacticCardId.RunAndGun, TacticCardId.FullCourtPress,
                "빠른 전환으로 프레스를 깨뜨림 (턴오버 -, 속공 +)",
                new TacticModifiers(turnoverBp: -1700, fastBreakBp: 1500)),
            new TacticMatchup(TacticCardId.RunAndGun, TacticCardId.ZoneDefense,
                "존이 자리 잡기 전에 공격 (골밑 성공률 +)",
                new TacticModifiers(rimMakeBp: 250)),
            new TacticMatchup(TacticCardId.RotationExpansion, TacticCardId.RunAndGun,
                "깊은 로테이션이 상대의 체력전을 버팀 (상대 체력 소모 +)",
                TacticModifiers.None, new TacticModifiers(staminaDrainBp: 1500)),
            new TacticMatchup(TacticCardId.RotationExpansion, TacticCardId.FullCourtPress,
                "깊은 로테이션이 프레스를 버팀 (상대 체력 소모 +)",
                TacticModifiers.None, new TacticModifiers(staminaDrainBp: 1500)),
            new TacticMatchup(TacticCardId.AceIsolation, TacticCardId.BoxAndOne,
                "박스앤원이 에이스를 따라붙음 (턴오버 +, 골밑 성공률 -)",
                new TacticModifiers(turnoverBp: 600, rimMakeBp: -200)),
            new TacticMatchup(TacticCardId.ThreePointFocus, TacticCardId.BoxAndOne,
                "박스앤원의 빈 외곽을 공략 (3점 성공률 +)",
                new TacticModifiers(threeMakeBp: 150)),
            new TacticMatchup(TacticCardId.PostUpFocus, TacticCardId.ZoneDefense,
                "존이 골밑을 메움 (골밑 성공률 -)",
                new TacticModifiers(rimMakeBp: -250)),
            new TacticMatchup(TacticCardId.PostUpFocus, TacticCardId.SwitchDefense,
                "스위치로 생긴 미스매치를 포스트에서 공략 (골밑 성공률 +)",
                new TacticModifiers(rimMakeBp: 250)),
            new TacticMatchup(TacticCardId.TempoDown, TacticCardId.RunAndGun,
                "느린 템포로 상대 속공을 끊음 (상대 속공 -)",
                TacticModifiers.None, new TacticModifiers(fastBreakBp: -2500)),
            new TacticMatchup(TacticCardId.TempoDown, TacticCardId.FullCourtPress,
                "공을 오래 끌다 프레스에 걸림 (턴오버 +)",
                new TacticModifiers(turnoverBp: 1000)),
            new TacticMatchup(TacticCardId.ReboundFocus, TacticCardId.ZoneDefense,
                "존은 박스아웃이 약함 (공격 리바운드 +)",
                new TacticModifiers(offRebBp: 300)),
            new TacticMatchup(TacticCardId.TwoManGame, TacticCardId.ZoneDefense,
                "존 사이의 공간을 픽앤롤로 공략 (골밑 성공률 +)",
                new TacticModifiers(rimMakeBp: 150)),
            new TacticMatchup(TacticCardId.TwoManGame, TacticCardId.SwitchDefense,
                "스위치가 픽앤롤을 끊음 (턴오버 +, 골밑 성공률 -)",
                new TacticModifiers(turnoverBp: 600, rimMakeBp: -150)),
        });

        public static TacticCard Get(TacticCardId id)
        {
            foreach (TacticCard card in All)
            {
                if (card.Id == id) return card;
            }
            throw new ArgumentOutOfRangeException(nameof(id), id, "unknown tactic card");
        }

        // 한 팀에 적용되는 최종 효과: 자기 카드 Self + 상대 카드 Opponent + 양쪽 상성
        public static TacticModifiers Effective(IReadOnlyList<TacticCardId> mine, IReadOnlyList<TacticCardId> theirs)
        {
            TacticModifiers sum = TacticModifiers.None;
            foreach (TacticCardId id in mine) sum = sum.Plus(Get(id).Self);
            foreach (TacticCardId id in theirs) sum = sum.Plus(Get(id).Opponent);
            foreach (TacticMatchup m in Matchups)
            {
                if (Contains(mine, m.Holder) && Contains(theirs, m.Versus)) sum = sum.Plus(m.OnHolder);
                if (Contains(theirs, m.Holder) && Contains(mine, m.Versus)) sum = sum.Plus(m.OnOpponent);
            }
            return sum;
        }

        private static bool Contains(IReadOnlyList<TacticCardId> cards, TacticCardId id)
        {
            foreach (TacticCardId c in cards)
            {
                if (c == id) return true;
            }
            return false;
        }
    }

    // 경기 전 카드 선택: 전반(1·2쿼터)용 1장과 후반(3·4쿼터)용 1장. 연장은 후반 카드를 그대로 쓴다.
    // 경기 중 1회 쓰는 카드는 GameSession.PlayLiveCard로 따로 낸다
    public sealed class TacticPlan
    {
        public const int Halves = 2;
        public const int MaxCardsPerHalf = 1;

        private readonly TacticCardId[][] _halves;
        private readonly TacticModifiers[] _modifiers;

        private TacticPlan(IReadOnlyList<TacticCardId> firstHalf, IReadOnlyList<TacticCardId> secondHalf)
        {
            _halves = new[] { Copy(firstHalf), Copy(secondHalf) };
            _modifiers = new TacticModifiers[Halves];
            for (int h = 0; h < Halves; h++)
            {
                Validate(h, _halves[h]);
                _modifiers[h] = Sum(_halves[h]);
            }
        }

        public static TacticPlan None { get; } = WholeGame();

        // 전·후반 같은 카드
        public static TacticPlan WholeGame(params TacticCardId[] cards)
        {
            TacticCardId[] c = cards ?? Array.Empty<TacticCardId>();
            return new TacticPlan(c, c);
        }

        public static TacticPlan ByHalf(IReadOnlyList<TacticCardId> firstHalf, IReadOnlyList<TacticCardId> secondHalf) =>
            new TacticPlan(firstHalf ?? Array.Empty<TacticCardId>(), secondHalf ?? Array.Empty<TacticCardId>());

        // 0 = 전반(1·2쿼터), 1 = 후반(3·4쿼터와 연장)
        public static int HalfOf(int period) => period <= 2 ? 0 : 1;

        public IReadOnlyList<TacticCardId> CardsFor(int period) => _halves[HalfOf(period)];

        // 이 계획 카드들의 자기 팀 효과 합 (상대 카드·상성 제외. 경기 중 최종 효과는 TacticCatalog.Effective)
        public TacticModifiers ModifiersFor(int period) => _modifiers[HalfOf(period)];

        public bool Contains(int period, TacticCardId card) => Array.IndexOf(_halves[HalfOf(period)], card) >= 0;

        internal static TacticModifiers Sum(IReadOnlyList<TacticCardId> cards)
        {
            TacticModifiers sum = TacticModifiers.None;
            foreach (TacticCardId id in cards) sum = sum.Plus(TacticCatalog.Get(id).Self);
            return sum;
        }

        private static TacticCardId[] Copy(IReadOnlyList<TacticCardId> cards)
        {
            var copy = new TacticCardId[cards.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = cards[i];
            return copy;
        }

        private static void Validate(int half, TacticCardId[] cards)
        {
            string label = half == 0 ? "first half" : "second half";
            if (cards.Length > MaxCardsPerHalf)
            {
                throw new ArgumentException($"{label}: at most {MaxCardsPerHalf} cards");
            }
            var seen = new HashSet<TacticCardId>();
            foreach (TacticCardId id in cards)
            {
                TacticCatalog.Get(id);
                if (!seen.Add(id)) throw new ArgumentException($"{label}: duplicate card {id}");
            }
        }
    }
}
