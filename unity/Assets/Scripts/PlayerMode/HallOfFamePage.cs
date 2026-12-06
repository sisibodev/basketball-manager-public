using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Unity.Share;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 명예의 전당 (확정 시안 D01-22): 최고 종합 87 이상이거나 MVP를 받고 은퇴한 선수 전원을 화면 전체 폭 표로 (최근 은퇴 순, 스크롤).
    // 실제 리그는 "구단 전설" 탭이 더 있다: 팩의 영구결번·리그 지배 선수를 동부/서부 구단 카드로 (가상 리그는 탭 없이 은퇴 선수만)
    // 2026-11-16 (확정 시안 P56Hall): 마지막 열 "환생 · 지금 있는 팀". 환생해 지금 뛰는 선수 줄은 옅은 금색 + 금색 테두리,
    // 금색 꼬리표 ▶ 지금 팀 · "19세 · 종합 71" · "선수 정보 ›"(줄을 누르면 선수 정보). 다시 은퇴했으면 회색 꼬리표 + "다시 은퇴 · 시즌 n"
    public sealed class HallOfFamePage : IPage
    {
        public enum Tab { Retired, Legends }

        private const float RowH = 56f, TableHeadH = 30f, PadX = 18f, PadY = 14f, TabH = 40f;
        private const int TabFont = 16;
        private const int CardCols = 3, CardRows = 5;
        private const float CardGapX = 16f, CardGapY = 12f, LegendRowH = 28f;
        private static readonly string[] Heads = { "선수", "마지막 팀", "최고 종합", "MVP", "올스타", "시즌", "은퇴", "환생 · 지금 있는 팀" };
        private static readonly float[] Spec = { -2.9f, -3.3f, 96f, 80f, 100f, 70f, 100f, -5.8f };   // 2026-11-16 시안 P60Marks ④: MVP 다음에 "올스타" 열 ("★ N회")
        private static readonly Color RetiredTag = Theme.Hex("#DDD9D2");   // 다시 은퇴한 환생 선수의 회색 꼬리표

        private Shell _shell;
        private Theme _t;
        private Tab _tab;
        private bool _west;

        public void Pick(Tab tab)
        {
            UiSound.MarkSelect();
            _tab = tab;
            _shell?.Rebuild();
        }

        public void PickConference(bool west)
        {
            UiSound.MarkSelect();
            _west = west;
            _shell?.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            List<HallEntry> hall = shell.Player.League.HallOfFame;
            List<HallEntry> retired = hall.Where(e => !e.Legend).ToList();
            List<HallEntry> legends = hall.Where(e => e.Legend).ToList();
            bool hasLegends = legends.Count > 0;
            if (!hasLegends) _tab = Tab.Retired;

            const float left = Shell.PlayerLeft, top = Shell.PlayerTop;
            float w = Shell.PlayerRight - left;
            Ui.Label(content, "Help", Criteria(_tab), left, top, w * 0.6f, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(content, "Title", "명예의 전당", left, top + 20f, w * 0.5f, 48f, 40, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            bool legendTab = _tab == Tab.Legends;
            const float tileW = 120f;
            Kit.Tile(content, "Count", legendTab ? "전설" : "모두", $"{(legendTab ? legends.Count : retired.Count)}명", Shell.PlayerRight - tileW, top, tileW, 68f, _t, 29);
            if (hasLegends) TabBars(content, Shell.PlayerRight - tileW - 16f, top + 68f - TabH - Kit.TabBarPad * 2f);

            float y = top + 68f + 18f, h = Shell.PlayerBottom - y;
            if (legendTab) Legends(content, legends, left, y, w, h);
            else Retired(content, retired, left, y, w, h);
        }

        // 화면 위 설명: 누가 오르는지만 (환생 안내는 두지 않는다)
        private static string Criteria(Tab tab) => tab == Tab.Legends
            ? "구단의 영구결번이거나 리그를 지배했던 옛 선수"
            : $"최고 종합 {Ovr.ShownFromRules(HallOfFame.MinPeakOvr)} 이상이거나 MVP를 받고 은퇴한 선수";

        // 환생이 꺼져 있으면 확률 대신 꺼져 있다고 알린다 (설정에서 다시 켤 수 있다)
        public static string HelpText(Tab tab, bool rebirth)
        {
            string who = Criteria(tab);
            if (!rebirth) return $"{who} · 환생이 꺼져 있어 신인으로 돌아오지 않습니다 (설정에서 켤 수 있습니다)";
            return tab == Tab.Legends
                ? $"{who} · 첫 오프시즌부터 환생 후보가 되고, 한 명이 19세 신인으로 돌아올 확률은 환생이 없던 오프시즌마다 {HallOfFame.RebirthPityStepBp / 100}%씩 오릅니다"
                : $"{who} · 한 명이 19세 신인으로 돌아올 확률은 환생이 없던 오프시즌마다 {HallOfFame.RebirthPityStepBp / 100}%씩 오릅니다";
        }

        // 은퇴 선수 · 구단 전설 탭 (오른쪽 끝 right에서 왼쪽으로), 구단 전설이면 그 왼쪽에 동부 · 서부
        private void TabBars(Transform content, float right, float y)
        {
            string[] tabs = { "은퇴 선수", "구단 전설" };
            float x = right - TabsWidth(tabs);
            Kit.Tabs(content, "HallTabs", x, y, tabs, (int)_tab, _t, i => Pick((Tab)i), TabH, TabFont);
            Rename(content.Find("HallTabs"), new[] { $"HallTab {Tab.Retired}", $"HallTab {Tab.Legends}" });
            if (_tab != Tab.Legends) return;
            string[] confs = { "동부", "서부" };
            float cx = x - 12f - TabsWidth(confs);
            Kit.Tabs(content, "HallConfs", cx, y, confs, _west ? 1 : 0, _t, i => PickConference(i == 1), TabH, TabFont);
            Rename(content.Find("HallConfs"), confs.Select(c => $"HallConf {c}").ToArray());
        }

        private static float TabsWidth(IReadOnlyList<string> labels) =>
            Kit.TabBarPad * 2f + labels.Sum(l => Kit.TextWidth(l, TabFont, FontStyle.Bold) + 32f) + 4f * (labels.Count - 1);

        private static void Rename(Transform bar, IReadOnlyList<string> names)
        {
            if (bar == null) return;
            for (int i = 0; i < names.Count && i < bar.childCount; i++) bar.GetChild(i).name = names[i];
        }

        private void Retired(Transform content, List<HallEntry> retired, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "HallList", x, y, w, h, _t).transform;
            Kit.Head(c, "Head", "입성한 선수", "최근 은퇴 순 · 환생한 선수는 지금 있는 팀이 함께 나옵니다 · 줄을 누르면 선수 정보", PadX, PadY, w - PadX * 2f, _t, 18);
            float tw = w - PadX * 2f, top = PadY + 38f;
            if (retired.Count == 0)
            {
                Ui.Label(c, "Empty", "아직 명예의 전당에 오른 선수가 없습니다. 슈퍼스타가 은퇴하면 이곳에 오릅니다.", PadX, top, tw, 30f, 17, _t.Sub);
                return;
            }
            TableHead(c, Columns(tw), PadX, top, tw);
            float listTop = top + TableHeadH + 3f;
            List<HallEntry> shown = Enumerable.Reverse(retired).ToList();
            RectTransform list = Kit.Scroll(c, "HallScroll", PadX, listTop, tw, h - listTop - PadY, shown.Count * (RowH + 1f), _t);
            (float x, float w)[] cols = Columns(list.sizeDelta.x);
            League league = _shell.Player.League;
            for (int i = 0; i < shown.Count; i++) Row(list, shown[i], league, cols, i * (RowH + 1f), list.sizeDelta.x, i);
        }

        // 환생 상태: 지금 뛴다(줄 강조) · 다시 은퇴 · 환생했지만 선수를 못 찾음 · 환생 전
        public enum RebornState { None, Active, Retired, Unknown }

        public static RebornState StateOf(League league, HallEntry e, out Player rookie)
        {
            rookie = HallOfFame.RebornPlayer(league, e);
            if (!e.Reborn) return RebornState.None;
            if (e.ReRetiredSeason > 0) return RebornState.Retired;
            return rookie != null ? RebornState.Active : RebornState.Unknown;
        }

        private void Row(Transform parent, HallEntry e, League league, (float x, float w)[] cols, float y, float w, int index)
        {
            RebornState state = StateOf(league, e, out Player rookie);
            bool live = state == RebornState.Active;
            UnityEngine.UI.Image bg = Kit.Row(parent, $"Hall {index}", 0f, y, w, RowH, index, false, _t);
            if (live)
            {
                bg.color = FixedPalette.PickedRow;
                Ui.Border(bg, FixedPalette.Gold, FixedPalette.PickedBorder);
            }
            Transform r = bg.transform;
            // 줄 어디를 눌러도 선수 정보 (글자보다 먼저 그려 아래에 깐다): 환생해 뛰는 신인이면 그 신인, 아니면 명예의 전당 정보
            _shell.AddPlayerLink(r, live ? rookie.Id : e.PlayerId, 0f, 0f, w, RowH);
            Cell(r, "Name", e.KoreanName, cols[0], true);
            SharedTags.Draw(r, league, e.PlayerId, cols[0].x + Kit.TextWidth(e.KoreanName, 17, FontStyle.Bold) + 8f, (RowH - 24f) / 2f, 14, 24f);   // 작업 69
            TeamIdentity team = TeamByName(league, e.LastTeam);
            if (team == null) Cell(r, "Team", e.LastTeam, cols[1], false);
            else Kit.TeamName(r, "Team", team, e.LastTeam, cols[1].x, 0f, RowH, 17, _t.Text, FontStyle.Normal, 22f, cols[1].w - 30f);
            Cell(r, "Peak", Ovr.ShownFromRules(e.PeakOvr).ToString(), cols[2], true);
            Cell(r, "Mvp", e.Mvps > 0 ? $"{e.Mvps}회" : "-", cols[3], false);
            AllStarCell(r, e.AllStars, cols[4]);
            Cell(r, "Seasons", e.Seasons.ToString(), cols[5], false);
            Cell(r, "Retired", $"시즌 {e.RetiredSeason}", cols[6], false);
            if (state != RebornState.None) RebornCell(r, e, state, rookie, league, cols[7]);
        }

        // 올스타 열: 금색 ★ + "N회" (굵게). 한 번도 없으면 "-"
        private void AllStarCell(Transform r, int count, (float x, float w) col)
        {
            if (count <= 0)
            {
                Cell(r, "AllStars", "-", col, false);
                return;
            }
            Ui.Label(r, "AllStarStar", AllStarStyle.StarMark, col.x, 0f, 24f, RowH, 18, AllStarStyle.Star, TextAnchor.MiddleLeft);
            float sw = Kit.TextWidth(AllStarStyle.StarMark, 18) + 6f;
            Cell(r, "AllStars", $"{count}회", (col.x + sw, col.w - sw), true);
        }

        // 마지막 열: 꼬리표 + (지금 뛰면) ▶ 팀 마크 · 팀 이름 · 나이와 종합 · 오른쪽 끝 "선수 정보 ›" / (다시 은퇴면) "다시 은퇴 · 시즌 n"
        private void RebornCell(Transform r, HallEntry e, RebornState state, Player rookie, League league, (float x, float w) col)
        {
            bool live = state != RebornState.Retired;
            float x = col.x;
            x += Kit.Tag(r, "Reborn", RebornTag, x, (RowH - 26f) / 2f, live ? FixedPalette.Gold : RetiredTag, live ? FixedPalette.OnGold : FixedPalette.SubText, 14, 26f) + 10f;
            if (state == RebornState.Retired)
            {
                Small(r, "RebornNow", $"다시 은퇴 · 시즌 {e.ReRetiredSeason}", x, col.x + col.w - x);
                return;
            }
            if (state != RebornState.Active) return;
            const float linkW = 96f;
            float right = col.x + col.w;
            Ui.Label(r, "RebornInfo", "선수 정보 ›", right - linkW, 0f, linkW, RowH, 17, FixedPalette.Text, TextAnchor.MiddleRight, FontStyle.Bold);
            x += Small(r, "RebornArrow", "▶", x, 20f) + 6f;
            Team now = league.TeamOf(rookie.Id);
            if (now == null) x += Small(r, "RebornTeam", "FA", x, 60f) + 10f;
            else
            {
                // 팀 이름은 남는 폭에 맞춰 글자를 줄인다 (2026-11-18 사용자: "필라델피아 세븐티식서스"가 나이 · 종합과 겹쳤다)
                string age = $"{rookie.Age}세 · 종합 {rookie.DisplayOvr}";
                float nameW = Mathf.Max(40f, right - linkW - x - 28f - 8f - Kit.TextWidth(age, 15) - 18f);
                string name = now.Identity.KoreanName;
                x += Kit.TeamName(r, "RebornTeam", now.Identity, name, x, 0f, RowH, Kit.FitSize(name, 17, 12, nameW), FixedPalette.Text, FontStyle.Bold, 28f, nameW) + 10f;
            }
            Small(r, "RebornAge", $"{rookie.Age}세 · 종합 {rookie.DisplayOvr}", x, Mathf.Max(0f, right - linkW - x));
        }

        public const string RebornTag = "환생";   // 2026-11-18 사용자: "신인으로 환생"은 다 아는 말이라 줄인다

        // 보조 글 (15, 옅은 색). 그린 글자 폭을 돌려준다
        private float Small(Transform r, string name, string text, float x, float w)
        {
            Ui.Label(r, name, text, x, 0f, w, RowH, 15, FixedPalette.SubText, TextAnchor.MiddleLeft).horizontalOverflow = HorizontalWrapMode.Overflow;
            return Kit.TextWidth(text, 15);
        }

        private void Cell(Transform row, string name, string text, (float x, float w) col, bool bold) =>
            Ui.Label(row, name, text, col.x, 0f, col.w, RowH, 17, _t.Text, TextAnchor.MiddleLeft, bold ? FontStyle.Bold : FontStyle.Normal).horizontalOverflow =
                HorizontalWrapMode.Overflow;

        // 칸 나누기: 양수 = 고정 폭, 음수 = 남는 폭의 비율. 줄 안쪽 여백 10, 칸 사이 8
        private static (float x, float w)[] Columns(float width)
        {
            const float gap = 8f, pad = 10f;
            float fixedW = Spec.Where(s => s >= 0f).Sum(), fr = -Spec.Where(s => s < 0f).Sum();
            float free = Mathf.Max(0f, width - pad * 2f - gap * (Spec.Length - 1) - fixedW);
            var cols = new (float x, float w)[Spec.Length];
            float cx = pad;
            for (int i = 0; i < Spec.Length; i++)
            {
                float cw = Spec[i] >= 0f ? Spec[i] : free * -Spec[i] / fr;
                cols[i] = (cx, cw);
                cx += cw + gap;
            }
            return cols;
        }

        private void TableHead(Transform parent, (float x, float w)[] cols, float x, float y, float w)
        {
            RectTransform head = Ui.Box(parent, "TableHead", x, y, w, TableHeadH + 2f);
            for (int i = 0; i < Heads.Length; i++)
            {
                if (Heads[i].Length > 0) Ui.Label(head, $"Col {Heads[i]}", Heads[i], cols[i].x, 0f, cols[i].w, TableHeadH, 13, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(head, "Line", 0f, TableHeadH, w, 2f, _t.Line2);
        }

        // 리그에서 한글 팀 이름으로 팀 찾기 (못 찾으면 null)
        private static TeamIdentity TeamByName(League league, string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            return league.Teams.Select(t => t.Identity).FirstOrDefault(i => i.KoreanName == name)
                ?? league.Teams.Select(t => t.Identity).FirstOrDefault(i => name.StartsWith(i.KoreanName) || i.KoreanName.StartsWith(name));
        }

        // 구단 전설: 지금 고른 컨퍼런스의 구단마다 카드 하나 (리그 팀 순서), 카드 안은 최고 종합 순
        private void Legends(Transform content, List<HallEntry> legends, float x, float y, float w, float h)
        {
            var league = _shell.Player.League;
            Conference conf = _west ? Conference.West : Conference.East;
            List<Team> teams = league.Teams.Where(team => team.Identity.Conference == conf && legends.Any(e => e.LastTeam == team.Identity.KoreanName)).ToList();
            if (teams.Count == 0)
            {
                Ui.Label(content, "Empty", "이 컨퍼런스에는 구단 전설이 없습니다.", x, y, w, 30f, 18, _t.Sub);
                return;
            }
            float cardW = (w - (CardCols - 1) * CardGapX) / CardCols;
            float cardH = (h - 6f - (CardRows - 1) * CardGapY) / CardRows;
            for (int i = 0; i < teams.Count && i < CardCols * CardRows; i++)
            {
                List<HallEntry> mine = legends.Where(e => e.LastTeam == teams[i].Identity.KoreanName)
                    .OrderByDescending(e => e.PeakOvr).ThenByDescending(e => e.Mvps).ToList();
                TeamCard(content, teams[i], mine, x + (i % CardCols) * (cardW + CardGapX), y + (i / CardCols) * (cardH + CardGapY), cardW, cardH);
            }
        }

        private void TeamCard(Transform parent, Team team, List<HallEntry> legends, float x, float y, float w, float h)
        {
            UnityEngine.UI.Image card = Ui.Card(parent, $"Legends {team.Identity.Abbr}", x, y, w, h, _t);
            if (legends.Any(e => e.Reborn)) Ui.Border(card, FixedPalette.Gold, 2f);
            Transform c = card.transform;
            Kit.TeamName(c, "Team", team.Identity, team.Identity.KoreanName, 16f, 8f, 32f, 17, _t.Text, FontStyle.Bold, 28f, w - 60f);
            for (int i = 0; i < legends.Count; i++)
            {
                HallEntry e = legends[i];
                float ry = 46f + i * LegendRowH;
                if (ry + LegendRowH > h) break;
                Transform r = Ui.Box(c, $"Legend {i}", 0f, ry, w, LegendRowH);
                _shell.AddPlayerLink(r, e.PlayerId, 0f, 0f, 316f, LegendRowH);   // 이름을 누르면 전설 정보 (2026-11-17 사용자)
                Ui.Label(r, "Name", e.KoreanName, 16f, 0f, 224f, LegendRowH, 16, _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold);   // 누를 수 있는 이름은 강조 글자색
                Ui.Label(r, "Peak", $"최고 {Ovr.ShownFromRules(e.PeakOvr)}", 242f, 0f, 74f, LegendRowH, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                if (e.Mvps > 0) Ui.Label(r, "Mvp", $"MVP {e.Mvps}회", 318f, 0f, 76f, LegendRowH, 14, _t.Sub, TextAnchor.MiddleLeft);
                if (e.Reborn) Kit.Tag(r, "Reborn", RebornTag, w - 16f - Kit.TextWidth(RebornTag, 12, FontStyle.Bold) - 20f, 3f, e.ReRetiredSeason > 0 ? RetiredTag : FixedPalette.Gold,
                    e.ReRetiredSeason > 0 ? FixedPalette.SubText : FixedPalette.OnGold, 12, LegendRowH - 6f);
            }
        }
    }
}
