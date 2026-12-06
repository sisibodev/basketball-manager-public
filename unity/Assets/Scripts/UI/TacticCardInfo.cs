using System.Collections.Generic;
using Basketball.Sim.Game;

namespace Basketball.Unity.UI
{
    public enum CardKind
    {
        Offense,
        Defense,
        Operation,
    }

    // 작전 카드 화면용 설명: 분류, 단독 승률 변화(실측), 상성. 이름·효과 문구는 시뮬의 TacticCatalog를 쓴다.
    // 승률 숫자는 Docs/tactic-cards.md 측정값 (4000경기) — 카드 수치를 바꾸면 같이 고친다
    public sealed class TacticCardInfo
    {
        private static readonly TacticCardId[] None = new TacticCardId[0];

        private TacticCardInfo(TacticCardId id, CardKind kind, string delta, TacticCardId[] strongAgainst, TacticCardId[] weakAgainst, string strongNote)
        {
            Id = id;
            Kind = kind;
            Delta = delta;
            StrongAgainst = strongAgainst;
            WeakAgainst = weakAgainst;
            StrongNote = strongNote;
        }

        public TacticCardId Id { get; }
        public CardKind Kind { get; }
        public string Delta { get; }                           // "+1.2" / "−1.7" (%p)
        public IReadOnlyList<TacticCardId> StrongAgainst { get; }
        public IReadOnlyList<TacticCardId> WeakAgainst { get; }
        public string StrongNote { get; }                      // 상성 말고 잘 맞는 경우 (예: 카드 없는 상대)

        public bool IsPositive => Delta.StartsWith("+");

        // 화면 순서: 공격 → 수비 → 운영
        public static readonly IReadOnlyList<TacticCardInfo> All = new[]
        {
            Make(TacticCardId.ThreePointFocus, CardKind.Offense, "−1.7", new[] { TacticCardId.ZoneDefense, TacticCardId.BoxAndOne }, None),
            Make(TacticCardId.RunAndGun, CardKind.Offense, "+1.2", new[] { TacticCardId.FullCourtPress, TacticCardId.ZoneDefense }, new[] { TacticCardId.TempoDown }),
            Make(TacticCardId.AceIsolation, CardKind.Offense, "−0.8", None,
                new[] { TacticCardId.ZoneDefense, TacticCardId.FullCourtPress, TacticCardId.BoxAndOne }, "카드 없는 상대"),
            Make(TacticCardId.TwoManGame, CardKind.Offense, "−1.0", new[] { TacticCardId.ZoneDefense }, new[] { TacticCardId.SwitchDefense }),
            Make(TacticCardId.PostUpFocus, CardKind.Offense, "+0.9", new[] { TacticCardId.SwitchDefense }, new[] { TacticCardId.ZoneDefense }),
            Make(TacticCardId.ReboundFocus, CardKind.Offense, "+1.4", new[] { TacticCardId.ZoneDefense }, None),
            Make(TacticCardId.ZoneDefense, CardKind.Defense, "+2.2", new[] { TacticCardId.AceIsolation, TacticCardId.PostUpFocus },
                new[] { TacticCardId.ThreePointFocus, TacticCardId.RunAndGun, TacticCardId.ReboundFocus, TacticCardId.TwoManGame }),
            Make(TacticCardId.FullCourtPress, CardKind.Defense, "+1.0", new[] { TacticCardId.AceIsolation, TacticCardId.TempoDown }, new[] { TacticCardId.RunAndGun }),
            Make(TacticCardId.BoxAndOne, CardKind.Defense, "+1.6", new[] { TacticCardId.AceIsolation }, new[] { TacticCardId.ThreePointFocus }),
            Make(TacticCardId.SwitchDefense, CardKind.Defense, "+1.4", new[] { TacticCardId.TwoManGame }, new[] { TacticCardId.PostUpFocus }, "패스 위주 상대"),
            Make(TacticCardId.TempoDown, CardKind.Operation, "+1.1", new[] { TacticCardId.RunAndGun }, new[] { TacticCardId.FullCourtPress }),
            Make(TacticCardId.RotationExpansion, CardKind.Operation, "+1.0", new[] { TacticCardId.RunAndGun, TacticCardId.FullCourtPress }, None,
                "피로가 쌓인 시기"),
        };

        public static TacticCardInfo Get(TacticCardId id)
        {
            foreach (TacticCardInfo info in All)
            {
                if (info.Id == id) return info;
            }
            throw new KeyNotFoundException($"no card info for {id}");
        }

        public static string KindLabel(CardKind k) => k == CardKind.Offense ? "공격" : k == CardKind.Defense ? "수비" : "운영";

        private static TacticCardInfo Make(TacticCardId id, CardKind kind, string delta, TacticCardId[] strong, TacticCardId[] weak, string note = null) =>
            new TacticCardInfo(id, kind, delta, strong, weak, note);
    }
}
