using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Records;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // NBA 기록판 (확정 시안 D04-09 · 10, A 배치): 통산 · 단일 시즌 · 한 경기 탭은 머리 오른쪽에. 왼쪽은 기록마다 한 줄(부문 · 큰 숫자 · 보유자 · 시기),
    // 오른쪽은 그 탭의 경신 이력 (최근 것부터, 스크롤).
    // 실제 NBA 기록(2025-26 시즌 종료 기준)에서 시작해 리그 선수가 넘으면 선수·팀·시즌(연도)으로 바뀐다. 실제 리그·가상 리그 모두 같다
    public sealed class LeagueRecordsPage : IPage
    {
        private const float Left = Shell.PlayerSideWidth + 40f, Right = 1880f, Top = 28f, Bottom = 1044f;
        private const float HeadH = 72f, Gap = 18f, PanelW = 440f, RowGap = 10f, RowPad = 22f, ColGap = 14f;
        private const float CardH = 102f, CardGap = 10f, TabH = 52f;
        private const int TabFont = 18;
        private const int NowMinSize = 14;   // 경신 이력 카드의 "지금" 줄이 이 크기로도 안 들어가면 팀 이름을 뺀다
        private static readonly float[] Fixed = { 150f, 230f, 124f };   // 부문 · 숫자 · 꼬리표 (나머지 두 칸은 반씩)

        private static readonly (RecordScope scope, string name)[] Tabs =
        {
            (RecordScope.Career, "통산"), (RecordScope.Season, "단일 시즌"), (RecordScope.Game, "한 경기"),
        };

        private Shell _shell;
        private Theme _t;
        private RecordScope _scope = RecordScope.Career;
        private string _picked;   // 고른 기록 줄 (null이면 이 탭 전체의 경신 이력)

        public string PickedRecord => _picked;

        public void Pick(RecordScope scope)
        {
            UiSound.MarkSelect();
            _scope = scope;
            _picked = null;
            _shell?.Rebuild();
        }

        // 기록 줄을 누르면 그 기록의 경신 이력만, 같은 줄을 다시 누르면 탭 전체로
        public void PickRecord(string id)
        {
            UiSound.MarkSelect();
            _picked = _picked == id ? null : id;
            _shell?.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            PlayerCareerSession p = shell.Player;
            LeagueRecordBook book = p.RecordBook;
            Header(content, p, book);

            float y = Top + HeadH + Gap, h = Bottom - y, listW = Right - Left - PanelW - Gap;
            List<RecordDef> defs = NbaRecords.Of(_scope).ToList();
            float rowH = (h - RowGap * (defs.Count - 1)) / Mathf.Max(1, defs.Count);
            for (int i = 0; i < defs.Count; i++) Row(content, defs[i], book.Get(defs[i].Id), p.MyId, Left, y + i * (rowH + RowGap), listW, rowH);
            History(content, book, defs, Left + listW + Gap, y, PanelW, h);
        }

        // 머리: 설명 + 제목, 오른쪽에 탭과 경신 개수 칩
        private void Header(Transform content, PlayerCareerSession p, LeagueRecordBook book)
        {
            int inGame = book.Records.Count(r => r.InGame);
            int n = p.League.SeasonNumber;
            string count = $"게임 속 경신 {inGame}개 · 지금 {NbaRecords.SeasonLabel(n, p.League.StartYear)} (시즌 {n})";
            float chipW = Kit.TextWidth(count, 16) + 36f, chipH = 56f;
            float chipX = Right - chipW, bottom = Top + HeadH;
            UnityEngine.UI.Image chip = Ui.Rect(content, "CountChip", chipX, bottom - chipH, chipW, chipH, _t.Panel, 12);
            if (_t.ShadowColor.a > 0f) Kit.Drop(chip, _t.ShadowColor, 4f);
            Ui.Label(chip.transform, "Count", count, 0f, 0f, chipW, chipH, 16, _t.Text, TextAnchor.MiddleCenter);

            string[] labels = Tabs.Select(x => x.name).ToArray();
            float tabsW = Kit.TabBarPad * 2f + labels.Sum(l => Kit.TextWidth(l, TabFont, FontStyle.Bold) + 32f) + 4f * (labels.Length - 1);
            float tabsX = chipX - 12f - tabsW, tabsY = bottom - TabH - Kit.TabBarPad * 2f;
            int selected = System.Array.FindIndex(Tabs, x => x.scope == _scope);
            Kit.Tabs(content, "RecordTabs", tabsX, tabsY, labels, selected, _t, i => Pick(Tabs[i].scope), TabH, TabFont);
            Transform bar = content.Find("RecordTabs");
            for (int i = 0; bar != null && i < Tabs.Length && i < bar.childCount; i++) bar.GetChild(i).name = $"RecordTab {Tabs[i].scope}";

            float textW = tabsX - 24f - Left;
            Ui.Label(content, "Help", $"정규 시즌 개인 기록 · {NbaRecords.BaselineNote} 실제 NBA 기록에서 시작해, 리그 선수가 넘으면 그 선수·시즌으로 바뀝니다",
                Left, Top, textW, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(content, "Title", "NBA 기록판", Left, Top + 20f, textW, 52f, 44, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 기록 한 줄: 부문 · 큰 숫자(+단위) · 보유자와 팀 · 시기와 설명 · 꼬리표. 게임 속에서 바뀐 기록은 보조 강조 줄
        private void Row(Transform parent, RecordDef def, LeagueRecord r, int myId, float x, float y, float w, float h)
        {
            bool mine = r.InGame && r.PlayerId == myId;
            bool picked = _picked == def.Id;
            UnityEngine.UI.Image row = Ui.Card(parent, $"Record {def.Id}", x, y, w, h, _t, r.InGame ? _t.MeRow : (Color?)null);
            if (picked) Ui.Border(row, _t.Accent, 4f);   // 고른 줄: 강조색 굵은 테두리 (게임 속 경신 줄보다 눈에 띄게)
            else if (r.InGame) Ui.Border(row, _t.Me, 3f);
            Transform c = row.transform;
            // 줄 전체가 버튼: 누르면 오른쪽에 이 기록의 경신 이력만 (글자보다 먼저 깔아 글자가 가리지 않게)
            Ui.Button(c, "Pick", "", 0f, 0f, w, h, new Color(0f, 0f, 0f, 0f), _t.Text, 12, () => PickRecord(def.Id));
            float half = (w - RowPad * 2f - Fixed.Sum() - ColGap * 4f) / 2f;
            float cx = RowPad;
            Ui.Label(c, "Name", def.Name, cx, 0f, Fixed[0], h, 20, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            cx += Fixed[0] + ColGap;

            string full = def.Format(r.Value);
            string number = full.EndsWith(def.Unit) ? full.Substring(0, full.Length - def.Unit.Length) : full;
            Ui.Label(c, "Value", number, cx, 0f, Fixed[1], h, 56, r.InGame ? _t.AccentText : _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            float nw = Kit.TextWidth(number, 56, FontStyle.Bold, Ui.Num);
            if (def.Unit.Length > 0) Ui.Label(c, "Unit", def.Unit, cx + nw + 2f, h / 2f - 4f, 80f, 28f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            cx += Fixed[1] + ColGap;

            TwoLines(c, "Holder", r.Holder, "Team", r.Team, cx, h, half, 21);
            cx += half + ColGap;
            TwoLines(c, "When", WhenText(r), "Detail", r.Detail, cx, h, half, 22);
            cx += half + ColGap;
            if (r.InGame) Kit.Tag(c, "Tag", mine ? "내 기록" : "게임 속 경신", cx, (h - 30f) / 2f, _t.Me, _t.MeOn, 15, 30f);
        }

        // 굵은 윗줄 + 옅은 아랫줄 (아랫줄이 비면 윗줄만 가운데)
        private void TwoLines(Transform c, string topName, string top, string subName, string sub, float x, float h, float w, int size)
        {
            bool hasSub = !string.IsNullOrEmpty(sub);
            float topH = size + 10f, total = hasSub ? topH + 22f : topH, y0 = (h - total) / 2f;
            // 두 줄 모두 한 줄 고정: 칸보다 길면 글자를 줄인다 (줄이 넘어가면 아래 줄과 겹친다)
            OneLine(c, topName, top, x, y0, w, topH, size, size - 6, _t.Text, FontStyle.Bold);
            OneLine(c, subName, sub ?? "", x, y0 + topH, w, 22f, 15, 11, _t.Sub, FontStyle.Normal);
        }

        private static void OneLine(Transform c, string name, string text, float x, float y, float w, float h, int size, int minSize, Color color, FontStyle style)
        {
            int fit = Kit.FitSize(text, size, minSize, w, style);
            Ui.Label(c, name, text, x, y, w, h, fit, color, TextAnchor.MiddleLeft, style).horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 게임 속 기록은 "2027-28 (시즌 2)", 실제 기록은 시즌·활동 기간 그대로
        public static string WhenText(LeagueRecord r) => r.InGame ? $"{r.When} (시즌 {r.SeasonNumber})" : r.When;

        private void History(Transform content, LeagueRecordBook book, List<RecordDef> defs, float x, float y, float w, float h)
        {
            UnityEngine.UI.Image panel = Ui.Rect(content, "HistoryPanel", x, y, w, h, _t.Panel, 18);
            if (_t.ShadowColor.a > 0f) Kit.Drop(panel, _t.ShadowColor, 8f);
            Transform c = panel.transform;
            const float pad = 20f;
            Ui.Label(c, "Title", "경신 이력", pad + 4f, pad, w - pad * 2f, 34f, 24, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            RecordDef pickedDef = _picked == null ? null : defs.FirstOrDefault(d => d.Id == _picked);
            string sub = pickedDef == null ? "이 탭의 기록이 바뀐 순간 · 줄을 누르면 그 기록만" : $"{ScopeName(pickedDef.Scope)} {pickedDef.Name} 기록이 바뀐 순간 · 최근 것부터";
            Ui.Label(c, "Sub", sub, pad + 4f, pad + 34f, w - pad * 2f, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);

            var ids = pickedDef == null ? new HashSet<string>(defs.Select(d => d.Id)) : new HashSet<string> { pickedDef.Id };
            List<RecordChange> changes = Enumerable.Reverse(book.History).Where(ch => ids.Contains(ch.Id)).ToList();
            const float top = pad + 66f;
            if (changes.Count == 0)
            {
                string empty = pickedDef == null ? "아직 바뀐 기록이 없습니다. 리그 선수가 실제 NBA 기록을 넘으면 언제 누가 넘었는지 여기에 남습니다."
                    : "이 기록은 아직 바뀐 적이 없습니다. 리그 선수가 넘으면 언제 누가 넘었는지 여기에 남습니다.";
                Ui.Label(c, "Empty", empty, pad + 4f, top, w - pad * 2f - 8f, 60f, 16, _t.Sub);
                return;
            }
            RectTransform list = Kit.Scroll(c, "HistoryList", pad, top, w - pad * 2f, h - top - pad, changes.Count * (CardH + CardGap) - CardGap, _t);
            for (int i = 0; i < changes.Count; i++) Card(list, changes[i], 0f, i * (CardH + CardGap), list.sizeDelta.x, i);
        }

        private void Card(Transform parent, RecordChange ch, float x, float y, float w, int index)
        {
            RecordDef def = NbaRecords.Def(ch.Id);
            Transform card = Ui.Rect(parent, $"Change {index}", x, y, w, CardH, _t.Panel2, 12).transform;
            Ui.Label(card, "When", $"{ch.Current.When} · 시즌 {ch.SeasonNumber}", 16f, 12f, w - 180f, 26f, 18, _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(card, "Record", $"{ScopeName(def.Scope)} {def.Name}", w - 176f, 12f, 160f, 26f, 14, _t.Sub, TextAnchor.MiddleRight);
            // 줄마다 한 줄 고정 (긴 이름 · 상대 팀이면 글자를 줄인다. 두 줄로 넘어가면 아래 "이전" 줄과 겹친다)
            string where = ch.Current.Detail.Length > 0 ? $" · {ch.Current.Detail}" : "";
            string now = $"{ch.Current.Holder} ({ch.Current.Team}) {def.Format(ch.Current.Value)}{where}";
            if (Kit.TextWidth(now, NowMinSize, FontStyle.Bold) > w - 32f) now = $"{ch.Current.Holder} {def.Format(ch.Current.Value)}{where}";   // 그래도 길면 팀 이름을 뺀다
            OneLine(card, "Now", now, 16f, 42f, w - 32f, 26f, 17, 11, _t.Text, FontStyle.Bold);
            OneLine(card, "Before", $"이전: {ch.Previous.Holder} {def.Format(ch.Previous.Value)} ({ch.Previous.When})", 16f, 70f, w - 32f, 22f, 14, 10, _t.Sub, FontStyle.Normal);
        }

        private static string ScopeName(RecordScope scope) => scope switch
        {
            RecordScope.Career => "통산",
            RecordScope.Season => "단일 시즌",
            _ => "한 경기",
        };
    }
}
