using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 선수 검색 · 결과 카드 (시안 P73): 표 머리 선수 · 지금 팀 · 포지션 · 나이 · 종합, 줄 높이 56 · 사이 3, 종합 높은 순.
    // 검색어와 맞는 글자는 옅은 금색 바탕, 내 선수 줄은 옅은 금색 + 금색 테두리 + "나". 은퇴 선수는 아래에 묶음(줄 높이 50).
    // 길면 카드 안에서 스크롤하고 아래 가운데 먹색 알약 "↓ 아래로 더 있다 · N명 중 M명". 처음(아무것도 안 적음)은 안내 카드, 0명이면 가운데 안내
    public sealed partial class PlayerSearchPage
    {
        private const float CardPad = 18f, HeadY = 14f, HeadH = 32f, ListY = 52f, ListBottomPad = 20f;
        private const float RowH = 56f, RowPitch = 59f, RetiredRowH = 50f, RetiredPitch = 53f, RetiredHeadH = 34f;
        private const float MorePillRoom = 52f;   // 목록이 넘칠 때 카드 아래 "아래로 더 있다" 알약 자리
        private static readonly string[] Heads = { "선수", "지금 팀", "포지션", "나이", "종합" };
        private static readonly float[] Cols = { 24f, 470f, 960f, 1090f, 1210f };
        private const int ColName = 0, ColTeam = 1, ColPos = 2, ColAge = 3, ColOvr = 4;
        private static readonly Color MatchFill = Theme.Hex("#F7DE9A");   // 이름 속 검색어 바탕
        private static readonly Color FaFill = Theme.Hex("#DDF1E8");       // "FA" 꼬리표

        private void Guide(Transform parent)
        {
            Transform c = Ui.Card(parent, "SearchGuide", L, GuideY, W, GuideH, _t).transform;
            Ui.Label(c, "Title", "이름의 일부를 적으면 그 글자가 들어간 선수가 모두 나옵니다", 48f, 40f, W - 96f, 36f, 26, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Text body = Ui.Label(c, "Body",
                "예: <b>조던</b> → 성이든 이름이든 '조던'이 들어간 선수가 모두\n" +   // 실제 선수 이름을 예로 들지 않는다 (공개판 소스에도 남는다)
                "지금 어느 팀에 있는지, 포지션 · 나이 · 종합이 함께 나오고, 줄을 누르면 선수 정보로 갑니다.\n" +
                "이름을 적지 않고 <b>포지션 · 종합</b>만 골라도 찾을 수 있습니다 (예: PG + 종합 90 이상).\n" +
                "FA 선수도 나옵니다. 은퇴한 선수는 이름을 적은 뒤 \"은퇴 선수도 보기\"를 켜면 나옵니다.",
                48f, 92f, W - 96f, GuideH - 120f, 18, _t.Sub);
            body.lineSpacing = 1.35f;
        }

        private void Empty(Transform parent)
        {
            Transform c = Ui.Card(parent, "SearchEmpty", L, ResultsY, W, ResultsBottom - ResultsY, _t).transform;
            string q = _query.Trim();
            string title = q.Length > 0 ? $"\"{q}\"{Josa.Of(q, "이", "가").Substring(q.Length)} 들어간 선수가 없습니다" : "조건에 맞는 선수가 없습니다";
            var lines = new List<string>();
            if (q.Length > 1) lines.Add($"글자를 줄여 다시 찾아 보세요 (예: {q} → {q.Substring(0, 1)}).");
            if (HasCondition) lines.Add("조건을 풀어 다시 찾아 보세요.");
            else if (q.Length > 0 && !_showRetired) lines.Add("은퇴한 선수를 찾는다면 \"은퇴 선수도 보기\"를 켜 주세요.");
            Ui.Label(c, "Title", title, 0f, 70f, W, 44f, 30, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            Text sub = Ui.Label(c, "Body", string.Join("\n", lines), 0f, 128f, W, 90f, 18, _t.Sub, TextAnchor.UpperCenter);
            sub.lineSpacing = 1.35f;
        }

        private void Results(Transform parent, IReadOnlyList<Player> active, IReadOnlyList<FoundRetired> retired)
        {
            float cardH = ResultsBottom - ResultsY;
            Transform c = Ui.Card(parent, "SearchResults", L, ResultsY, W, cardH, _t).transform;
            float tw = W - CardPad * 2f;
            TableHead(c, tw);

            float retiredTop = active.Count * RowPitch + (active.Count > 0 ? 14f : 0f);
            float retiredRowsTop = retiredTop + RetiredHeadH + 4f;
            float total = retired.Count == 0 ? active.Count * RowPitch : retiredRowsTop + retired.Count * RetiredPitch;
            float listH = cardH - ListY - ListBottomPad;
            bool more = total > listH + 0.5f;
            if (more) listH = cardH - ListY - MorePillRoom;   // 알약은 목록 아래 빈자리에 (줄 글자를 가리지 않게)
            RectTransform list = Kit.Scroll(c, "SearchScroll", CardPad, ListY, tw, listH, total, _t);
            float w = list.sizeDelta.x;
            League league = _shell.Player.League;
            int me = _shell.Player.MyId;
            for (int i = 0; i < active.Count; i++) Row(list, active[i], league.TeamOf(active[i].Id), i * RowPitch, w, i, active[i].Id == me);
            if (retired.Count > 0)
            {
                Ui.Rect(list, "RetiredLine", 0f, retiredTop, w, 2f, _t.Line2).raycastTarget = false;
                Ui.Label(list, "RetiredHead", $"은퇴한 선수 {retired.Count}명", 0f, retiredTop, w, RetiredHeadH, 15, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
                for (int i = 0; i < retired.Count; i++) RetiredRow(list, retired[i], retiredRowsTop + i * RetiredPitch, w, i);
            }
            if (!more) return;
            int visible = 0;   // 처음 화면에 다 보이는 줄 수
            for (int i = 0; i < active.Count; i++) visible += i * RowPitch + RowH <= listH ? 1 : 0;
            for (int i = 0; i < retired.Count; i++) visible += retiredRowsTop + i * RetiredPitch + RetiredRowH <= listH ? 1 : 0;
            MoreBelow(c, list, cardH, active.Count + retired.Count, visible);
        }

        private void TableHead(Transform card, float w)
        {
            RectTransform head = Ui.Box(card, "TableHead", CardPad, HeadY, w, HeadH + 2f);
            for (int i = 0; i < Heads.Length; i++)
                Ui.Label(head, $"Col {Heads[i]}", Heads[i], Cols[i], 0f, 160f, HeadH, 13, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Rect(head, "Line", 0f, HeadH, w, 2f, _t.Line2);
        }

        // 지금 리그 선수 한 줄. 줄 어디를 눌러도 선수 정보 (투명 버튼을 맨 위에 덮는다)
        private void Row(Transform list, Player p, Team team, float y, float w, int index, bool isMe)
        {
            Transform r = Kit.Row(list, $"Found {p.Id}", 0f, y, w, RowH, index, isMe, _t).transform;
            float nameW = Name(r, p.KoreanName, RowH, 20);
            if (isMe) Kit.MeTag(r, Cols[ColName] + nameW + 8f, (RowH - 22f) / 2f, _t, 14);
            float tx = Cols[ColTeam];
            if (team != null) Kit.TeamName(r, "Team", team.Identity, team.Identity.KoreanName, tx, 0f, RowH, 18, _t.Text, FontStyle.Normal, 26f, Cols[ColPos] - tx - 50f);
            else
            {
                tx += Kit.Tag(r, "FaTag", "FA", tx, (RowH - 26f) / 2f, FaFill, FixedPalette.Good, 15, 26f) + 10f;
                Ui.Label(r, "Team", "소속 팀 없음", tx, 0f, 200f, RowH, 18, _t.Sub, TextAnchor.MiddleLeft);
            }
            Ui.Label(r, "Pos", p.Primary.ToString(), Cols[ColPos], 0f, 100f, RowH, 18, _t.Text, TextAnchor.MiddleLeft);
            Ui.Label(r, "Age", p.Age.ToString(), Cols[ColAge], 0f, 100f, RowH, 18, _t.Text, TextAnchor.MiddleLeft);
            Ui.Label(r, "Ovr", p.DisplayOvr.ToString(), Cols[ColOvr], 0f, 100f, RowH, 28, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            InfoLink(r, w, RowH);
            _shell.AddPlayerLink(r, p.Id, 0f, 0f, w, RowH);
        }

        // 은퇴 선수 한 줄: 명예의 전당 · 은퇴 기록은 누르면 선수 정보, 이름 장부에만 남은 선수는 누를 수 없다
        private void RetiredRow(Transform list, FoundRetired f, float y, float w, int index)
        {
            Transform r = Kit.Row(list, $"Retired {f.PlayerId}", 0f, y, w, RetiredRowH, index, false, _t).transform;
            Name(r, f.KoreanName, RetiredRowH, 19);
            float x = Cols[ColTeam];
            if (f.Kind == RetiredKind.HallOfFame)
                x += Kit.Tag(r, "HallTag", "명예의 전당", x, (RetiredRowH - 24f) / 2f, FixedPalette.Gold, FixedPalette.OnGold, 14, 24f) + 10f;
            Ui.Label(r, "Note", RetiredNote(f), x, 0f, w - x - 150f, RetiredRowH, 17, _t.Sub, TextAnchor.MiddleLeft)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            if (f.Kind == RetiredKind.NameOnly) return;
            InfoLink(r, w, RetiredRowH);
            _shell.AddPlayerLink(r, f.PlayerId, 0f, 0f, w, RetiredRowH);
        }

        // "마지막 팀 디트로이트 모터스 · 시즌 3 은퇴 · 최고 종합 88" (모르는 칸은 뺀다) / "리그를 떠난 선수 · 기록이 남아 있지 않다"
        public static string RetiredNote(FoundRetired f)
        {
            if (f.Kind == RetiredKind.NameOnly) return "리그를 떠난 선수 · 기록이 남아 있지 않습니다";
            var parts = new List<string>();
            if (f.Legend) parts.Add("구단 전설");
            if (!string.IsNullOrEmpty(f.LastTeam)) parts.Add($"마지막 팀 {f.LastTeam}");
            if (f.RetiredSeason > 0) parts.Add($"시즌 {f.RetiredSeason} 은퇴");
            if (f.PeakOvr > 0) parts.Add($"최고 종합 {f.PeakOvr}");
            return string.Join(" · ", parts);
        }

        // 이름 (검색어와 맞는 글자에 옅은 금색 바탕). 그린 이름 폭을 돌려준다
        private float Name(Transform r, string name, float h, int size)
        {
            float x = Cols[ColName];
            string q = _query.Trim();
            int at = q.Length > 0 ? name.IndexOf(q, System.StringComparison.Ordinal) : -1;
            if (at >= 0)
            {
                float before = Kit.TextWidth(name.Substring(0, at), size, FontStyle.Bold);
                float match = Kit.TextWidth(q, size, FontStyle.Bold);
                Ui.Rect(r, "Match", x + before - 2f, (h - size - 10f) / 2f, match + 4f, size + 10f, MatchFill, 4).raycastTarget = false;
            }
            Ui.Label(r, "Name", name, x, 0f, Cols[ColTeam] - x - 20f, h, size, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            return Kit.TextWidth(name, size, FontStyle.Bold);
        }

        private void InfoLink(Transform r, float w, float h) =>
            Ui.Label(r, "Info", "선수 정보 ›", w - 22f - 140f, 0f, 140f, h, 16, _t.Sub, TextAnchor.MiddleRight, FontStyle.Bold);

        // 아래 가운데 먹색 알약. 맨 아래까지 내리면 숨긴다
        private void MoreBelow(Transform card, RectTransform list, float cardH, int total, int visible)
        {
            string text = $"↓ 아래로 더 있다 · {total}명 중 {visible}명";
            float pw = Kit.TextWidth(text, 14, FontStyle.Bold) + 32f;
            Image pill = Ui.Rect(card, "MoreBelow", (W - pw) / 2f, cardH - 11f - 30f, pw, 30f, FixedPalette.Ink, 15);
            pill.raycastTarget = false;
            Ui.Label(pill.transform, "Text", text, 0f, 0f, pw, 30f, 14, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            ScrollRect scroll = list.GetComponentInParent<ScrollRect>();
            if (scroll != null) scroll.onValueChanged.AddListener(v => pill.gameObject.SetActive(v.y > 0.01f));
        }
    }
}
