using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 이번 경기에서 다친 우리 팀 선수 (내 선수 제외)
    public sealed class TeamInjury
    {
        public Player Player;
        public bool Starter;
        public InjuryReport Report;
        public int PainGames;   // 판 35 통증: 결장 없이 뛰는 남은 경기 (0 = 결장 부상 줄)

        public bool Pain => PainGames > 0;
    }

    // 우리 팀 부상 소식 (확정 시안 D04-18): 경기 뒤 알림, 경기 시작 "오늘 선발" 이유, 내 선수 홈의 결장 중 한 줄
    public static class TeamInjuryNotice
    {
        private const float W = 940f, Pad = 34f, HeadH = 116f, RowH = 92f, RowGap = 12f, ChanceH = 64f, ButtonH = 64f;

        // 이번 경기에서 다친 우리 팀(side) 선수. 내 부상은 InjuryNotice가 따로 알린다
        public static List<TeamInjury> ThisGame(GameResult r, int side, int myId)
        {
            TeamBox box = side == GameResult.HomeSide ? r.Home : r.Away;
            return r.Injuries.Where(i => i.Side == side && i.PlayerId != myId)
                .Select(i => (report: i, line: box.Lines.FirstOrDefault(l => l.Player.Id == i.PlayerId)))
                .Where(x => x.line != null)
                .Select(x => new TeamInjury { Player = x.line.Player, Starter = x.line.Started, Report = x.report })
                .ToList();
        }

        // 판 35 통증: 이번 경기 뒤 새로 통증이 생긴 우리 팀(side) 선수 (내 선수 제외). 그날이 반영된 뒤 가장 최근 경기에만 쓴다.
        // 통증은 경기 뒤에 굴리므로 새로 생긴 선수는 남은 경기가 꼭 PlayingHurt.Games다 (원래 있던 통증은 이 경기에서 하나 줄었다)
        public static List<TeamInjury> PainsThisGame(GameResult r, int side, int myId, Season season)
        {
            if (!season.Options.UsesPlayingHurt) return new List<TeamInjury>();
            TeamBox box = side == GameResult.HomeSide ? r.Home : r.Away;
            return box.Lines
                .Where(l => l.Played && l.Player.Id != myId && season.PainGamesLeft(l.Player.Id) == PlayingHurt.Games)
                .Select(l => new TeamInjury { Player = l.Player, Starter = l.Started, PainGames = PlayingHurt.Games, Report = new InjuryReport(l.Player.Id, side, 0, 0) })
                .ToList();
        }

        // 내 자리 주전이 다쳤고 나는 이번 경기 선발이 아니었으면 "다음 경기부터 선발 출전이 유력하다"
        public static string StartChance(IReadOnlyList<TeamInjury> rows, PlayerLine mine, Player me)
        {
            if (me == null || mine == null || mine.Started) return null;
            TeamInjury starter = rows.FirstOrDefault(x => x.Starter && !x.Pain && x.Player.Primary == me.Primary);   // 통증 선수는 계속 뛴다
            return starter == null ? null : $"{me.Primary} 주전이 빠져 다음 경기부터 {me.KoreanName} 선발 출전이 유력합니다";
        }

        // 오늘 선발인 이유: 지난 경기에 벤치였는데 오늘 선발이면, 지난 경기 선발 중 오늘 못 뛰는 선수 ("주전 J.리 부상 결장 (남은 5경기)")
        // dayPending: 오늘 경기가 아직 시즌에 반영되기 전 (부상 남은 경기·남은 시즌 경기가 오늘 것까지 한 경기씩 더 남아 있다)
        public static string StarterReason(GameResult today, GameResult previous, int myId, Season season, bool dayPending = false)
        {
            int todayGame = dayPending ? 1 : 0;
            if (previous == null) return null;
            TeamBox now = BoxOf(today, myId), before = BoxOf(previous, myId);
            if (now == null || before == null || now.Team.Id != before.Team.Id) return null;
            PlayerLine mine = now.Lines.First(l => l.Player.Id == myId);
            PlayerLine wasMine = before.Lines.First(l => l.Player.Id == myId);
            if (!mine.Started || wasMine.Started) return null;
            List<string> missing = before.Lines
                .Where(l => l.Started && l.Player.Id != myId && !now.Lines.Any(x => x.Player.Id == l.Player.Id && x.Played))
                .Select(l =>
                {
                    int left = season.InjuryGamesRemaining(l.Player.Id) - todayGame;
                    if (left <= 0) return $"{l.Player.KoreanName} 결장";
                    int gamesLeft = Labels.GamesLeft(season, now.Team.Id);
                    if (gamesLeft != int.MaxValue) gamesLeft -= todayGame;
                    return Labels.SeasonOut(left, gamesLeft) ? $"{l.Player.KoreanName} 시즌 아웃" : $"{l.Player.KoreanName} 부상 결장 (남은 {left}경기)";
                })
                .ToList();
            return missing.Count == 0 ? null : $"주전 {string.Join(" · ", missing)}";
        }

        // 내 선수 홈: "J.리 (SG, 5경기) · L.본 (C, 2경기)" (결장 중인 동료가 없으면 null)
        public static string OutLine(PlayerCareerSession p)
        {
            if (p.TeamId < 0) return null;
            List<string> parts = p.Season.InjuredPlayers(p.TeamId)
                .Where(id => id != p.MyId)
                .Select(id => (player: p.League.FindPlayer(id), left: p.Season.InjuryGamesRemaining(id)))
                .Where(x => x.player != null && x.left > 0)
                .OrderByDescending(x => x.left)
                .Select(x => $"{x.player.KoreanName} ({x.player.Primary}, {x.left}경기)")
                .ToList();
            return parts.Count == 0 ? null : string.Join(" · ", parts);
        }

        private static TeamBox BoxOf(GameResult r, int playerId) =>
            r.Home.Lines.Any(l => l.Player.Id == playerId) ? r.Home : r.Away.Lines.Any(l => l.Player.Id == playerId) ? r.Away : null;

        public static float Height(int rows, bool chance) =>
            HeadH + 24f + rows * (RowH + RowGap) + (chance ? ChanceH + RowGap : 0f) + 8f + ButtonH + 30f;

        // 확정 시안 D04-18: 짙은 머리 띠(! · 팀 · 제목 · 팀 마크), 다친 선수 줄, 내 출전 칸, 확인. team = 머리 띠 오른쪽 팀 마크 (없으면 생략)
        public static void Draw(Transform parent, Theme t, string teamName, IReadOnlyList<TeamInjury> rows, string chance, Action close, Func<int, bool> seasonOut = null,
            TeamIdentity team = null)
        {
            float h = Height(rows.Count, chance != null);
            RectTransform body = Kit.Dialog(parent, "TeamInjuryShade", W, h, "", t, HeadH);
            body.parent.name = "TeamInjuryDialog";
            Transform head = body.parent.Find("Head");
            Ui.Circle(head, "Mark", Pad, (HeadH - 66f) / 2f, 66f, t.Me, "!", 44, t.MeOn);
            Ui.Label(head, "Team", $"{teamName} · 이번 경기", 122f, 22f, 600f, 24f, 17, t.SideText);
            Ui.Label(head, "Title", "우리 팀 부상 소식", 122f, 48f, 600f, 46f, 36, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (team != null) Kit.Mark(head, "TeamMark", team, W - Pad - 60f, (HeadH - 60f) / 2f, 60f);

            float y = 24f;
            for (int i = 0; i < rows.Count; i++, y += RowH + RowGap) Row(body, t, rows[i], i, y, !rows[i].Pain && seasonOut != null && seasonOut(rows[i].Report.GamesOut));
            if (chance != null)
            {
                Image box = Ui.Rect(body, "Chance", Pad, y, W - Pad * 2f, ChanceH, t.MeRow, 14);
                Ui.Border(box, t.Me, 2f);
                Transform c = box.transform;
                float tagW = Kit.Tag(c, "Tag", "내 출전", 20f, (ChanceH - 30f) / 2f, t.Accent, t.OnAccent, 16, 30f);
                Ui.Label(c, "Text", chance, 20f + tagW + 14f, 0f, W - Pad * 2f - tagW - 54f, ChanceH, 19, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Kit.Primary(body, "TeamInjuryOk", "확인", W - Pad - 200f, h - HeadH - 30f - ButtonH, 200f, ButtonH, t, () => close(), 21);
        }

        private static void Row(Transform d, Theme t, TeamInjury row, int i, float y, bool seasonOut)
        {
            float w = W - Pad * 2f;
            Transform r = Ui.Rect(d, $"Row {i}", Pad, y, w, RowH, t.Panel2, 14).transform;
            Ui.Circle(r, "Pos", 22f, (RowH - 56f) / 2f, 56f, t.Panel, row.Player.Primary.ToString(), 24, t.AccentText);
            Text name = Ui.Label(r, "Name", row.Player.KoreanName, 96f, 14f, 380f, 34f, 26, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float tagX = 96f + Mathf.Min(380f, name.preferredWidth) + 10f;
            if (row.Starter) Kit.Tag(r, "Role", "주전", tagX, 20f, t.Dark, t.SideTitle, 14, 24f);
            else
            {
                Kit.Tag(r, "Role", "벤치", tagX, 20f, t.Panel, t.Text, 14, 24f);
                Ui.Border(r.Find("Role").GetComponent<Image>(), t.Line2);
            }
            if (row.Pain)
            {
                // 통증 줄 (확정 시안 P61Pain ④): 오른쪽 위 작은 주황 글 "통증 · 결장 없음", 큰 글 "3경기 능력치 −5%"
                Ui.Label(r, "When", "경기 뒤 확인 · 결장 없이 뜁니다", 96f, 52f, 380f, 24f, 16, t.Sub);
                Ui.Label(r, "Level", "통증 · 결장 없음", w - 24f - 400f, 10f, 400f, 22f, 16, HomeAwayText.Pain, TextAnchor.UpperRight, FontStyle.Bold);
                Ui.Label(r, "Out", $"{row.PainGames}<size=20>경기 능력치 {HomeAwayText.Minus}{HomeAwayText.PainPct}%</size>", w - 24f - 460f, 32f, 460f, 52f, 46, t.Text,
                    TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
                return;
            }
            Ui.Label(r, "When", InjuryNotice.When(row.Report.TimeDs), 96f, 52f, 380f, 24f, 16, t.Sub);
            Ui.Label(r, "Level", InjuryNotice.Severity(row.Report.GamesOut, seasonOut), w - 24f - 400f, 10f, 400f, 22f, 16, t.BadText, TextAnchor.UpperRight, FontStyle.Bold);
            string unit = seasonOut ? "경기 · 이번 시즌 복귀 어려움" : "경기 결장";
            Ui.Label(r, "Out", $"{row.Report.GamesOut}<size=20>{unit}</size>", w - 24f - 460f, 32f, 460f, 52f, 46, t.Text, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }
    }
}
