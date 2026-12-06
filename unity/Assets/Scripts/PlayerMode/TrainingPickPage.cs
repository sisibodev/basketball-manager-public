using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 훈련 고르기 (확정 시안 D01-04): ① 칸 고르기 → ② 훈련 고르기(계통 탭 + 훈련 목록) → ③ 이렇게 오른다(오르는 능력치 게이지 · 오르지 않는 능력치는 이름 + 값 칸).
    // 칸을 고르고 훈련을 누르면 그 칸에 들어간다 (다른 칸은 그 칸을 눌러 바꾼다). "이대로 저장"을 눌러야 내 선수 훈련이 바뀐다 (다음 경기부터)
    public sealed class TrainingPickPage : IPage
    {
        private const float Top = 22f;
        private const float Bottom = 1056f;
        private const float EdgePad = 26f;         // 왼쪽 메뉴가 없을 때 화면 가장자리 여백
        private const float LeftW = 400f;
        private const float RightW = 480f;
        private const float Gap = 18f;
        private const float CardY = Top + 42f;     // 줄 제목(30) + 12
        private const float ButtonH = 60f;
        private const float GearTagW = 58f;
        private const float DrillRowH = 76f;
        private const float RateRowH = 46f;
        private const float TabH = 40f, TabPad = 5f;
        private static readonly Color Clear = new Color(0f, 0f, 0f, 0f);

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;
        private float _left, _midX, _midW, _rightX;
        private readonly TrainingDrill[] _slots = TrainingDrills.DefaultFor(PlayerBuild.AllAround, Position.SF);

        private PlayerCareerSession P => _shell.Player;

        public IReadOnlyList<TrainingDrill> Slots => _slots;
        public int ActiveSlot { get; private set; }
        public TrainingLine Line { get; private set; }

        // 홈의 "훈련 바꾸기": 지금 훈련 3칸을 채운 채로 연다
        public static void Open(Shell shell)
        {
            var page = (TrainingPickPage)shell.PageOf(Page.TrainingPick);
            page.Begin(shell.Player.Drills);
            shell.Navigate(Page.TrainingPick);
        }

        public void Begin(IReadOnlyList<TrainingDrill> current)
        {
            for (int i = 0; i < _slots.Length; i++) _slots[i] = current[i];
            ActiveSlot = 0;
            Line = TrainingDrills.Get(_slots[0]).Line;
        }

        public void PickSlot(int slot)
        {
            ActiveSlot = slot;
            Line = TrainingDrills.Get(_slots[slot]).Line;
            _shell.Rebuild();
        }

        public void PickLine(TrainingLine line)
        {
            UiSound.MarkSelect();
            if (line == Line) return;
            Line = line;
            _shell.Rebuild();
        }

        // 고른 칸에 훈련을 넣는다. 칸은 그대로 (다음 칸으로 넘어가지 않는다). 이미 넣은 훈련은 다시 넣을 수 없다
        public void Place(TrainingDrill drill)
        {
            if (_slots.Contains(drill)) return;
            _slots[ActiveSlot] = drill;
            _shell.Rebuild();
        }

        // 고른 3칸으로 바꾸고 홈으로 (같은 3칸이면 기록을 남기지 않는다)
        public void Confirm()
        {
            if (!P.Drills.SequenceEqual(_slots)) P.SetDrills(_slots);
            _shell.Navigate(Page.PlayerHome);
        }

        public void Cancel() => _shell.Navigate(Page.PlayerHome);

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            // 왼쪽 메뉴가 그려져 있으면 그 오른쪽, 없으면(전체 화면) 가장자리부터
            _left = content.Find("Sidebar") != null ? Shell.PlayerLeft : EdgePad;
            float right = content.Find("Sidebar") != null ? Shell.PlayerRight : Ui.Reference.x - EdgePad;
            _rightX = right - RightW;
            _midX = _left + LeftW + Gap;
            _midW = _rightX - Gap - _midX;
            Player me = P.Me;
            if (me == null) return;
            SlotColumn(me);
            DrillColumn();
            RiseColumn(me);
        }

        // 남은 정규 시즌 경기 (끝났으면 다음 시즌 한 시즌)
        private int ProjectedGames() => P.RemainingGames > 0 ? P.RemainingGames : P.Season.Options.GamesPerTeam;

        // 앞으로 겨울 훈련 휴식기가 남았나 (시즌이 끝났으면 다음 시즌 휴식기)
        private bool CampAhead => P.RemainingGames == 0 ? P.Season.Options.DailyTraining : P.Season.WinterBreakEnd > P.Season.Day;

        // 겨울 훈련이 더해 주는 훈련 몫을 경기 수로 (7일 × 8배 × 하루 = 경기당 훈련의 절반 → 28경기)
        private static int CampGames => SeasonOptions.WinterBreakDays * GameGrowth.WinterCampPct / 100 * GameGrowth.DailyDrillPct / 100;

        private void ColumnHead(string name, string title, string sub, float x, float w) => Kit.Head(_content, name, title, sub, x, Top, w, _t, 20);

        // ── ① 칸 고르기 ──

        private void SlotColumn(Player me)
        {
            ColumnHead("SlotHead", "① 칸 고르기", "바꿀 칸을 누르세요", _left, LeftW);
            float y = CardY;
            const float h = 98f;
            for (int i = 0; i < _slots.Length; i++)
            {
                SlotCard(i, y, h);
                y += h + 12f;
            }
            string speed = (P.GrowthAgePct / 100.0).ToString("0.##");
            string games = P.RemainingGames > 0 ? $"이번 시즌 남은 {P.RemainingGames}경기" : $"다음 시즌 {P.Season.Options.GamesPerTeam}경기";
            if (CampAhead) games += $" · 겨울 훈련 {SeasonOptions.WinterBreakDays}일";
            string daily = P.Season.Options.DailyTraining ? "훈련 3칸은 바꿀 때까지 이어지고, 경기가 없는 날에도 매일 쌓입니다." : "훈련 3칸은 바꿀 때까지 이어지고, 출전한 경기마다 쌓입니다.";
            // 이름 줄은 길면 두 줄로 넘어가므로 설명은 그 아래 두 줄 자리부터
            Ui.Label(_content, "Line", $"{me.KoreanName} · {me.Primary} · {me.Age}세 · 성장 속도 ×{speed} · {games}", _left, y + 4f, LeftW, 44f, 14, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(_content, "Help", daily + " 같은 계통으로 몰면 한 능력치가 빨리 오르고, 여러 계통으로 나누면 고르게 오릅니다. 경험치 게이지가 차면 능력치 +1. 능력치가 높을수록 게이지가 길어집니다.",
                _left, y + 52f, LeftW, 140f, 14, _t.Sub);
        }

        // 칸 카드: 고른 칸은 옅은 보조 강조 바탕 + 보조 강조 테두리
        private void SlotCard(int i, float y, float h)
        {
            int slot = i;
            bool on = i == ActiveSlot;
            DrillInfo d = TrainingDrills.Get(_slots[i]);
            Button card = Ui.Button(_content, $"Slot {i}", "", _left, y, LeftW, h, on ? _t.MeRow : _t.Panel, _t.Text, Kit.CardRadius, () => PickSlot(slot));
            Kit.Drop(card.targetGraphic, _t.ShadowColor.a > 0f ? _t.ShadowColor : _t.Line2, 6f);
            if (on) Ui.Border(card.targetGraphic, _t.Me, 3f);
            Transform c = card.transform;
            string head = on ? $"훈련 {i + 1} · 바꾸는 중" : $"훈련 {i + 1} · {TrainingDrills.LineName(d.Line)}";
            Ui.Label(c, "No", head, 16f, 12f, LeftW - 32f, 20f, 14, _t.Sub);
            Ui.Label(c, "Name", P.DrillLabel(d), 16f, 34f, LeftW - 32f - GearTagW, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (P.IsGearPlaced(d.Id)) GearTag(c, LeftW - 16f - GearTagW, 37f);
            string stats = string.Join(" · ", d.Ratings.Select(r => $"{Labels.Rating(r)} +{d.ExpPerGame}"));
            Ui.Label(c, "Stats", stats, 16f, 66f, LeftW - 32f, 20f, 14, _t.Sub);
        }

        // ── ② 훈련 고르기: 계통 탭(짙은 판) + 훈련 목록 ──

        private void DrillColumn()
        {
            ColumnHead("DrillHead", "② 훈련 고르기", $"고른 훈련은 훈련 {ActiveSlot + 1} 칸에 들어갑니다 · 같은 훈련은 한 칸에만", _midX, _midW);
            float h = Bottom - CardY;
            Transform c = Ui.Card(_content, "Drills", _midX, CardY, _midW, h, _t).transform;
            float inner = _midW - 36f;
            float y = LineTabs(c, 18f, 14f, inner);
            string desc = $"{TrainingDrills.LineName(Line)} · {LineDescription(Line)} · <b>+{MyHouse.GearBonusPct}%</b> = 집에 도구가 있는 훈련";
            Ui.Label(c, "Where", desc, 18f, y + 6f, inner, 22f, 14, _t.Sub, TextAnchor.MiddleLeft);
            y += 36f;

            IReadOnlyList<DrillInfo> drills = TrainingDrills.Of(Line);
            RectTransform list = Kit.Scroll(c, "DrillList", 18f, y, inner, h - y - 14f, drills.Count * DrillRowH, _t);
            for (int i = 0; i < drills.Count; i++) DrillRow(list, drills[i], i * DrillRowH, list.sizeDelta.x);
        }

        // 계통 탭: 짙은 판 안의 탭 (고른 탭은 보조 강조색). 한 줄에 안 들어가면 다음 판으로. 다 그린 아래 y를 돌려준다
        private float LineTabs(Transform c, float x, float y, float w)
        {
            IReadOnlyList<TrainingLine> lines = TrainingDrills.Lines;
            var rows = new List<List<(TrainingLine line, string label, float w)>> { new List<(TrainingLine, string, float)>() };
            float used = TabPad * 2f;
            int perRow = (TrainingDrills.Lines.Count + 1) / 2;   // 8분야 = 4개 + 4개 두 줄, 탭은 같은 폭
            float cellW = (w - TabPad * 2f - (perRow - 1) * 4f) / perRow;
            foreach (TrainingLine line in lines)
            {
                int count = _slots.Count(s => TrainingDrills.Get(s).Line == line);
                string label = count > 0 ? $"{TrainingDrills.LineName(line)} · {count}칸" : TrainingDrills.LineName(line);
                float tw = cellW;
                if (rows[rows.Count - 1].Count >= perRow)
                {
                    rows.Add(new List<(TrainingLine, string, float)>());
                    used = TabPad * 2f;
                }
                rows[rows.Count - 1].Add((line, label, tw));
                used += tw + 4f;
            }
            for (int r = 0; r < rows.Count; r++)
            {
                float barW = TabPad * 2f + rows[r].Sum(t => t.w) + (rows[r].Count - 1) * 4f;
                Image bar = Ui.Rect(c, $"LineBar {r}", x, y, barW, TabH + TabPad * 2f, _t.Dark, 12);
                float cx = TabPad;
                foreach ((TrainingLine line, string label, float tw) in rows[r])
                {
                    LineTab(bar.transform, line, label, cx, tw);
                    cx += tw + 4f;
                }
                y += TabH + TabPad * 2f + 8f;
            }
            return y - 8f;
        }

        private void LineTab(Transform bar, TrainingLine line, string label, float x, float w)
        {
            bool on = line == Line;
            Button b = Ui.Button(bar, $"Line {line}", label, x, TabPad, w, TabH, on ? _t.Me : Clear, on ? _t.MeOn : _t.SideText, 7, () => PickLine(line), fontSize: 16);
            Text text = b.GetComponentInChildren<Text>();
            text.color = on ? _t.MeOn : _t.SideText;
            text.fontStyle = on ? FontStyle.Bold : FontStyle.Normal;
        }

        private static string LineDescription(TrainingLine line) => string.Join(" · ",
            TrainingDrills.Of(line).Where(d => d.Kind == DrillKind.Single).Select(d => Labels.Rating(d.Ratings[0])));

        // 훈련 한 줄 (줄 전체가 버튼): 이름 · 종류 · 오르는 능력치, 오른쪽에 "넣기" 또는 들어간 칸
        private void DrillRow(Transform parent, DrillInfo d, float y, float w)
        {
            int inSlot = System.Array.IndexOf(_slots, d.Id);
            bool gear = P.IsGearPlaced(d.Id);
            Kit.Divider(parent, $"DrillLine {d.Id}", 0f, y, w, _t);
            Button row = Ui.Button(parent, $"Drill {d.Id}", "", 0f, y + 1f, w, DrillRowH - 1f, gear && inSlot < 0 ? _t.MeRow : Clear, _t.Text, 8, () => Place(d.Id));
            Transform c = row.transform;
            string name = P.DrillLabel(d);
            Ui.Label(c, "Name", name, 4f, 6f, w - 200f, 26f, 19, inSlot >= 0 ? _t.Sub : _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (gear) GearTag(c, 4f + Kit.TextWidth(name, 19, FontStyle.Bold) + 10f, 7f);
            string kind = d.Kind switch
            {
                DrillKind.Single => "특훈 · 1개 집중",
                DrillKind.Combo => "복합 · 2개",
                _ => "종합 · 3개 고르게",
            };
            Ui.Label(c, "Kind", kind, 4f, 32f, w - 200f, 18f, 14, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(c, "Stats", string.Join(" · ", d.Ratings.Select(r => $"{Labels.Rating(r)} +{d.ExpPerGame}")), 4f, 50f, w - 200f, 22f, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (inSlot >= 0)
            {
                string where = inSlot == ActiveSlot ? "이미 넣음" : $"훈련 {inSlot + 1}에 있음";
                Ui.Label(c, "Tag", where, w - 180f, 0f, 176f, DrillRowH, 14, _t.Sub, TextAnchor.MiddleRight, FontStyle.Bold);
                return;
            }
            // "넣기"는 줄 버튼의 모양만 (누르면 줄 전체가 넣는다)
            float bw = Kit.TextWidth("넣기", 16, FontStyle.Bold) + 40f;
            Image put = Ui.Rect(c, "Put", w - bw - 4f, (DrillRowH - 44f) / 2f - 2f, bw, 44f, _t.Accent, Kit.ButtonRadius);
            put.raycastTarget = false;
            Kit.Drop(put, _t.AccentDeep, 5f);
            Ui.Label(put.transform, "Text", "넣기", 0f, 0f, bw, 44f, 16, _t.OnAccent, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private void GearTag(Transform parent, float x, float y)
        {
            Transform box = Ui.Rect(parent, "GearTag", x, y, GearTagW, 24f, _t.Me, 6).transform;
            Ui.Label(box, "Text", $"+{MyHouse.GearBonusPct}%", 0f, 0f, GearTagW, 24f, 13, _t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // ── ③ 이렇게 오른다 ──

        // 능력치마다 경기당 훈련 · 팀 기조 경험치, 남은 경기를 다 뛰었을 때 오르는 만큼
        private struct Projection
        {
            public int[] Train, Styled, Gains;
            public IReadOnlyList<RatingId> StyleRatings;
            public TacticCardId? Style;
            public int Games;
        }

        private Projection Project(Player me)
        {
            int pct = P.Season.Options.MyGrowthPct;
            TacticCardId? style = P.Season.MyTeamStyle;
            int rules = P.Season.Options.RulesVersion;
            IReadOnlyList<RatingId> styleRatings = style.HasValue ? TrainingPlan.StyleRatingsFor(style.Value, rules) : new RatingId[0];
            List<TrainingDrill> gear = P.Season.MyGear.ToList();
            var train = new int[RatingIds.Count];
            var styled = new int[RatingIds.Count];
            for (int i = 0; i < train.Length; i++)
            {
                train[i] = GameGrowth.DrillExpPerGame(me, _slots, (RatingId)i, pct, gear, P.Season.Options.AgeCurve);
                styled[i] = styleRatings.Contains((RatingId)i) ? GameGrowth.PerGame(GameGrowth.StyleExpFor(rules), me, true, pct, curve: P.Season.Options.AgeCurve) : 0;
            }
            int games = ProjectedGames(), camp = CampAhead ? CampGames : 0;
            var bundle = new int[train.Length];   // 훈련은 남은 경기 + 겨울 훈련 몫, 팀 기조는 남은 경기만
            for (int i = 0; i < bundle.Length; i++) bundle[i] = train[i] * (games + camp) + styled[i] * games;
            int[] gains = GameGrowth.Project(me, bundle, P.Season.MyGrowthCarry, 1);
            return new Projection { Train = train, Styled = styled, Gains = gains, StyleRatings = styleRatings, Style = style, Games = games };
        }

        private void RiseColumn(Player me)
        {
            ColumnHead("RiseHead", "③ 이렇게 오른다", "고른 3칸의 합", _rightX, RightW);
            float cardH = Bottom - ButtonH - 5f - 12f - CardY;
            Transform c = Ui.Card(_content, "Exp", _rightX, CardY, RightW, cardH, _t).transform;
            Projection pj = Project(me);
            float w = RightW - 36f;

            var rising = Enumerable.Range(0, RatingIds.Count).Where(i => pj.Train[i] + pj.Styled[i] > 0)
                .OrderByDescending(i => pj.Train[i] + pj.Styled[i]).ThenBy(i => i).ToList();
            var flat = Enumerable.Range(0, RatingIds.Count).Where(i => pj.Train[i] + pj.Styled[i] == 0).ToList();

            Ui.Label(c, "Head", "능력치 경험치", 18f, 14f, 200f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Legend(c, 18f + w, 14f);
            const float noteH = 74f;
            float flatH = flat.Count == 0 ? 0f : 26f + 10f + (flat.Count + 2) / 3 * 38f + 4f;
            float listY = 50f, listH = Mathf.Min(rising.Count * RateRowH, cardH - listY - 10f - flatH - noteH - 24f);
            RectTransform list = Kit.Scroll(c, "RiseList", 18f, listY, w, Mathf.Max(RateRowH, listH), rising.Count * RateRowH, _t);
            for (int r = 0; r < rising.Count; r++) RiseRow(list, me, (RatingId)rising[r], pj, r * RateRowH, list.sizeDelta.x);

            float y = listY + Mathf.Max(RateRowH, listH) + 10f;
            if (flat.Count > 0) FlatGrid(c, me, flat, y, w);
            Note(c, me, pj, rising, cardH - noteH - 14f, w, noteH);

            float by = Bottom - ButtonH - 5f;
            float cw = (RightW - 10f) / 3f;
            Kit.Secondary(_content, "CancelDrill", "취소", _rightX, by, cw, ButtonH, _t, Cancel, 20);
            Kit.Primary(_content, "ConfirmDrill", "이대로 저장", _rightX + cw + 10f, by, RightW - cw - 10f, ButtonH, _t, Confirm, 20);
        }

        // 게이지 색 설명: 지금 · 훈련 1경기 · 팀 기조 1경기
        private void Legend(Transform c, float right, float y)
        {
            (string label, Color color)[] keys = { ("지금", _t.Sub), ("훈련 1경기", _t.Marker), ("팀 기조 1경기", _t.Me) };
            float x = right;
            for (int i = keys.Length - 1; i >= 0; i--)
            {
                float tw = Kit.TextWidth(keys[i].label, 12);
                x -= tw;
                Ui.Label(c, $"KeyText {keys[i].label}", keys[i].label, x, y, tw + 4f, 26f, 12, _t.Sub, TextAnchor.MiddleLeft);
                x -= 14f;
                Ui.Rect(c, $"Key {keys[i].label}", x, y + 8f, 10f, 10f, keys[i].color, 2);
                x -= 12f;
            }
        }

        // 오르는 능력치 한 줄: 이름, 게이지 (지금 / 훈련 1경기 / 팀 기조 1경기), 지금 값 · 시즌 예상 상승
        private void RiseRow(Transform c, Player me, RatingId id, Projection pj, float y, float w)
        {
            int i = (int)id;
            int value = me.Ratings[id];
            int cost = GameGrowth.ExpCost(value) * GameGrowth.ExpUnit;
            IReadOnlyList<int> carry = P.Season.MyGrowthCarry;
            int now = i < carry.Count ? carry[i] : 0;
            Kit.Divider(c, $"RiseLine {id}", 0f, y, w, _t);
            Ui.Label(c, $"Name {id}", Labels.Rating(id), 0f, y, 110f, RateRowH, 16, _t.Text, TextAnchor.MiddleLeft);
            const float valueW = 96f;
            float barX = 120f, barW = w - barX - valueW - 10f;
            Transform track = Ui.Rect(c, $"Gauge {id}", barX, y + (RateRowH - 10f) / 2f, barW, 10f, _t.Line2, 5).transform;
            float nowW = barW * Mathf.Clamp01(now / (float)cost);
            float trainW = Mathf.Min(barW - nowW, barW * pj.Train[i] / cost);
            float styleW = Mathf.Min(barW - nowW - trainW, barW * pj.Styled[i] / cost);
            if (nowW >= 1f) Ui.Rect(track, "Now", 0f, 0f, nowW, 10f, _t.Sub, 5);
            if (trainW >= 1f) Ui.Rect(track, "Train", nowW, 0f, trainW, 10f, _t.Marker, 5);   // 팀 기조(금색)와 구분되게 (팀 색 테마는 먹색)
            if (styleW >= 1f) Ui.Rect(track, "Style", nowW + trainW, 0f, styleW, 10f, _t.Me, 5);
            int pct = (pj.Train[i] + pj.Styled[i]) * 100 / cost;
            string gain = pj.Gains[i] > 0 ? $" · +{pj.Gains[i]}" : "";
            Ui.Label(c, $"Value {id}", $"{value}{gain}", w - valueW, y + 4f, valueW, 24f, 16, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            Ui.Label(c, $"Per {id}", $"{Arrows(pct)} 경기당 +{pct}%", w - valueW - 40f, y + 26f, valueW + 40f, 18f, 12, _t.Sub, TextAnchor.MiddleRight);
        }

        // 이번 훈련으로 오르지 않는 능력치: 이름 + 지금 값 칸, 세 열
        private void FlatGrid(Transform c, Player me, List<int> flat, float y, float w)
        {
            Ui.Label(c, "FlatHead", "이번 훈련으로 오르지 않는 능력치", 18f, y, w, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 36f;
            float cw = (w - 12f) / 3f;
            for (int k = 0; k < flat.Count; k++)
            {
                var id = (RatingId)flat[k];
                Image cell = Ui.Rect(c, $"Flat {id}", 18f + k % 3 * (cw + 6f), y + k / 3 * 38f, cw, 32f, _t.Panel2, 8);
                string name = Labels.Rating(id);
                Ui.Label(cell.transform, "Name", name, 10f, 0f, cw - 50f, 32f, Kit.TextWidth(name, 14) > cw - 50f ? 12 : 14, _t.Sub, TextAnchor.MiddleLeft);
                Ui.Label(cell.transform, "Value", me.Ratings[id].ToString(), cw - 44f, 0f, 34f, 32f, 14, _t.Sub, TextAnchor.MiddleRight, FontStyle.Bold);
            }
        }

        // 아래 요약: 남은 경기를 다 뛰면 몇 개가 얼마나 오르나, 종합 예상, 팀 기조
        private void Note(Transform c, Player me, Projection pj, List<int> rising, float y, float w, float h)
        {
            int ups = rising.Count(i => pj.Gains[i] > 0), sum = rising.Sum(i => pj.Gains[i]);
            int[] after = me.Ratings.ToArray();
            for (int i = 0; i < after.Length; i++) after[i] = Mathf.Min(RatingIds.Max, after[i] + pj.Gains[i]);
            int ovrAfter = Ovr.Scale(Ovr.At(new Ratings(after), me.Primary));
            int rules = P.Season.Options.RulesVersion;
            string gamesText = P.RemainingGames > 0 ? $"남은 {pj.Games}경기를" : $"다음 시즌 {pj.Games}경기를";
            string styleText = pj.Style.HasValue && pj.StyleRatings.Count > 0
                ? $"팀 기조({PlayerLabels.StyleName(pj.Style.Value)})로 {string.Join(" · ", pj.StyleRatings.Select(Labels.Rating))}도 경기당 +{GameGrowth.StyleExpFor(rules)} (보정 전)."
                : "소속 팀 기조로 따로 오르는 능력치는 없습니다.";
            Transform note = Ui.Rect(c, "Note", 18f, y, w, h, _t.Panel2, 10).transform;
            Ui.Label(note, "Text", $"{gamesText} 모두 뛰면 능력치 {ups}개가 합계 +{sum} 오릅니다 · 종합 {me.DisplayOvr} → 약 {ovrAfter} · {styleText} 못 뛴 경기는 1/3.",
                12f, 8f, w - 24f, h - 16f, 13, _t.Text);
        }

        // 경기당 게이지가 차는 비율 → ▲ 1~3개
        public static string Arrows(int pctPerGame) => pctPerGame >= 12 ? "▲▲▲" : pctPerGame >= 5 ? "▲▲" : pctPerGame > 0 ? "▲" : "";
    }
}
