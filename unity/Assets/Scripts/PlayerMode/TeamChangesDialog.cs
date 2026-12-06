using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 새 시즌 리그 소식 (시작 연도 실제 리그, 2026-11-15): 그 해 처음 홈에 한 번 띄운다. 육성·감독 모드 같이 쓴다.
    // 위: "새 팀이 생겼습니다" 팀 칸(마크·이름·컨퍼런스·인원·주요 선수) · "팀 이름이 바뀝니다" 옛 이름 → 새 이름 줄
    // 아래: 이번 시즌 리그 팀 목록 (동부·서부, 새 팀·바뀐 팀은 강조)
    public static class TeamChangesDialog
    {
        private const float W = 1240f, Pad = 44f, NewH = 112f, RenameH = 56f, ListRowH = 30f;

        public static string Title(IReadOnlyList<TeamChange> changes) =>
            changes.Any(c => c.Kind == TeamChangeKind.Joined) ? "새 팀이 생겼습니다" : "팀 이름이 바뀝니다";

        public static void Draw(Transform parent, League league, string seasonLabel, IReadOnlyList<TeamChange> changes, Theme t, Action confirm)
        {
            Image shade = Ui.Rect(parent, "TeamChangesShade", 0f, 0f, Ui.Reference.x, Ui.Reference.y, new Color(0.13f, 0.11f, 0.09f, 0.62f));
            shade.raycastTarget = true;   // 뒤 화면은 누를 수 없다
            var joined = changes.Where(c => c.Kind == TeamChangeKind.Joined).ToList();
            var renamed = changes.Where(c => c.Kind == TeamChangeKind.Renamed).ToList();
            int perConf = league.Teams.GroupBy(x => x.Identity.Conference).Max(g => g.Count());
            int listRows = (perConf + 1) / 2;
            float w = W - Pad * 2f;
            float h = 36f + 24f + 50f + 18f
                + (joined.Count > 0 ? 30f + joined.Count * (NewH + 10f) + 8f : 0f)
                + (renamed.Count > 0 ? 30f + renamed.Count * (RenameH + 8f) + 8f : 0f)
                + 30f + listRows * ListRowH + 20f + 64f + 36f;
            Transform d = PlayerUi.Hero(parent, "TeamChangesDialog", (Ui.Reference.x - W) / 2f, Math.Max(20f, (Ui.Reference.y - h) / 2f), W, h, t);

            float y = 36f;
            Ui.Label(d, "Eyebrow", $"{seasonLabel} 시즌 리그 소식 · 이번 시즌 {league.Teams.Count}팀", Pad, y, w, 24f, 17, t.SideText);
            Ui.Label(d, "Title", Title(changes), Pad, y + 24f, w, 50f, 34, t.Me, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 24f + 50f + 18f;

            if (joined.Count > 0)
            {
                Ui.Label(d, "JoinedHead", $"새 팀 {joined.Count}개 · 확장 드래프트로 기존 팀에서 한 명씩 데려왔습니다", Pad, y, w, 26f, 16, t.SideText);
                y += 30f;
                foreach (TeamChange c in joined)
                {
                    NewTeam(d, league, c, t, Pad, y, w);
                    y += NewH + 10f;
                }
                y += 8f;
            }
            if (renamed.Count > 0)
            {
                Ui.Label(d, "RenamedHead", "연고지 · 팀 이름 변경 (선수단은 그대로)", Pad, y, w, 26f, 16, t.SideText);
                y += 30f;
                foreach (TeamChange c in renamed)
                {
                    Renamed(d, league, c, t, Pad, y, w);
                    y += RenameH + 8f;
                }
                y += 8f;
            }

            TeamList(d, league, changes, t, Pad, y, w, listRows);
            Kit.Primary(d, "TeamChangesConfirm", "확인", W - Pad - 220f, h - 36f - 64f, 220f, 64f, t, () => confirm(), 22);
        }

        // 새 팀 칸: 마크 · 이름 · 컨퍼런스와 인원 · 종합 상위 세 명
        private static void NewTeam(Transform d, League league, TeamChange c, Theme t, float x, float y, float w)
        {
            Team team = league.Teams.FirstOrDefault(tm => tm.Id == c.TeamId);
            Image box = Ui.Rect(d, $"Joined {c.TeamId}", x, y, w, NewH, t.DarkCell, 14);
            Ui.Border(box, t.Me, 3f);
            Transform b = box.transform;
            float tx = 22f;
            if (team != null)
            {
                Kit.Mark(b, "Mark", team.Identity, 20f, 16f, 80f);
                tx = 20f + 80f + 20f;
            }
            Ui.Label(b, "Name", c.NewName, tx, 14f, 520f, 44f, 32, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (team == null) return;
            Ui.Label(b, "Info", $"{Labels.ConferenceName(team.Identity.Conference)} · {team.Roster.Count}명", tx, 60f, 520f, 30f, 17, t.SideText);
            string stars = string.Join(" · ", team.Roster.OrderByDescending(p => p.Ovr).Take(3).Select(p => $"{p.KoreanName} {p.DisplayOvr}"));
            Ui.Label(b, "Stars", $"주요 선수  {stars}", tx + 540f, 0f, w - tx - 560f, NewH, 17, t.SideTitle, TextAnchor.MiddleLeft);
        }

        // 바뀐 팀 줄: 옛 이름 → (새 마크) 새 이름
        private static void Renamed(Transform d, League league, TeamChange c, Theme t, float x, float y, float w)
        {
            Team team = league.Teams.FirstOrDefault(tm => tm.Id == c.TeamId);
            Transform b = Ui.Rect(d, $"Renamed {c.TeamId}", x, y, w, RenameH, t.DarkCell, 12).transform;
            float ow = Kit.TextWidth(c.OldName, 20) + 8f;
            Ui.Label(b, "Old", c.OldName, 22f, 0f, ow, RenameH, 20, t.SideText, TextAnchor.MiddleLeft);
            float ax = 22f + ow + 12f;
            Ui.Label(b, "Arrow", "→", ax, 0f, 40f, RenameH, 24, t.Me, TextAnchor.MiddleCenter, FontStyle.Bold);
            float nx = ax + 52f;
            if (team != null)
            {
                Kit.Mark(b, "Mark", team.Identity, nx, 8f, 40f);
                nx += 52f;
            }
            Ui.Label(b, "New", c.NewName, nx, 0f, w - nx - 20f, RenameH, 22, t.SideTitle, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 이번 시즌 팀 목록: 동부 · 서부 두 열(각 열 안에서 다시 두 칸), 새 팀·바뀐 팀은 강조색
        private static void TeamList(Transform d, League league, IReadOnlyList<TeamChange> changes, Theme t, float x, float y, float w, int rows)
        {
            var highlight = new HashSet<int>(changes.Select(c => c.TeamId));
            Conference[] confs = { Conference.East, Conference.West };
            float cw = (w - 20f) / 2f;
            for (int k = 0; k < confs.Length; k++)
            {
                float cx = x + k * (cw + 20f);
                var teams = league.Teams.Where(tm => tm.Identity.Conference == confs[k]).OrderBy(tm => tm.Identity.KoreanName, StringComparer.Ordinal).ToList();
                Ui.Label(d, $"ListHead {confs[k]}", $"{Labels.ConferenceName(confs[k])} {teams.Count}팀", cx, y, cw, 26f, 16, t.SideText);
                for (int i = 0; i < teams.Count; i++)
                {
                    Team tm = teams[i];
                    bool on = highlight.Contains(tm.Id);
                    float tx = cx + (i / rows) * (cw / 2f), ty = y + 30f + (i % rows) * ListRowH;
                    Ui.Label(d, $"Team {tm.Id}", on ? $"● {tm.Identity.KoreanName}" : tm.Identity.KoreanName, tx, ty, cw / 2f - 8f, ListRowH, 16,
                        on ? t.Me : t.SideTitle, TextAnchor.MiddleLeft, on ? FontStyle.Bold : FontStyle.Normal);
                }
            }
        }
    }
}
