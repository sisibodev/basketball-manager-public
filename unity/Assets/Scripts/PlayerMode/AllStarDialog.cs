using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 올스타 발표 (확정 시안 P60PickIn · P60PickOut, 인계 문서 allstar-ui-handover-2026-11-16 1장): 내 선수 홈 위 알림창.
    // 왼쪽 먹색 판(제목 · 내 선수 칸 · 올해 개최 · 설명 · 버튼 셋), 오른쪽 흰 판(동부 · 서부 명단, 선발 5 · 후보 7). 색은 팀과 상관없는 고정 색
    public static class AllStarDialog
    {
        private const float W = 1700f, H = 960f, LeftW = 430f, Pad = 32f, RightPad = 36f;
        private const float MeBoxH = 178f, HostH = 72f, ButtonH = 56f, ButtonGap = 12f;
        private const float ColHeadH = 50f, RowH = 46f, GroupH = 28f;
        private static readonly Color Muted = Theme.Hex("#C9CBD0");
        private static readonly Color Shade = new Color(14f / 255f, 15f / 255f, 18f / 255f, 0.66f);

        public sealed class Actions
        {
            public Action Watch, ResultOnly, Close;
            public Action<int> OpenPlayer;
        }

        public static void Draw(Transform parent, PlayerCareerSession p, AllStarSelection sel, Actions actions)
        {
            Image shade = Ui.Rect(parent, "AllStarShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Shade);
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            Image window = Ui.Rect(parent, "AllStarDialog", (Ui.Reference.x - W) / 2f, (Ui.Reference.y - H) / 2f, W, H, Color.white, Kit.CardRadius);
            Kit.Drop(window, new Color(0f, 0f, 0f, 0.45f), 8f);
            Transform d = window.transform;
            LeftPanel(d, p, sel, actions);
            RightPanel(d, p, sel, actions);
        }

        // ── 왼쪽 먹색 판 ──

        private static void LeftPanel(Transform d, PlayerCareerSession p, AllStarSelection sel, Actions actions)
        {
            Transform l = Ui.Rect(d, "Left", 0f, 0f, LeftW, H, AllStarStyle.Panel, Kit.CardRadius).transform;
            float w = LeftW - Pad * 2f, y = 36f;
            bool made = sel.Contains(p.MyId);
            Ui.Label(l, "Eyebrow", $"시즌 {p.Year} · 겨울 휴식 · 올스타 발표", Pad, y, w, 22f, 15, Muted);
            y += 30f;
            Ui.Label(l, "Title1", made ? "올스타에" : "올스타 명단이", Pad, y, w, 50f, 40, made ? AllStarStyle.Gold : Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(l, "Title2", made ? "뽑혔습니다" : "나왔습니다", Pad, y + 50f, w, 50f, 40, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 116f;
            if (made) MeMade(l, p, sel, Pad, y, w);
            else MeOut(l, p, Pad, y, w);
            y += MeBoxH + 16f;
            Host(l, p, Pad, y, w);
            y += HostH + 18f;
            string body = "동부와 서부가 한 경기를 치릅니다. 순위 · 시즌 기록에 들어가지 않고 부상도 없습니다." + (made ? "" : " 내 선수가 없어도 경기는 볼 수 있습니다.");
            Text note = Ui.Label(l, "Body", body, Pad, y, w, 90f, 15, Muted);
            note.lineSpacing = 1.15f;

            float by = H - 36f - ButtonH * 3f - ButtonGap * 2f;
            FixedButtons.Gold(l, "AllStarWatch", "올스타전 보기 ▶", Pad, by, w, ButtonH, () => actions.Watch(), 20);
            FixedButtons.Outline(l, "AllStarResult", "결과만 보기", Pad, by + ButtonH + ButtonGap, w, ButtonH, () => actions.ResultOnly(),
                Color.clear, Color.white, Color.white, 2f, 18);
            FixedButtons.Outline(l, "AllStarClose", "닫기", Pad, by + (ButtonH + ButtonGap) * 2f, w, ButtonH, () => actions.Close(),
                Color.clear, Color.white, Color.white, 2f, 18);
        }

        // 뽑혔을 때: 금색 테두리 · 금색 이름 · 글자 마크 · "동부 올스타 · 선발" · 시즌 평균 · 몇 번째 선정
        private static void MeMade(Transform l, PlayerCareerSession p, AllStarSelection sel, float x, float y, float w)
        {
            Image box = Ui.Rect(l, "Me", x, y, w, MeBoxH, FixedPalette.InkCell, 12);
            Ui.Border(box, AllStarStyle.Gold, 3f);
            Transform b = box.transform;
            AllStarTeam team = sel.East.Picks.Any(pk => pk.Player.Id == p.MyId) ? sel.East : sel.West;
            AllStarPick me = team.Picks.First(pk => pk.Player.Id == p.MyId);
            AllStarStyle.LetterMark(b, "Mark", AllStarGame.Identity(team.Conference), 18f, 18f, 44f);
            Ui.Label(b, "Name", me.Player.KoreanName, 74f, 16f, w - 92f, 30f, Kit.FitSize(me.Player.KoreanName, 24, 16, w - 92f), AllStarStyle.Gold,
                TextAnchor.MiddleLeft, FontStyle.Bold);
            string role = sel.IsStarter(p.MyId) ? "선발" : "후보";
            Ui.Label(b, "Role", $"{AllStarStyle.Name(team.Conference)} · {role}", 74f, 46f, w - 92f, 22f, 15, Color.white, TextAnchor.MiddleLeft);
            Ui.Label(b, "Avg", Average(me.Line), 18f, 84f, w - 36f, 22f, 15, Muted, TextAnchor.MiddleLeft);
            int before = p.Data.Awards.Count(a => a.EndsWith(" " + PlayerCareerSession.AllStarLabel, StringComparison.Ordinal));
            string count = before == 0 ? "첫 올스타 선정" : $"{before + 1}번째 올스타 선정";
            AllStarStyle.GoldTag(b, "Count", $"{AllStarStyle.StarMark} {count}", 18f, MeBoxH - 18f - 28f, 15, 28f);
        }

        // 못 뽑혔을 때: 회색 칸 · "이번에는 뽑히지 못했다" · "동부 15번째 · 12명까지 뽑는다" · 시즌 평균
        private static void MeOut(Transform l, PlayerCareerSession p, float x, float y, float w)
        {
            Transform b = Ui.Rect(l, "Me", x, y, w, MeBoxH, FixedPalette.InkCell, 12).transform;
            Player me = p.Me;
            Ui.Label(b, "Name", me?.KoreanName ?? "", 18f, 16f, w - 36f, 30f, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "Out", "이번에는 뽑히지 못했습니다", 18f, 52f, w - 36f, 24f, 16, Muted, TextAnchor.MiddleLeft);
            (Conference conference, int rank)? rank = AllStarGame.RankOf(p.Season, p.MyId);
            string place = rank is { } r
                ? $"{(r.conference == Conference.East ? "동부" : "서부")} {r.rank}번째 · {AllStarGame.PerConference}명까지 뽑습니다"
                : "팀 경기의 절반 넘게 뛰어야 먼저 뽑힙니다";
            Ui.Label(b, "Rank", place, 18f, 82f, w - 36f, 24f, 15, Color.white, TextAnchor.MiddleLeft);
            PlayerSeasonLine line = p.Season.RegularSeasonStats.Find(p.MyId);
            if (line != null) Ui.Label(b, "Avg", Average(line), 18f, 118f, w - 36f, 22f, 15, Muted, TextAnchor.MiddleLeft);
        }

        // "올해 개최 · OO 홈구장" (개최 팀 마크)
        private static void Host(Transform l, PlayerCareerSession p, float x, float y, float w)
        {
            Transform b = Ui.Rect(l, "Host", x, y, w, HostH, FixedPalette.InkCell, 12).transform;
            int host = p.AllStarHostId;
            TeamIdentity team = host >= 0 && host < p.League.Teams.Count ? p.League.Teams[host].Identity : null;
            if (team != null) Kit.Mark(b, "HostMark", team, 16f, (HostH - 40f) / 2f, 40f);
            Ui.Label(b, "HostHead", "올해 개최", 68f, 12f, w - 84f, 20f, 13, Muted, TextAnchor.MiddleLeft);
            string name = team == null ? "" : $"{team.KoreanName} 홈구장";
            Ui.Label(b, "HostName", name, 68f, 34f, w - 84f, 26f, Kit.FitSize(name, 18, 13, w - 84f), Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // ── 오른쪽 흰 판: 동부 · 서부 명단 ──

        private static void RightPanel(Transform d, PlayerCareerSession p, AllStarSelection sel, Actions actions)
        {
            float x0 = LeftW + RightPad, w = W - LeftW - RightPad * 2f;
            Ui.Rect(d, "TopLine", LeftW, 0f, W - LeftW, 6f, AllStarStyle.Gold);
            Ui.Label(d, "ListTitle", "올스타 명단", x0, 30f, 400f, 36f, 26, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(d, "ListNote", "그때까지의 시즌 기록 · 경기당 활약 + 팀 승률 · 포지션 구분 없음 · 부상 선수 제외", x0, 66f, w, 22f, 14, FixedPalette.SubText,
                TextAnchor.MiddleLeft);
            const float gap = 28f;
            float colW = (w - gap) / 2f, y = 104f;
            Column(d, p, sel.East, x0, y, colW, actions);
            Column(d, p, sel.West, x0 + colW + gap, y, colW, actions);
        }

        private static void Column(Transform d, PlayerCareerSession p, AllStarTeam team, float x, float y, float w, Actions actions)
        {
            Transform head = Ui.Rect(d, $"Head {team.Conference}", x, y, w, ColHeadH, AllStarStyle.Of(team.Conference), 10).transform;
            AllStarStyle.LetterMark(head, "Mark", AllStarGame.Identity(team.Conference), 12f, (ColHeadH - 32f) / 2f, 32f);
            Ui.Label(head, "Name", AllStarStyle.Name(team.Conference), 54f, 0f, w - 200f, ColHeadH, 19, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(head, "Count", $"선발 {AllStarGame.Starters} · 후보 {AllStarGame.Reserves}", w - 160f, 0f, 146f, ColHeadH, 14, Color.white,
                TextAnchor.MiddleRight);
            y += ColHeadH + 10f;
            y = Group(d, p, team.Starters.ToList(), $"선발 {AllStarGame.Starters}명", x, y, w, actions);
            Group(d, p, team.Reserves.ToList(), $"후보 {AllStarGame.Reserves}명", x, y + 6f, w, actions);
        }

        private static float Group(Transform d, PlayerCareerSession p, List<AllStarPick> picks, string title, float x, float y, float w, Actions actions)
        {
            Ui.Label(d, $"Group {title} {x}", title, x + 4f, y, w, GroupH, 14, FixedPalette.SubText, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += GroupH;
            foreach (AllStarPick pick in picks)
            {
                Row(d, p, pick, x, y, w, actions);
                y += RowH;
            }
            return y;
        }

        // 한 줄: 소속 팀 마크 · 이름(굵게) · 포지션 · 시즌 평균. 누르면 선수 정보. 내 선수 줄은 옅은 금색 + 금색 테두리 + "나"
        private static void Row(Transform d, PlayerCareerSession p, AllStarPick pick, float x, float y, float w, Actions actions)
        {
            bool me = pick.Player.Id == p.MyId;
            int id = pick.Player.Id;
            Button row = Ui.Button(d, $"Row {id}", "", x, y + 2f, w, RowH - 4f, me ? AllStarStyle.MeRow : Color.white, FixedPalette.Text, 8,
                () => actions.OpenPlayer(id), me ? AllStarStyle.Gold : FixedPalette.SoftLine);
            Transform r = row.transform;
            TeamIdentity team = pick.TeamId >= 0 && pick.TeamId < p.League.Teams.Count ? p.League.Teams[pick.TeamId].Identity : null;
            if (team != null) Kit.Mark(r, "Team", team, 10f, (RowH - 4f - 28f) / 2f, 28f);
            float nameW = Kit.TextWidth(pick.Player.KoreanName, 17, FontStyle.Bold);
            Ui.Label(r, "Name", pick.Player.KoreanName, 48f, 0f, nameW + 4f, RowH - 4f, 17, FixedPalette.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float nx = 48f + nameW + 10f;
            if (me) nx += Kit.MeTag(r, nx, (RowH - 4f - 20f) / 2f, ThemeSettings.Current) + 6f;
            Ui.Label(r, "Pos", pick.Player.Primary.ToString(), nx, 0f, 40f, RowH - 4f, 14, FixedPalette.SubText, TextAnchor.MiddleLeft);
            Ui.Label(r, "Avg", ShortAverage(pick.Line), w - 220f, 0f, 208f, RowH - 4f, 15, FixedPalette.Text, TextAnchor.MiddleRight);
        }

        private static string Average(PlayerSeasonLine l) =>
            l.Games == 0 ? "시즌 기록 없음" : $"시즌 평균 {Per(l.Points, l.Games)}점 · {Per(l.Reb, l.Games)}리바 · {Per(l.Ast, l.Games)}어시";

        private static string ShortAverage(PlayerSeasonLine l) =>
            l.Games == 0 ? "-" : $"{Per(l.Points, l.Games)} · {Per(l.Reb, l.Games)} · {Per(l.Ast, l.Games)}";

        private static string Per(int total, int games) => (total / (float)games).ToString("0.0");
    }
}
