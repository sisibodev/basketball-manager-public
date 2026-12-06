using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Coaching;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.GamePlan
{
    // 경기 준비: 스카우팅, 팀 기조(매 쿼터 기본 작전 1장), 선발 5명.
    // 기조와 선발은 바꿀 때까지 매 경기 쓴다. 경기 중 작전 변경·교체는 경기 보기에서 한다
    public sealed class GamePlanPage : IPage
    {
        private const float TopY = 150f;
        private const float ScoutH = 300f;
        private const float LeftW = 520f;
        private const float Bottom = 1048f;
        private const float StyleH = 46f;
        private const float RowH = 40f;
        private static readonly string[] SlotLabels = { "PG", "SG", "SF", "PF", "C" };

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;

        public int ActiveSlot { get; private set; }

        private CareerSession Session => _shell.Session;

        public void SelectSlot(int slot)
        {
            UiSound.MarkSelect();
            ActiveSlot = slot;
            _shell.Rebuild();
        }

        // 기조를 고른다. 같은 기조를 다시 누르면 기조 없음
        public void ToggleStyle(TacticCardId card)
        {
            Session.SetStyle(Session.Style == card ? (TacticCardId?)null : card);
            _shell.Rebuild();
        }

        // 고른 슬롯에 선수를 세우고 다음 슬롯으로 넘어간다
        public void Assign(int playerId)
        {
            Session.SetStarter(ActiveSlot, playerId);
            ActiveSlot = (ActiveSlot + 1) % SlotLabels.Length;
            _shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            Team opp = Session.NextOpponent();
            Header(opp);
            ScoutCard(opp);
            StyleCard(opp);
            LineupCard();
        }

        private void Header(Team opp)
        {
            ScheduledGame? next = Session.NextScheduledGame();
            string where = next == null ? Labels.Phase(Session.Season.Phase)
                : $"{next.Value.Day + 1}일차 · {(next.Value.HomeId == Session.TeamId ? "홈" : "원정")}";
            Ui.Label(_content, "Sub", $"경기 준비 · {where}", Shell.Left, 32f, 900f, 22f, 15, _t.Muted);
            string title = opp == null ? Session.Team.Identity.KoreanName
                : $"{Session.Team.Identity.KoreanName} <size=32><color=#{Hex(_t.Muted)}>vs</color></size> {opp.Identity.KoreanName}";
            Ui.Label(_content, "Title", title, Shell.Left, 58f, 1100f, 70f, 46, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));

            bool done = Session.IsFinished;
            Ui.Button(_content, "Back", "홈으로", Shell.Right - 584f, 54f, 160f, 52f, _t.Panel, _t.Text, 12, () => _shell.Navigate(Page.Home), _t.Line2);
            Ui.Button(_content, "Play", done ? "시즌 종료" : "경기 진행", Shell.Right - 412f, 54f, 200f, 52f, _t.Panel, _t.Text, 12,
                done ? null : (UnityEngine.Events.UnityAction)(() => _shell.ProgressNextGame()), _t.Line2);
            Ui.Button(_content, "Watch", "경기 보기", Shell.Right - 200f, 54f, 200f, 52f, _t.Accent, _t.OnAccent, 12,
                Session.CanWatchNextGame ? () => _shell.WatchNextGame() : (UnityEngine.Events.UnityAction)null);
        }

        // ── 스카우팅 ──

        private void ScoutCard(Team opp)
        {
            Transform c = Ui.Card(_content, "Scout", Shell.Left, TopY, LeftW, ScoutH, _t).transform;
            Ui.Label(c, "Title", "스카우팅 · 로테이션 8명 평균", 24f, 20f, 300f, 20f, 14, _t.Muted);
            string legend = $"<color=#{Hex(_t.Home)}>●</color> {Session.Team.Identity.Abbr}"
                            + (opp == null ? "" : $"   <color=#{Hex(_t.Away)}>●</color> {opp.Identity.Abbr}");
            Ui.Label(c, "Legend", legend, LeftW - 224f, 20f, 200f, 20f, 13, _t.Muted, TextAnchor.UpperRight);

            TeamProfile mine = Session.Profile(Session.Team);
            TeamProfile? theirs = opp == null ? (TeamProfile?)null : Session.Profile(opp);
            ScoutRow(c, 0, "3점 슛", mine.Three, theirs?.Three, 40, 80);
            ScoutRow(c, 1, "스피드", mine.Speed, theirs?.Speed, 40, 80);
            ScoutRow(c, 2, "에이스 격차", mine.AceGap, theirs?.AceGap, 0, 20);
            ScoutRow(c, 3, "골밑 공격", mine.RimOffense, theirs?.RimOffense, 40, 80);
            ScoutRow(c, 4, "볼 핸들링", mine.Handling, theirs?.Handling, 40, 80);
            ScoutRow(c, 5, "컨디션", mine.AvgCondition / 100, theirs.HasValue ? theirs.Value.AvgCondition / 100 : (int?)null, 70, 100);
            if (opp == null) Ui.Label(c, "NoOpp", "플레이오프 상대는 경기 날 정해진다.", 24f, ScoutH - 36f, LeftW - 48f, 20f, 14, _t.Muted);
        }

        private void ScoutRow(Transform c, int i, string label, int mine, int? theirs, int lo, int hi)
        {
            float y = 54f + i * 38f;
            float barX = 180f, barW = LeftW - barX - 72f;
            Ui.Label(c, $"Scout {label}", label, 24f, y, 110f, 24f, 15, _t.Sub);
            Ui.Label(c, $"Mine {label}", mine.ToString(), 132f, y, 36f, 24f, 15, _t.Text, TextAnchor.UpperRight, FontStyle.Bold);
            Ui.Bar(c, $"MineBar {label}", barX, y + 3f, barW, 7f, Ratio(mine, lo, hi), _t.Track, _t.Home);
            if (!theirs.HasValue) return;
            Ui.Bar(c, $"TheirBar {label}", barX, y + 13f, barW, 7f, Ratio(theirs.Value, lo, hi), _t.Track, _t.Away);
            Ui.Label(c, $"Theirs {label}", theirs.Value.ToString(), LeftW - 64f, y, 40f, 24f, 15, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
        }

        private static float Ratio(int v, int lo, int hi) => Mathf.Clamp(Mathf.InverseLerp(lo, hi, v), 0.04f, 1f);

        // ── 팀 기조 ──

        private void StyleCard(Team opp)
        {
            float y0 = TopY + ScoutH + 20f, h = Bottom - y0;
            Transform c = Ui.Card(_content, "Style", Shell.Left, y0, LeftW, h, _t).transform;
            TacticCardId? style = Session.Style;
            Ui.Label(c, "Title", "팀 기조 · 매 쿼터 기본 작전", 24f, 18f, 400f, 20f, 14, _t.Muted);
            Ui.Label(c, "Current", style.HasValue ? TacticCatalog.Get(style.Value).Name : "기조 없음", 24f, 42f, LeftW - 48f, 36f, 28,
                style.HasValue ? _t.Text : _t.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(c, "Effect", style.HasValue ? TacticCatalog.Get(style.Value).Effect : "아래에서 우리 팀이 매 쿼터 기본으로 쓸 작전을 고른다",
                24f, 82f, LeftW - 48f, 20f, 13, _t.Sub);

            float colW = (LeftW - 48f - 10f) / 2f;
            for (int i = 0; i < TacticCardInfo.All.Count; i++)
            {
                TacticCardInfo info = TacticCardInfo.All[i];
                TacticCardId id = info.Id;
                bool on = style == id;
                float x = 24f + i % 2 * (colW + 10f), y = 114f + i / 2 * (StyleH + 8f);
                Button b = Ui.Button(c, $"Style {id}", TacticCatalog.Get(id).Name, x, y, colW, StyleH,
                    on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Text, 8, () => ToggleStyle(id), fontSize: 16);
                Ui.Rect(b.transform, "Kind", 0f, 8f, 4f, StyleH - 16f, KindColor(info.Kind));
            }

            float ty = 114f + 6f * (StyleH + 8f) + 6f;
            TacticPlan expected = opp == null ? null : Session.ExpectedPlanOf(opp);
            if (expected != null)
            {
                string expectedText = Session.Season.Options.UsesQuarterlyCoaching
                    ? $"{opp.Identity.Abbr} 팀 기조 — {CardName(First(expected, 1))} (2쿼터부터 상황에 따라 바꾼다)"
                    : $"{opp.Identity.Abbr} 예상 작전 — 전반 {CardName(First(expected, 1))} · 후반 {CardName(First(expected, 3))}";
                Ui.Label(c, "Expected", expectedText,
                    24f, ty, LeftW - 48f, 22f, 14, _t.Sub);
                ty += 26f;
            }
            (string warn, Color color) = Warning(style, expected);
            if (warn != null) Ui.Label(c, "Warn", warn, 24f, ty, LeftW - 48f, 40f, 14, color, TextAnchor.UpperLeft, FontStyle.Bold);
            if (style.HasValue) Ui.Label(c, "Growth", GrowthText(style.Value), 24f, h - 60f, LeftW - 48f, 20f, 13, _t.Accent, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(c, "Note", "경기 보기에서 작전 타임(7번)으로 그 쿼터 동안 다른 작전을 쓸 수 있다.", 24f, h - 34f, LeftW - 48f, 20f, 13, _t.Muted);
        }

        // 기조에 맞춰 우리 팀 선수들이 조금씩 성장하는 능력치
        public static string GrowthText(TacticCardId style) =>
            $"기조 성장 · {string.Join("·", TrainingPlan.StyleRatingsFor(style).Select(Labels.Rating))} 시즌마다 약 +1";

        // 기조가 상대 예상 작전과 상성이 있으면 알려 준다
        private (string, Color) Warning(TacticCardId? style, TacticPlan expected)
        {
            if (!style.HasValue) return ("기조가 없으면 작전 없이 경기한다.", _t.Muted);
            TacticCardInfo info = TacticCardInfo.Get(style.Value);
            var theirs = expected == null ? new List<TacticCardId>() : expected.CardsFor(1).Concat(expected.CardsFor(3)).Distinct().ToList();
            TacticCardId weak = theirs.FirstOrDefault(info.WeakAgainst.Contains);
            if (theirs.Any(info.WeakAgainst.Contains)) return ($"상대 예상 작전({TacticCatalog.Get(weak).Name})에 약하다", _t.Bad);
            TacticCardId strong = theirs.FirstOrDefault(info.StrongAgainst.Contains);
            if (theirs.Any(info.StrongAgainst.Contains)) return ($"상대 예상 작전({TacticCatalog.Get(strong).Name})에 강하다", _t.Good);
            return (info.WeakAgainst.Count > 0 ? $"약한 상대: {Names(info.WeakAgainst)}" : null, _t.Warn);
        }

        // ── 선발 5명 ──

        private void LineupCard()
        {
            float x0 = Shell.Left + LeftW + 20f, w = Shell.Right - x0;
            Transform c = Ui.Card(_content, "Lineup", x0, TopY, w, Bottom - TopY, _t).transform;
            Ui.Label(c, "Title", Session.HasChosenStarters ? "선발 5명 · 감독 선택" : "선발 5명 · 자동 (종합 능력치 순)", 24f, 18f, 500f, 20f, 14, _t.Muted);
            Ui.Button(c, "AutoStarters", "자동 선발", w - 160f, 12f, 136f, 34f, _t.Panel2, _t.Text, 8,
                () => { Session.AutoStarters(); _shell.Rebuild(); }, fontSize: 14);

            int[] lineup = Session.Lineup();
            float slotW = (w - 48f - 4 * 12f) / 5f;
            for (int s = 0; s < SlotLabels.Length; s++) SlotTile(c, s, lineup[s], 24f + s * (slotW + 12f), slotW);

            Ui.Label(c, "Hint", $"{SlotLabels[ActiveSlot]} 자리에 세울 선수를 누른다 (이미 선발이면 자리를 맞바꾼다)", 24f, 186f, w - 48f, 20f, 14, _t.Sub);
            RosterTable(c, w, lineup);
        }

        private void SlotTile(Transform c, int slot, int playerId, float x, float w)
        {
            Player p = Session.Team.Roster.FirstOrDefault(r => r.Id == playerId);
            bool on = slot == ActiveSlot;
            Button b = Ui.Button(c, $"Slot {SlotLabels[slot]}", "", x, 58f, w, 116f, on ? _t.RowHi : _t.Panel2, _t.Text, 10, () => SelectSlot(slot));
            Ui.Border(b.targetGraphic, on ? _t.Accent : _t.Line, on ? 3f : 1f);
            Transform t = b.transform;
            Ui.Label(t, "Pos", SlotLabels[slot], 14f, 10f, 60f, 22f, 16, on ? _t.AccentText : _t.Muted, TextAnchor.UpperLeft, FontStyle.Bold);
            if (p == null) return;
            Ui.Label(t, "Name", p.KoreanName, 14f, 36f, w - 28f, 28f, 18, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            Ui.Label(t, "Info", $"{p.PositionLabel} · 종합 {p.DisplayOvr}", 14f, 66f, w - 28f, 20f, 13, _t.Sub);
            int cond = Session.Season.ConditionOf(p.Id) / 100;
            Ui.Label(t, "Cond", $"컨디션 {cond}%", 14f, 88f, w - 28f, 20f, 13, ConditionColor(cond));
        }

        private static readonly (string label, float w)[] Columns =
        {
            ("이름", 230f), ("포지션", 80f), ("종합", 60f), ("컨디션", 110f), ("3점", 56f), ("미드", 56f), ("골밑", 56f),
            ("패스", 56f), ("리바", 56f), ("수비", 56f), ("체력", 56f),
        };

        private void RosterTable(Transform c, float w, int[] lineup)
        {
            float y = 218f;
            float x = 24f;
            foreach ((string label, float cw) in Columns)
            {
                Ui.Label(c, $"Head {label}", label, x, y, cw, 20f, 13, _t.Muted);
                x += cw;
            }
            y += 26f;
            List<Player> roster = Session.Team.Roster.OrderByDescending(p => p.DisplayOvr).ToList();
            for (int i = 0; i < roster.Count; i++) Row(c, roster[i], w, y + i * RowH, lineup);
        }

        private void Row(Transform c, Player p, float w, float y, int[] lineup)
        {
            int slot = System.Array.IndexOf(lineup, p.Id);
            bool available = Session.IsAvailable(p.Id);
            Button b = Ui.Button(c, $"Player {p.Id}", "", 14f, y, w - 28f, RowH - 4f, slot >= 0 ? _t.RowHi : _t.Panel, _t.Text, 6,
                available ? () => Assign(p.Id) : (UnityEngine.Events.UnityAction)null);
            Transform r = b.transform;
            Ratings k = p.Ratings;
            int cond = Session.Season.ConditionOf(p.Id) / 100;
            int gamesOut = Session.Season.InjuryGamesRemaining(p.Id);
            string[] cells =
            {
                slot >= 0 ? $"<b>{SlotLabels[slot]}</b>  {p.KoreanName}" : p.KoreanName, p.PositionLabel, p.DisplayOvr.ToString(),
                gamesOut > 0 ? $"부상 {gamesOut}경기" : $"{cond}%",
                k[RatingId.Three].ToString(), k[RatingId.MidRange].ToString(), k[RatingId.Inside].ToString(), k[RatingId.Pass].ToString(),
                ((k[RatingId.OffReb] + k[RatingId.DefReb]) / 2).ToString(), ((k[RatingId.PerimeterD] + k[RatingId.InsideD]) / 2).ToString(),
                k[RatingId.Stamina].ToString(),
            };
            float x = 10f;
            for (int i = 0; i < cells.Length; i++)
            {
                Color color = i == 3 ? (gamesOut > 0 ? _t.Bad : ConditionColor(cond)) : available ? _t.Text : _t.Muted;
                Ui.Label(r, $"Cell {i}", cells[i], x, 0f, Columns[i].w, RowH - 4f, 15, color, TextAnchor.MiddleLeft);
                x += Columns[i].w;
            }
        }

        private Color ConditionColor(int cond) => cond >= 90 ? _t.Good : cond >= 75 ? _t.Warn : _t.Bad;

        private Color KindColor(CardKind k) => k == CardKind.Offense ? _t.Accent : k == CardKind.Defense ? _t.Home : _t.Good;

        private static TacticCardId? First(TacticPlan plan, int period)
        {
            IReadOnlyList<TacticCardId> cards = plan.CardsFor(period);
            return cards.Count == 0 ? (TacticCardId?)null : cards[0];
        }

        private static string CardName(TacticCardId? id) => id.HasValue ? TacticCatalog.Get(id.Value).Name : "없음";

        private static string Names(IEnumerable<TacticCardId> ids) => string.Join(", ", ids.Select(i => TacticCatalog.Get(i).Name));

        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
    }
}
