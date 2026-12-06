using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Unity.Share;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 신인 드래프트 결과 (확정 시안 D04-11, A 배치): 새 시즌 전 FA 시장 앞에 한 번. 위 = 짙은 머리 판,
    // 왼쪽 = 우리 팀에 온 신인(짙은 판), 오른쪽 = 잠재력 상위 5명이 간 팀, 아래 = 안내와 다음 버튼
    public sealed class DraftResultsPage : IPage
    {
        public const int Prospects = 5;
        private const int MaxMine = 3;
        private const float Left = 40f, Right = 1880f, TopY = 24f, Bottom = 1052f, Gap = 18f;
        private const float HeadH = 108f, FootH = 84f, MineW = 760f, ColGap = 20f, MineCardMaxH = 340f, RowGap = 10f;

        private Shell _shell;
        private Theme _t;

        // 우리 팀 지명 (지명 순)
        public static List<DraftResult> Mine(IReadOnlyList<DraftResult> all, int teamId) =>
            all.Where(r => teamId >= 0 && r.TeamId == teamId).OrderBy(r => r.Pick).ToList();

        // 기대주: 잠재력 높은 5명을 골라 (같으면 먼저 뽑힌 쪽) 지명 순으로 보여 준다
        public static List<DraftResult> Top(IReadOnlyList<DraftResult> all) =>
            all.OrderByDescending(r => r.Potential).ThenBy(r => r.Pick).Take(Prospects).OrderBy(r => r.Pick).ToList();

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _t = shell.T;
            PlayerCareerSession p = shell.Player;
            IReadOnlyList<DraftResult> all = p.Data.DraftResults;
            Transform head = DarkHeader(content, "Header", Left, TopY, Right - Left, HeadH);
            Ui.Label(head, "Phase", $"시즌 {p.Year - 1} 오프시즌 · 드래프트", 32f, 18f, 1000f, 22f, 15, _t.SideText, TextAnchor.MiddleLeft);
            Ui.Label(head, "Title", "신인 드래프트 결과", 32f, 38f, 1200f, 54f, 44, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);

            float y = TopY + HeadH + Gap, footY = Bottom - FootH, h = footY - Gap - y;
            MinePanel(content, p, Mine(all, p.TeamId), Left, y, MineW, h);
            float rx = Left + MineW + ColGap;
            ProspectPanel(content, p, Top(all), rx, y, Right - rx, h);
            Bar(content, p, all.Count, footY);
        }

        // 다음 오프시즌 화면으로 (FA 시장 → 은퇴 선수 → 내 선수 홈)
        public void Continue()
        {
            _shell.Player.SeeDraft();
            _shell.PlayerContinueOffseason();
        }

        // 짙은 머리 판: 아래 8px 강조색 띠 + 단단한 그림자. 짙은 판을 돌려준다
        private Transform DarkHeader(Transform parent, string name, float x, float y, float w, float h)
        {
            UnityEngine.UI.Image edge = Ui.Rect(parent, name, x, y, w, h, _t.Accent, 18);
            if (_t.ShadowColor.a > 0f) Kit.Drop(edge, _t.ShadowColor, 8f);
            return Ui.Rect(edge.transform, "Face", 0f, 0f, w, h - 8f, _t.Dark, 18).transform;
        }

        private void MinePanel(Transform content, PlayerCareerSession p, List<DraftResult> mine, float x, float y, float w, float h)
        {
            Transform c = PlayerUi.Hero(content, "Mine", x, y, w, h, _t);
            const float padX = 26f, padTop = 24f, padBottom = 26f, mark = 56f;
            float tx = padX;
            if (p.Team != null)
            {
                Kit.Mark(c, "Mark", p.Team.Identity, padX, padTop, mark);
                tx += mark + 14f;
            }
            Ui.Label(c, "Head", "우리 팀에 온 신인", tx, padTop - 2f, w - tx - padX, 36f, 28, _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Team", p.Team?.Identity.KoreanName ?? "무소속", tx, padTop + 34f, w - tx - padX, 22f, 16, _t.SideText, TextAnchor.MiddleLeft);
            float top = padTop + mark + 14f;
            if (mine.Count == 0)
            {
                Ui.Label(c, "None", "이번 드래프트에서 우리 팀은 신인을 뽑지 않았습니다", padX, top + 10f, w - padX * 2f, 30f, 18, _t.SideText);
                return;
            }
            int shown = Mathf.Min(MaxMine, mine.Count);
            float room = h - top - padBottom - (mine.Count > MaxMine ? 30f : 0f);
            float cardH = Mathf.Min(MineCardMaxH, (room - 14f * (shown - 1)) / shown);
            for (int i = 0; i < shown; i++) MineCard(c, mine[i], i, padX, top + i * (cardH + 14f), w - padX * 2f, cardH);
            if (mine.Count > MaxMine) Ui.Label(c, "More", $"… {mine.Count - MaxMine}명 더", padX, h - padBottom - 24f, w - padX * 2f, 24f, 15, _t.SideText);
        }

        private void MineCard(Transform parent, DraftResult r, int i, float x, float y, float w, float h)
        {
            Transform c = Ui.Rect(parent, $"Rookie {i}", x, y, w, h, _t.DarkCell, 16).transform;
            const float pad = 26f, numW = 110f, numGap = 30f;
            float textW = w - pad * 2f - numW * 2f - numGap * 2f;
            float y0 = (h - 150f) / 2f;
            float tagX = pad;
            tagX += Kit.Tag(c, "Pick", $"{r.Round}라운드 {r.Pick}순위", tagX, y0, _t.Me, _t.MeOn, 16, 28f) + 8f;
            if (r.Reborn) tagX += Kit.Tag(c, "Reborn", "환생", tagX, y0, _t.Accent, _t.OnAccent, 16, 28f) + 8f;
            SharedTags.Draw(c, _shell.Player.League, r.PlayerId, tagX, y0, 16, 28f);   // 작업 69: "{닉네임}의 선수"
            // 이름은 한 줄 고정: 긴 이름(안드레이 키릴렌코)은 글자를 줄인다 (두 줄이 되면 위 꼬리표 · 아래 정보 줄과 겹친다)
            string name = KoreanNames.Of(r.Name);
            Ui.Label(c, "Name", name, pad, y0 + 34f, textW, 54f, Kit.FitSize(name, 46, 26, textW), _t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold)
                .horizontalOverflow = HorizontalWrapMode.Overflow;
            Ui.Label(c, "Info", Info(r), pad, y0 + 94f, textW, 26f, 18, _t.SideText, TextAnchor.MiddleLeft);
            Ui.Label(c, "Strengths", Strengths(r), pad, y0 + 124f, textW, 24f, 16, _t.SideMuted, TextAnchor.MiddleLeft);
            SharedOrigin shared = SharedDraft.OriginOf(_shell.Player.League, r.PlayerId);
            if (shared != null) Ui.Label(c, "SharedLine", SharedTags.DraftLine(shared), pad, y0 + 152f, textW, 40f, 14, SharedTags.SoftText, TextAnchor.UpperLeft);   // 좁으면 두 줄
            float nx = w - pad - numW * 2f - numGap, ny = (h - 108f) / 2f;
            BigNumber(c, "Ovr", "지금 종합", r.Ovr.ToString(), nx, ny, numW, 84, _t.SideText, _t.SideTitle, TextAnchor.UpperCenter);
            BigNumber(c, "Pot", "잠재력", r.Potential.ToString(), nx + numW + numGap, ny, numW, 84, _t.SideText, _t.Me, TextAnchor.UpperCenter);
        }

        private void ProspectPanel(Transform content, PlayerCareerSession p, List<DraftResult> top, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "Prospects", x, y, w, h, _t).transform;
            const float padX = 24f, padTop = 22f, padBottom = 24f;
            string head = $"기대주 {Prospects}명은 어디로";
            Ui.Label(c, "Head", head, padX, padTop, w - padX * 2f, 40f, 28, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float hw = Kit.TextWidth(head, 28, FontStyle.Bold);
            Ui.Label(c, "Sub", "이번 드래프트 잠재력 상위", padX + hw + 14f, padTop + 4f, w - padX * 2f - hw - 14f, 36f, 16, _t.Sub, TextAnchor.MiddleLeft);
            float listTop = padTop + 40f + 12f, rowH = (h - listTop - padBottom - RowGap * (Prospects - 1)) / Prospects;
            for (int i = 0; i < top.Count; i++) ProspectRow(c, p, top[i], i, padX, listTop + i * (rowH + RowGap), w - padX * 2f, rowH);
        }

        private void ProspectRow(Transform parent, PlayerCareerSession p, DraftResult r, int i, float x, float y, float w, float h)
        {
            bool ours = r.TeamId == p.TeamId;
            UnityEngine.UI.Image row = Ui.Rect(parent, $"Prospect {i}", x, y, w, h, ours ? _t.MeRow : _t.Panel2, 14);
            if (ours) Ui.Border(row, _t.Me, 2f);
            Transform c = row.transform;
            const float padL = 22f, padR = 26f, gap = 16f, pickW = 70f, markS = 64f, numW = 110f;
            Ui.Label(c, "PickNo", $"#{r.Pick}", padL, 0f, pickW, h, 40, _t.AccentText, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            float mx = padL + pickW + gap, tx = mx + markS + gap, textW = w - tx - padR - numW * 2f - gap * 2f;
            SharedOrigin shared = SharedDraft.OriginOf(p.League, r.PlayerId);
            bool rebornLine = r.Reborn || shared != null;
            float blockH = 20f + 34f + 22f + (rebornLine ? 20f : 0f), y0 = (h - blockH) / 2f;
            Team team = r.TeamId >= 0 && r.TeamId < p.League.Teams.Count ? p.League.Teams[r.TeamId] : null;
            if (team != null)
            {
                Kit.Mark(c, "Badge", team.Identity, mx, (h - markS) / 2f, markS);
                Ui.Label(c, "TeamName", team.Identity.KoreanName, tx, y0, textW, 20f, 14, _t.Sub, TextAnchor.MiddleLeft);
            }
            string name = KoreanNames.Of(r.Name);
            Ui.Label(c, "Name", name, tx, y0 + 20f, textW, 34f, 28, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float cx = tx + Mathf.Min(textW - 140f, Kit.TextWidth(name, 28, FontStyle.Bold) + 12f);
            if (r.Reborn) cx += Kit.Tag(c, "Reborn", "환생", cx, y0 + 25f, _t.Accent, _t.OnAccent) + 6f;
            if (shared != null) cx += SharedTags.Draw(c, p.League, r.PlayerId, cx, y0 + 25f, 14, 24f) + 6f;
            if (ours) Kit.Tag(c, "Ours", "우리 팀", cx, y0 + 25f, _t.Me, _t.MeOn);
            Ui.Label(c, "Info", Info(r), tx, y0 + 54f, textW, 22f, 16, _t.Sub, TextAnchor.MiddleLeft);
            if (r.Reborn) Ui.Label(c, "Legend", RebornLine(p, r), tx, y0 + 76f, textW, 20f, 14, _t.AccentText, TextAnchor.MiddleLeft);
            else if (shared != null) Ui.Label(c, "SharedLine", SharedTags.DraftLine(shared), tx, y0 + 76f, textW, 20f, 14, SharedTags.Fill, TextAnchor.MiddleLeft);
            float nx = w - padR - numW * 2f - gap, ny = (h - 84f) / 2f;
            BigNumber(c, "Ovr", "종합", r.Ovr.ToString(), nx, ny, numW, 60, _t.Sub, _t.Text, TextAnchor.UpperRight);
            BigNumber(c, "Pot", "잠재력", r.Potential.ToString(), nx + numW + gap, ny, numW, 60, _t.Sub, _t.AccentText, TextAnchor.UpperRight);
        }

        // "명예의 전당 ○○ (시즌 N 은퇴)이 돌아왔다"
        public static string RebornLine(PlayerCareerSession p, DraftResult r)
        {
            HallEntry entry = p.League.HallOfFame.LastOrDefault(e => e.Reborn && (e.FirstName.Length == 0 ? e.LastName : e.FirstName + " " + e.LastName) == r.Name);
            string name = entry?.KoreanName ?? KoreanNames.Of(r.Name);
            if (entry != null && entry.Legend) return $"{entry.LastTeam} 전설 {Basketball.Sim.Core.Josa.Of(name, "이", "가")} 돌아왔습니다";   // 구단 전설 (실제 리그)
            int season = entry?.RetiredSeason ?? r.RebornRetiredSeason;
            return $"명예의 전당 {name} (시즌 {season} 은퇴)이 돌아왔습니다";
        }

        private void Bar(Transform content, PlayerCareerSession p, int drafted, float y)
        {
            float w = Right - Left;
            Transform c = Ui.Card(content, "Bar", Left, y, w, FootH, _t).transform;
            Ui.Label(c, "Note", $"모두 {drafted}명 지명 · 지명받지 못한 신인은 FA 시장으로 갑니다", 28f, 0f, w - 340f, FootH, 18, _t.Text, TextAnchor.MiddleLeft);
            string next = p.FaMarketPending ? "FA 시장으로" : p.RetireesPending ? "은퇴 소식 보기" : "새 시즌으로";
            Kit.Primary(c, "Continue", next, w - 12f - 260f, (FootH - 60f) / 2f - 2f, 260f, 60f, _t, Continue, 22);
        }

        private static string Info(DraftResult r) => $"{r.Position} · {r.Age}세 · {r.HeightCm}cm";

        private static string Strengths(DraftResult r) =>
            r.Strengths.Length == 0 ? "" : "주특기 " + string.Join(" · ", r.Strengths.Select(Labels.Rating));

        // 위에 작은 이름, 아래 큰 숫자 (숫자 글꼴)
        private static void BigNumber(Transform parent, string name, string head, string value, float x, float y, float w, int size, Color headColor, Color valueColor,
            TextAnchor align)
        {
            Ui.Label(parent, name + "Head", head, x, y, w, 20f, align == TextAnchor.UpperCenter ? 15 : 14, headColor, align);
            Ui.Label(parent, name, value, x, y + 20f, w, size + 4f, size, valueColor, align, FontStyle.Bold, Ui.Num);
        }
    }
}
