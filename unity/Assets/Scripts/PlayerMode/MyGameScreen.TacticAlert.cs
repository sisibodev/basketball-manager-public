using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 작전 변경 카드 (디자인 P17TacticPopup): 코트를 보는 동안 작전이 바뀌면 작전 안내 카드로 3초 보여 준다 (작전 타임은 선수들이 벤치에 앉은 뒤, 쿼터 작전은 새 쿼터 대형에서).
    // 카드가 떠 있는 동안은 (이유와 상관없이) 경기가 멈춘다. 누르면 바로 닫는다. 안 바뀌었으면 없다.
    // 보지 않는 동안(벤치 진행·장면 사이) 바뀐 작전은 카드를 띄우지 않고 코트 위 작전 칩에 "새 작전" 표시만 붙인다 (디자인 P27TacticChips·P27MyScenes)
    public sealed partial class MyGameScreen
    {
        public const float TacticAlertSeconds = 3f;
        private const string NoCard = "기본 작전";

        private bool _wasWatching;
        private int _checkedIndex = -1;      // 이 기록(타임라인 프레임)까지의 작전 변경은 이미 알렸다 (-1 = 경기 시작 시각까지)
        private int _checkedFrame = -1;
        private float _tacticAlertUntil = -1f;

        private const float PopupW = 400f, PopupHeadH = 46f, PopupTop = 56f;   // 코트 위 양쪽 작전 칩 바로 아래 (칩·장면 표시를 가리지 않게)
        private const float PopupTopBelowBanner = PopupTop;

        // ── 코트 위 양쪽의 팀 작전 칩 (확정 시안 D01-08 "작전 · 리바운드 집중 ▾"): 내 팀 왼쪽, 상대 오른쪽. 누르면 작전 카드를 펼치고 다시 누르면 접는다 ──

        public const float ChipTop = 12f, ChipH = 34f, ChipEdge = 12f;   // 코트 칸 위 · 양옆 끝에서 12
        public const float FreshSeconds = 10f;                           // 보지 않는 동안 바뀐 작전의 "새 작전" 표시를 두는 실제 시간
        private readonly bool[] _chipOpen = new bool[2];
        private readonly float[] _freshUntil = { -1f, -1f };
        private int _chipIndex = -1;
        private readonly string[] _chipNames = new string[2];
        private readonly List<TacticCardId>[] _chipCards = { new List<TacticCardId>(), new List<TacticCardId>() };

        public bool ChipOpen(int side) => _chipOpen[side];
        public bool ChipFresh(int side) => _realSeconds < _freshUntil[side];
        public string ChipName(int side) => ChipCards()[side];

        public void ToggleTacticChip(int side)
        {
            _chipOpen[side] = !_chipOpen[side];
            _freshUntil[side] = -1f;   // 열어 봤으면 새 작전 표시는 끝
            Refresh(force: true);
        }

        // 지금 화면에 보인 기록까지 켜진 두 팀 작전 (기록이 바뀔 때만 다시 계산한다)
        private string[] ChipCards()
        {
            int now = View.FrameIndex;
            // 넘기는 동안(Skip)은 갱신하지 않는다: 보지 않는 동안 바뀐 작전은 코트로 돌아올 때 한 번에 바뀌고 "새 작전"이 붙는다 (버튼 층도 그동안 다시 만들지 않는다)
            if (now == _chipIndex || (Mode == MyGameView.Skip && _chipIndex >= 0)) return _chipNames;
            bool same = _chipIndex >= 0 && !TacticsMayChange(_timeline, _chipIndex, now);
            _chipIndex = now;
            if (same) return _chipNames;   // 사이에 작전 기록도 쿼터 변화도 없으면 켜진 카드가 같다 (처음부터 다시 세지 않는다)
            for (int side = 0; side < 2; side++)
            {
                _chipCards[side] = CardsThrough(_timeline, side, now);
                _chipNames[side] = CardNames(_chipCards[side]);
            }
            return _chipNames;
        }

        private void TacticChips(Theme t)
        {
            ChipCards();
            foreach (int side in new[] { _mySide, 1 - _mySide })
            {
                bool left = side == _mySide, open = _chipOpen[side];
                // 흰 바탕(어두운 테마는 작은 칸 색) + 강조색 테두리 2, 모서리 8. 어느 팀 작전인지 앞에 작은 팀 마크
                Image chip = Ui.Rect(_controls, $"TacticChip {side}", 0f, CourtY + ChipTop, 10f, ChipH, Kit.Light(t) ? Color.white : t.Panel2, 8);
                Ui.Border(chip, open ? t.Me : t.Accent, 2f);
                Transform c = chip.transform;
                Kit.Mark(c, "Badge", Result.Box(side).Team.Identity, 7f, (ChipH - 22f) / 2f, 22f);
                string label = $"작전 · {_chipNames[side]}";
                float nameW = Mathf.Ceil(Kit.TextWidth(label, 15, FontStyle.Bold));
                Ui.Label(c, "Name", label, 36f, 0f, nameW + 4f, ChipH, 15, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                float x = 36f + nameW + 8f;
                if (ChipFresh(side))
                {
                    Image tag = Ui.Rect(c, "Fresh", x, 7f, 62f, 20f, t.Me, 5);
                    Ui.Label(tag.transform, "Text", "새 작전", 0f, 0f, 62f, 20f, 13, t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
                    x += 70f;
                }
                Ui.Label(c, "Caret", open ? "▴" : "▾", x, 0f, 14f, ChipH, 14, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                float w = x + 28f;
                float px = left ? CourtX + ChipEdge : CourtX + CourtW - ChipEdge - w;
                chip.rectTransform.sizeDelta = new Vector2(w, ChipH);
                chip.rectTransform.anchoredPosition = new Vector2(px, -(CourtY + ChipTop));
                int s = side;
                chip.gameObject.AddComponent<Button>().onClick.AddListener(() => ToggleTacticChip(s));
                if (open) ChipCard(t, side, left ? px : px + w - PopupW);
            }
        }

        // 펼친 칩 아래 작전 카드 (작전이 없으면 이름만)
        private void ChipCard(Theme t, int side, float x)
        {
            float y = CourtY + PopupTop;
            List<TacticCardId> cards = _chipCards[side];
            Ui.Rect(_controls, $"ChipHead {side}", x, y, PopupW, PopupHeadH + t.Radius, t.Side, t.Radius);
            Kit.Mark(_controls, $"ChipBadge {side}", Result.Box(side).Team.Identity, x + 12f, y + 7f, 32f);
            Ui.Label(_controls, $"ChipTeam {side}", Result.Box(side).Team.Identity.KoreanName, x + 54f, y, 220f, PopupHeadH, 16, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(_controls, $"ChipWhy {side}", cards.Count == 0 ? NoCard : "작전 카드", x + PopupW - 160f, y, 146f, PopupHeadH, 13, t.Me, TextAnchor.MiddleRight, FontStyle.Bold);
            if (cards.Count > 0) TacticBookPage.Card(_controls, t, TacticBookPage.EntryOf(cards[cards.Count - 1]), x, y + PopupHeadH, PopupW, false);
        }
        public const string BenchGap = "벤치에 있는 동안", SceneGap = "장면 사이에";

        // 뜰 카드 한 장: 어느 쪽이, 무엇으로, 왜
        public readonly struct TacticPopup
        {
            public TacticPopup(int side, TacticCardId card, string why)
            {
                Side = side;
                Card = card;
                Why = why;
            }

            public int Side { get; }
            public TacticCardId Card { get; }
            public string Why { get; }
        }

        private int _tacticAlertId;
        private List<TacticPopup> _popups = new List<TacticPopup>();

        public IReadOnlyList<TacticPopup> TacticPopups => _popups;
        public string TacticAlertText { get; private set; }
        public bool TacticAlertShown => _popups.Count > 0 && Mode == MyGameView.Court && _realSeconds < _tacticAlertUntil;

        public const string TimeoutWhy = "작전 타임";

        // 작전 카드가 떠 있는 동안은 경기를 멈춘다 (작전 타임·쿼터 시작·경기 중 변경·벤치에서 돌아옴 모두)
        public bool AlertPause => TacticAlertShown;

        private void WatchTacticChange()
        {
            if (Replaying) return;   // 지나간 장면을 다시 보는 동안은 이미 지나간 작전 변화를 다시 알리지 않는다 (MyGameScreen.Rewatch.cs)
            bool watching = Mode == MyGameView.Court;
            bool back = watching && !_wasWatching;
            if (watching && View.TacticCardsWaiting) return;   // 좌표 재생: 작전 타임은 선수들이 벤치에 닿은 뒤, 쿼터 작전은 새 쿼터 대형에서 띄운다
            _wasWatching = watching;
            if (!watching || (!back && View.FrameIndex == _checkedFrame)) return;
            _checkedFrame = View.FrameIndex;
            // 화면에 보인 기록까지로 판단한다 (좌표 재생은 슛 장면을 길게 보여 시계가 같은 시각의 작전 타임 기록보다 먼저 닿는다)
            if (_checkedIndex < 0) _checkedIndex = _timeline.IndexAt(0);
            int now = View.FrameIndex;
            if (!TacticsMayChange(_timeline, _checkedIndex, now))
            {
                _checkedIndex = now;   // 작전이 바뀔 수 없는 구간: 글 · 카드를 만들어 비교하지 않는다 (결과는 늘 "변화 없음")
                return;
            }
            string text = TacticChangeTextBetween(_timeline, _mySide, _checkedIndex, now);
            List<TacticPopup> popups = PopupsBetween(_timeline, _mySide, _checkedIndex, now, !back ? null : HighlightsOnly ? SceneGap : BenchGap);
            _checkedIndex = now;
            if (text == null || popups.Count == 0) return;
            if (back)
            {
                // 보지 않는 동안(벤치 진행·장면 사이) 바뀐 작전은 카드를 띄우지 않고 위 칩에 "새 작전"만 붙인다 (디자인 P27MyScenes)
                foreach (TacticPopup p in popups) _freshUntil[p.Side] = _realSeconds + FreshSeconds;
                return;
            }
            TacticAlertText = text;
            _popups = popups;
            _tacticAlertId++;
            _tacticAlertUntil = _realSeconds + TacticAlertSeconds;
        }

        public void DismissTacticAlert()
        {
            _tacticAlertUntil = -1f;
            Refresh(force: true);
        }

        // 두 시각 사이에 작전이 바뀐 팀의 새 카드. 우리 팀이 먼저 (왼쪽). gap: 코트를 안 보던 구간이면 그 이유 글 (null = 지금 바뀌었다)
        public static List<TacticPopup> PopupsFor(ReplayTimeline timeline, int mySide, int fromDs, int toDs, string gap) =>
            PopupsBetween(timeline, mySide, timeline.IndexAt(fromDs), timeline.IndexAt(toDs), gap);

        // 두 기록(타임라인 프레임 번호) 사이에 작전이 바뀐 팀의 새 카드
        public static List<TacticPopup> PopupsBetween(ReplayTimeline timeline, int mySide, int fromIndex, int toIndex, string gap)
        {
            var popups = new List<TacticPopup>();
            foreach (int side in new[] { mySide, 1 - mySide })
            {
                List<TacticCardId> before = CardsThrough(timeline, side, fromIndex), after = CardsThrough(timeline, side, toIndex);
                if (after.Count == 0 || before.SequenceEqual(after)) continue;
                popups.Add(new TacticPopup(side, after[after.Count - 1], gap ?? WhyChanged(timeline, side, fromIndex, toIndex)));
            }
            return popups;
        }

        private static string WhyChanged(ReplayTimeline timeline, int side, int fromIndex, int toIndex)
        {
            string why = "쿼터 시작 작전";
            for (int i = fromIndex + 1; i <= toIndex && i < timeline.Frames.Count; i++)
            {
                GameEvent e = timeline.Frames[i].Event;
                if (e.Team != side) continue;
                if (e.Type == GameEventType.Timeout) why = TimeoutWhy;
                else if (e.Type == GameEventType.TacticCard && e.IsLive) why = "경기 중 작전";
            }
            return why;
        }

        // "우리 팀: 3점 집중 → 런 앤 건 · 상대 팀: 존 디펜스 → 풀코트 프레스". 두 시각의 작전이 같으면 null
        public static string TacticChangeText(ReplayTimeline timeline, int mySide, int fromDs, int toDs) =>
            TacticChangeTextBetween(timeline, mySide, timeline.IndexAt(fromDs), timeline.IndexAt(toDs));

        public static string TacticChangeTextBetween(ReplayTimeline timeline, int mySide, int fromIndex, int toIndex)
        {
            var parts = new List<string>();
            AddChange(parts, "우리 팀", timeline, mySide, fromIndex, toIndex);
            AddChange(parts, "상대 팀", timeline, 1 - mySide, fromIndex, toIndex);
            return parts.Count == 0 ? null : string.Join("  ·  ", parts);
        }

        private static void AddChange(List<string> parts, string who, ReplayTimeline timeline, int side, int fromIndex, int toIndex)
        {
            string before = CardNames(CardsThrough(timeline, side, fromIndex)), after = CardNames(CardsThrough(timeline, side, toIndex));
            if (before != after) parts.Add($"{who}: {before} → {after}");
        }

        private static string CardNames(IReadOnlyCollection<TacticCardId> cards) =>
            cards.Count == 0 ? NoCard : string.Join(", ", cards.Select(c => TacticCatalog.Get(c).Name));

        // 두 기록 사이에서 켜진 카드가 달라질 수 있나: CardsThrough는 작전 타임 · 작전 카드 기록과 마지막 기록의 쿼터로만 정해진다.
        // 사이(작은 쪽 다음 ~ 큰 쪽)에 그런 기록이 없고 두 끝의 쿼터가 같으면 두 시점의 카드는 같다
        public static bool TacticsMayChange(ReplayTimeline timeline, int a, int b)
        {
            IReadOnlyList<ReplayFrame> frames = timeline.Frames;
            int last = frames.Count - 1;
            int from = Mathf.Min(a, b), to = Mathf.Min(Mathf.Max(a, b), last);
            if (from < 0) return true;
            if (from > last) return false;
            if (Mathf.Max(1, frames[from].Period) != Mathf.Max(1, frames[to].Period)) return true;
            for (int i = from + 1; i <= to; i++)
            {
                GameEventType type = frames[i].Event.Type;
                if (type == GameEventType.Timeout || type == GameEventType.TacticCard) return true;
            }
            return false;
        }

        // 그 시각에 켜져 있는 카드: 작전 타임 작전(그 쿼터만, 없으면 그 하프의 계획 카드) + 같은 하프의 경기 중 카드 (GameState.ActiveCards와 같은 규칙)
        public static List<TacticCardId> CardsAt(ReplayTimeline timeline, int side, int timeDs) => CardsThrough(timeline, side, timeline.IndexAt(timeDs));

        // 그 기록(타임라인 프레임 번호)까지 켜진 카드
        public static List<TacticCardId> CardsThrough(ReplayTimeline timeline, int side, int lastIndex)
        {
            var plan = new List<TacticCardId>();
            int planHalf = -1, planTime = -1, period = 1, overridePeriod = 0, liveHalf = -1;
            TacticCardId? overrideCard = null, live = null;
            for (int i = 0; i <= lastIndex && i < timeline.Frames.Count; i++)
            {
                ReplayFrame f = timeline.Frames[i];
                period = Mathf.Max(1, f.Period);
                GameEvent e = f.Event;
                if (e.Team != side) continue;
                if (e.Type == GameEventType.Timeout)
                {
                    overrideCard = e.Card;
                    overridePeriod = e.Period;
                }
                else if (e.Type == GameEventType.TacticCard && e.Card.HasValue)
                {
                    if (e.IsLive)
                    {
                        live = e.Card;
                        liveHalf = TacticPlan.HalfOf(e.Period);
                        continue;
                    }
                    if (e.TimeDs != planTime) plan.Clear();
                    planTime = e.TimeDs;
                    planHalf = TacticPlan.HalfOf(e.Period);
                    plan.Add(e.Card.Value);
                }
            }
            int half = TacticPlan.HalfOf(period);
            List<TacticCardId> cards = overrideCard.HasValue && overridePeriod == period ? new List<TacticCardId> { overrideCard.Value }
                : planHalf == half ? new List<TacticCardId>(plan) : new List<TacticCardId>();
            if (live.HasValue && liveHalf == half && !cards.Contains(live.Value)) cards.Add(live.Value);
            return cards;
        }

        // 왼쪽 반코트 = 우리 팀, 오른쪽 반코트 = 상대 팀. 한 장만 떠도 자리로 어느 팀인지 안다
        public static float PopupCenterX(int side, int mySide) => CourtW * (side == mySide ? 0.25f : 0.75f);

        private void TacticAlert(Theme t)
        {
            float h = PopupHeadH + TacticBookPage.CardH;
            Image hit = Ui.Rect(_controls, "TacticAlert", CourtX, CourtY + (HighlightsOnly ? PopupTopBelowBanner : PopupTop), CourtW, h, Color.clear);
            hit.gameObject.AddComponent<Button>().onClick.AddListener(DismissTacticAlert);
            Transform b = hit.transform;
            for (int i = 0; i < _popups.Count; i++)
            {
                TacticPopup p = _popups[i];
                float x = PopupCenterX(p.Side, _mySide) - PopupW / 2f;
                Ui.Rect(b, $"PopupHead {i}", x, 0f, PopupW, PopupHeadH + t.Radius, t.Side, t.Radius);
                Kit.Mark(b, $"PopupBadge {i}", Result.Box(p.Side).Team.Identity, x + 12f, 7f, 32f);
                Ui.Label(b, $"PopupTeam {i}", Result.Box(p.Side).Team.Identity.KoreanName, x + 54f, 0f, 200f, PopupHeadH, 16, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(b, $"PopupWhy {i}", p.Why, x + PopupW - 160f, 0f, 146f, PopupHeadH, 13, t.Me, TextAnchor.MiddleRight, FontStyle.Bold);
                TacticBookPage.Card(b, t, TacticBookPage.EntryOf(p.Card), x, PopupHeadH, PopupW, false);
            }
        }
    }
}
