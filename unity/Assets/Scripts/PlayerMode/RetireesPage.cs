using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 코트를 떠나는 선수들 (확정 시안 D01-25): FA 시장 뒤, 새 시즌 전에 한 번. 왼쪽 = 명예의 전당 입성 · 스타 은퇴 카드(스크롤),
    // 오른쪽 = 그 밖의 은퇴 전원 표(전성기 종합 순, 스크롤, 팀 마크), 아래 = 안내와 "새 시즌으로"
    public sealed class RetireesPage : IPage
    {
        public const int NotablePeak = 85;   // 전성기 종합 이 이상이거나 MVP면 큰 카드
        public const int MaxCards = 6;
        private const float Left = 40f, Right = 1880f, Top = 26f, Bottom = 1050f, Gap = 16f;
        private const float HeadH = 72f, FootH = 84f, StarsW = 600f, SectionHeadH = 32f;
        private const float CardH = 204f, CardGap = 14f, RowH = 54f, TableHeadH = 30f, PadX = 18f, PadY = 14f;
        private static readonly string[] Heads = { "선수", "포지션", "나이", "전성기 종합", "은퇴 시 종합", "마지막 팀", "" };
        private static readonly float[] Spec = { -1.2f, 50f, 50f, 90f, 96f, -1.4f, 80f };
        private static readonly Color DropColor = new Color32(0xB3, 0x26, 0x1E, 0xFF);   // 전성기에서 내려온 폭 (시안 #B3261E)

        // 은퇴할 때 종합: 이 값이 생기기 전 세이브의 은퇴 선수는 "-"
        public static string FinalText(RetiredPlayer r) => r.FinalOvr > 0 ? r.FinalOvr.ToString() : "-";

        private Shell _shell;
        private Theme _t;

        public static bool IsNotable(RetiredPlayer r) => r.PeakOvr >= NotablePeak || r.Mvps > 0;

        // 큰 카드: 전성기 높은 순 (MVP 많은 순, Id 순)
        public static List<RetiredPlayer> Stars(IReadOnlyList<RetiredPlayer> all) =>
            all.Where(IsNotable).OrderByDescending(r => r.PeakOvr).ThenByDescending(r => r.Mvps).ThenBy(r => r.PlayerId).Take(MaxCards).ToList();

        // 그 밖의 은퇴 (큰 카드에 못 든 선수 전부, 전성기 높은 순)
        public static List<RetiredPlayer> Others(IReadOnlyList<RetiredPlayer> all)
        {
            var stars = new HashSet<int>(Stars(all).Select(r => r.PlayerId));
            return all.Where(r => !stars.Contains(r.PlayerId)).OrderByDescending(r => r.PeakOvr).ThenBy(r => r.PlayerId).ToList();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            PlayerCareerSession p = shell.Player;
            IReadOnlyList<RetiredPlayer> all = p.Data.Retirements;
            Ui.Label(content, "Phase", $"시즌 {p.Year - 1} 오프시즌 · 은퇴 {all.Count}명", Left, Top, 1000f, 22f, 15, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(content, "Title", "코트를 떠나는 선수들", Left, Top + 20f, 1200f, 52f, 43, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);

            float y = Top + HeadH + Gap, footY = Bottom - FootH, h = footY - Gap - y;
            StarsColumn(content, p.League, Stars(all), Left, y, StarsW, h);
            float ox = Left + StarsW + Gap;
            OthersCard(content, p, Others(all), ox, y, Right - ox, h);
            Bar(content, footY);
        }

        public void Finish()
        {
            _shell.Player.SeeRetirees();
            _shell.PlayerContinueOffseason();
        }

        // 왼쪽: 명예의 전당 입성 · 스타 은퇴 큰 카드 (많으면 넘겨 본다)
        private void StarsColumn(Transform content, League league, List<RetiredPlayer> stars, float x, float y, float w, float h)
        {
            string sub = $"전성기 종합 {Ovr.ShownFromRules(HallOfFame.MinPeakOvr)} 이상이거나 MVP · 큰 카드 = 전성기 종합 {NotablePeak} 이상이거나 MVP";
            Kit.Head(content, "StarsHead", "명예의 전당 입성", sub, x, y, w, _t, 22);
            float top = y + SectionHeadH + 12f;
            if (stars.Count == 0)
            {
                Ui.Label(content, "NoStars", "이번 오프시즌에는 큰 은퇴가 없습니다", x, top, w, 30f, 17, _t.Sub);
                return;
            }
            RectTransform list = Kit.Scroll(content, "StarsList", x, top, w, y + h - top, stars.Count * (CardH + CardGap) - CardGap + 8f, _t);
            for (int i = 0; i < stars.Count; i++) StarCard(list, league, stars[i], i, i * (CardH + CardGap), list.sizeDelta.x);
        }

        private void StarCard(Transform parent, League league, RetiredPlayer r, int i, float y, float w)
        {
            UnityEngine.UI.Image card = Ui.Card(parent, $"Star {i}", 0f, y, w, CardH, _t);
            if (r.HallOfFame) Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            _shell.AddPlayerLink(c, r.PlayerId, 0f, 0f, w, CardH);   // 카드를 누르면 선수 정보 (은퇴 선수 화면, 글자보다 먼저 깐다)
            var tags = new List<(string name, string text, Color fill, Color ink)>();
            if (r.HallOfFame) tags.Add(("Hall", "명예의 전당", _t.Me, _t.MeOn));
            if (r.Mvps > 0) tags.Add(("Mvp", $"MVP {r.Mvps}회", _t.Accent, _t.OnAccent));
            if (!r.HallOfFame && r.Mvps == 0) tags.Add(("Star", "스타 은퇴", _t.Panel2, _t.Text));
            float tx = w - PadX;
            for (int k = tags.Count - 1; k >= 0; k--)
            {
                tx -= Kit.TextWidth(tags[k].text, 13, FontStyle.Bold) + 16f;
                Kit.Tag(c, tags[k].name, tags[k].text, tx, PadY + 12f, tags[k].fill, tags[k].ink);
                tx -= 6f;
            }
            Ui.Label(c, "Name", KoreanNames.Of(r.Name), PadX, PadY, tx - PadX - 8f, 48f, 38, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            string info = $"{r.Position} · {r.Age}세 · 마지막 팀 ";
            Ui.Label(c, "Info", info, PadX, PadY + 54f, w, 24f, 16, _t.Sub, TextAnchor.MiddleLeft).horizontalOverflow = HorizontalWrapMode.Overflow;
            float ix = PadX + Kit.TextWidth(info, 16);
            TeamIdentity team = TeamByName(league, r.LastTeam);
            if (team == null) Ui.Label(c, "Team", TeamName(r), ix, PadY + 54f, w - ix - PadX, 24f, 16, _t.Sub, TextAnchor.MiddleLeft);
            else Kit.TeamName(c, "Team", team, TeamName(r), ix, PadY + 54f, 24f, 16, _t.Sub, FontStyle.Normal, 22f, w - ix - PadX - 30f);

            // 페이즈 56 A안: 전성기 종합 · 은퇴 시 종합 · 뛴 시즌 · MVP (카드에는 내려온 폭을 적지 않는다)
            (string k, string v)[] stats = { ("전성기 종합", r.PeakOvr.ToString()), ("은퇴 시 종합", FinalText(r)), ("뛴 시즌", $"{r.Seasons}"), ("MVP", r.Mvps > 0 ? $"{r.Mvps}회" : "-") };
            const float gap = 8f, tileH = 86f;
            float sw = (w - PadX * 2f - gap * (stats.Length - 1)) / stats.Length;
            for (int s = 0; s < stats.Length; s++)
            {
                Kit.Tile(c, $"Stat {s}", stats[s].k, stats[s].v, PadX + s * (sw + gap), CardH - PadY - tileH, sw, tileH, _t, 38);
            }
        }

        // 오른쪽: 그 밖의 은퇴 전원 (스크롤)
        private void OthersCard(Transform content, PlayerCareerSession p, List<RetiredPlayer> others, float x, float y, float w, float h)
        {
            Kit.Head(content, "OthersHead", $"그 밖의 은퇴 · {others.Count}명", "전성기 종합 순 · 은퇴 시 종합 옆 붉은 숫자 = 전성기에서 내려온 폭", x, y, w, _t, 22);
            float top = y + SectionHeadH + 12f;
            Transform c = Ui.Card(content, "Others", x, top, w, y + h - top, _t).transform;
            float ch = y + h - top, tw = w - PadX * 2f;
            if (others.Count == 0)
            {
                Ui.Label(c, "None", "없습니다", PadX, PadY, tw, 26f, 15, _t.Sub);
                return;
            }
            TableHead(c, Columns(tw), PadX, PadY, tw);
            float listTop = PadY + TableHeadH + 3f;
            RectTransform list = Kit.Scroll(c, "OthersList", PadX, listTop, tw, ch - listTop - PadY, others.Count * (RowH + 1f), _t);
            (float x, float w)[] cols = Columns(list.sizeDelta.x);
            string ours = p.Team?.Identity.KoreanName;
            for (int i = 0; i < others.Count; i++) OtherRow(list, p.League, others[i], cols, i, list.sizeDelta.x, ours);
        }

        private void OtherRow(Transform parent, League league, RetiredPlayer r, (float x, float w)[] cols, int i, float w, string ours)
        {
            bool mine = !string.IsNullOrEmpty(ours) && r.LastTeam == ours;
            Transform row = Kit.Row(parent, $"Retiree {i}", 0f, i * (RowH + 1f), w, RowH, i, mine, _t).transform;
            _shell.AddPlayerLink(row, r.PlayerId, 0f, 0f, w, RowH);   // 줄을 누르면 선수 정보
            Cell(row, "Name", KoreanNames.Of(r.Name), cols[0], true);
            Cell(row, "Pos", r.Position.ToString(), cols[1], false);
            Cell(row, "Age", r.Age.ToString(), cols[2], false);
            Cell(row, "Peak", r.PeakOvr.ToString(), cols[3], true);
            // 은퇴 시 종합: 굵은 회색 + 오른쪽에 전성기에서 내려온 폭 (작은 붉은 글씨, 같으면 적지 않는다)
            string final = FinalText(r);
            Ui.Label(row, "Final", final, cols[4].x, 0f, cols[4].w, RowH, 17, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow = HorizontalWrapMode.Overflow;
            int drop = r.FinalOvr > 0 ? r.PeakOvr - r.FinalOvr : 0;
            if (drop > 0)
            {
                float dx = cols[4].x + Kit.TextWidth(final, 17, FontStyle.Bold) + 6f;
                Ui.Label(row, "Drop", $"−{drop}", dx, 0f, cols[4].x + cols[4].w - dx, RowH, 13, DropColor, TextAnchor.MiddleLeft, FontStyle.Bold).horizontalOverflow =
                    HorizontalWrapMode.Overflow;
            }
            TeamIdentity team = TeamByName(league, r.LastTeam);
            if (team == null) Cell(row, "Team", TeamName(r), cols[5], false);
            else Kit.TeamName(row, "Team", team, TeamName(r), cols[5].x, 0f, RowH, 17, _t.Text, FontStyle.Normal, 22f, cols[5].w - 30f);
            if (mine) Kit.Tag(row, "Ours", "우리 팀", cols[6].x, (RowH - 26f) / 2f, _t.Me, _t.MeOn, 14, 26f);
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

        private void Bar(Transform content, float y)
        {
            float w = Right - Left;
            Transform c = Ui.Card(content, "Bar", Left, y, w, FootH, _t).transform;
            Ui.Label(c, "Note", $"큰 카드 = 전성기 종합 {NotablePeak} 이상이거나 MVP · 명예의 전당 = 전성기 종합 {Ovr.ShownFromRules(HallOfFame.MinPeakOvr)} 이상이거나 MVP",
                PadX + 6f, 0f, w - 340f, FootH, 16, _t.Text, TextAnchor.MiddleLeft);
            Kit.Primary(c, "Finish", "새 시즌으로 ▶", w - 16f - 280f, (FootH - 60f) / 2f - 2f, 280f, 60f, _t, Finish, 20);
        }

        private static string TeamName(RetiredPlayer r) => string.IsNullOrEmpty(r.LastTeam) ? "무소속" : r.LastTeam;

        // 리그에서 한글 팀 이름으로 팀 찾기 (못 찾으면 null)
        private static TeamIdentity TeamByName(League league, string name)
        {
            if (league == null || string.IsNullOrEmpty(name)) return null;
            return league.Teams.Select(t => t.Identity).FirstOrDefault(i => i.KoreanName == name)
                ?? league.Teams.Select(t => t.Identity).FirstOrDefault(i => name.StartsWith(i.KoreanName) || i.KoreanName.StartsWith(name));
        }
    }
}
