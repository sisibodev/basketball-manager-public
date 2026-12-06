using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Rankings
{
    // 육성 모드 순위 (확정 시안 D01-17 컨퍼런스 · D04-08 개인 기록). 대진 · 플레이인은 Player.Bracket, 지난 시즌은 Player.History.
    // 감독 모드는 StandingsPage.cs의 예전 모양 그대로
    public sealed partial class StandingsPage
    {
        private const float PL = Shell.PlayerLeft, PR = Shell.PlayerRight, PW = PR - PL;
        private const float PBodyY = 108f, PBottom = Shell.PlayerBottom, PNoteH = 28f;
        private const float POurLineH = 84f, PGap = 18f;
        private const float PConfRowH = 40f, PConfStep = 41f, PGroupH = 26f;

        // 컨퍼런스 표 열: (머리글, 너비 — 0이면 남는 폭, 오른쪽 정렬)
        private static readonly (string head, float w, bool right)[] PColumns =
        {
            ("#", 28f, false), ("팀", 0f, false), ("승-패", 60f, true), ("승률", 56f, true), ("승차", 46f, true),
            ("홈", 66f, true), ("원정", 66f, true), ("연속", 60f, true), ("부상", 44f, true),   // 홈 · 원정은 ▲▼ 자리만큼 넓힌다 (확정 시안 P61StandB)
        };

        private void RenderPlayer()
        {
            PlayerHeader();
            switch (Tab)
            {
                case StandingsTab.Conferences:
                    PlayerConferences();
                    break;
                case StandingsTab.PlayIn:
                    PlayerPlayInTab();
                    break;
                case StandingsTab.Playoffs:
                    PlayerBracketTab();
                    break;
                case StandingsTab.History:
                    PlayerHistoryTab();
                    break;
                default:
                    PlayerLeaders();
                    break;
            }
        }

        private void PlayerHeader()
        {
            int played = Session.Record.Games;
            Ui.Label(_content, "Sub", $"{Labels.Phase(Season.Phase)} · {Season.Options.GamesPerTeam}경기 중 {played}경기 · 컨퍼런스별 {PlayoffSpots}위까지 플레이오프",
                PL, Shell.PlayerTop, 1000f, 22f, 15, _t.Sub);
            Ui.Label(_content, "Title", "순위", PL, Shell.PlayerTop + 22f, 600f, 48f, 40, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float w = Kit.TabBarPad * 2f;
            for (int i = 0; i < TabLabels.Length; i++) w += Kit.TextWidth(TabLabels[i], 16, FontStyle.Bold) + 32f + (i > 0 ? 4f : 0f);
            Kit.Tabs(_content, "Tabs", PR - w, 44f, TabLabels, (int)Tab, _t, i => SelectTab((StandingsTab)i));
        }

        private void PlayerNote(string name, string text) =>
            Ui.Label(_content, name, text, PL, PBottom - PNoteH + 4f, PW, PNoteH - 4f, Kit.FitSize(text, 14, 11, PW, FontStyle.Normal), _t.Sub, TextAnchor.MiddleLeft);

        // ── 컨퍼런스: 우리 팀 한 줄 + 우리 컨퍼런스(왼쪽) · 다른 컨퍼런스 ──

        private int DirectSpots => HasPlayIn ? PlayoffSpots - 2 : PlayoffSpots;

        private void PlayerConferences()
        {
            int myId = Session.TeamId;
            Conference ours = myId >= 0 ? Season.Standings.Of(myId).Team.Identity.Conference : Conference.East;
            Conference other = ours == Conference.East ? Conference.West : Conference.East;
            float y = PBodyY;
            if (myId >= 0)
            {
                ConferenceLine(ours, y);
                y += POurLineH + PGap;
            }
            float w = (PW - PGap) / 2f, h = PBottom - PNoteH - y;
            PlayerConfTable(ours, PL, y, w, h, myId >= 0);
            PlayerConfTable(other, PL + w + PGap, y, w, h, false);
            string note = "동률: 상대 전적 → 컨퍼런스 승률 → 득실차. 부상 = 결장 중인 선수 수. 팀 이름을 누르면 그 팀 선수단."
                + (Season.Options.UsesHomeAwayForm ? " " + HomeAwayText.Legend : "");
            PlayerNote("Note", note);
        }

        // 우리 팀 한 줄: 순위 · 전적 · 플레이인/직행까지 · 남은 경기
        private void ConferenceLine(Conference conf, float y)
        {
            IReadOnlyList<TeamRecord> rows = Season.Standings.Ranked(conf);
            int rank = rows.ToList().FindIndex(r => r.TeamId == Session.TeamId) + 1;
            if (rank <= 0) return;
            TeamRecord mine = rows[rank - 1];
            var tiles = new List<(string k, string v)>
            {
                ("전적", Labels.Record(mine)),
                ($"홈 · 승률 {HomeAwayText.Pct(HomeAwayForm.HomePermille(mine))}", $"{mine.HomeWins}승 {mine.HomeLosses}패"),
                ($"원정 · 승률 {HomeAwayText.Pct(HomeAwayForm.AwayPermille(mine))}", $"{mine.AwayWins}승 {mine.AwayLosses}패"),
            };
            if (HasPlayIn) tiles.Add(($"플레이인({PlayInTournament.LastSeed}위)까지", Behind(rows, PlayInTournament.LastSeed, rank, mine)));
            tiles.Add(($"{(HasPlayIn ? "직행" : "플레이오프")}({DirectSpots}위)까지", Behind(rows, DirectSpots, rank, mine)));
            tiles.Add(("남은 경기", Math.Max(0, Season.Options.GamesPerTeam - mine.Games).ToString()));
            OurLine("OurLine", $"우리 팀 · {Labels.ConferenceName(conf)} {rank}위", tiles, y, Season.StrengthOf(mine.TeamId));
        }

        // 우리 팀 줄 오른쪽 끝 강세 꼬리표: "홈 강세"(먹색 채움 + 흰 글자, 원정 강세는 먹색 테두리) + "홈 경기 컨디션 +3% · 원정 경기 −3%"
        private static string StrengthEffect(HomeAwayStrength s)
        {
            string good = "#" + ColorUtility.ToHtmlStringRGB(FixedPalette.Good), bad = "#" + ColorUtility.ToHtmlStringRGB(FixedPalette.Bad);
            string up = $"<b><color={good}>+{HomeAwayText.ConditionPct}%</color></b>", down = $"<b><color={bad}>{HomeAwayText.Minus}{HomeAwayText.ConditionPct}%</color></b>";
            return s == HomeAwayStrength.Home ? $"홈 경기 컨디션 {up} · 원정 경기 {down}" : $"원정 경기 컨디션 {up} · 홈 경기 {down}";
        }

        private const int StrengthSize = 15;

        private static float StrengthWidth(HomeAwayStrength s) => s == HomeAwayStrength.None ? 0f
            : Kit.TextWidth(s == HomeAwayStrength.Home ? "홈 강세" : "원정 강세", StrengthSize, FontStyle.Bold) + 16f + 10f + Kit.TextWidth(StrengthEffect(s), StrengthSize) + 4f;

        private void StrengthTag(Transform c, HomeAwayStrength s, float right)
        {
            float x = right - StrengthWidth(s);
            const float h = 25f;
            float ty = (POurLineH - h) / 2f;
            string name = s == HomeAwayStrength.Home ? "홈 강세" : "원정 강세";
            float tw = s == HomeAwayStrength.Home
                ? Kit.Tag(c, "StrengthTag", name, x, ty, FixedPalette.Ink, Color.white, StrengthSize, h)
                : Kit.Tag(c, "StrengthTag", name, x, ty, new Color(1f, 1f, 1f, 0f), FixedPalette.Ink, StrengthSize, h);
            if (s == HomeAwayStrength.Away) Ui.Border(c.Find("StrengthTag").GetComponent<Image>(), FixedPalette.Ink, 2f);
            string effect = StrengthEffect(s);
            Ui.Label(c, "StrengthEffect", effect, x + tw + 10f, 0f, Kit.TextWidth(effect, StrengthSize) + 6f, POurLineH, StrengthSize, _t.Text, TextAnchor.MiddleLeft);
        }

        private static string Behind(IReadOnlyList<TeamRecord> rows, int targetRank, int rank, TeamRecord mine)
        {
            if (rank <= targetRank) return "안에 있음";
            int half = Standings.HalfGamesBehind(rows[Math.Min(targetRank, rows.Count) - 1], mine);
            return half <= 0 ? "동률" : $"{half / 2.0:0.#}경기";
        }

        // 제목 + 숫자 칸 한 줄. 글자가 길면 칸 글자를 줄여 한 줄에 넣는다
        private void OurLine(string name, string title, IReadOnlyList<(string k, string v)> tiles, float y, HomeAwayStrength strength = HomeAwayStrength.None)
        {
            Transform c = Ui.Card(_content, name, PL, y, PW, POurLineH, _t).transform;
            float titleW = Kit.TextWidth(title, 20, FontStyle.Bold) + 4f;
            Ui.Label(c, "Title", title, 18f, 0f, titleW, POurLineH, 20, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            float tagW = StrengthWidth(strength);
            float avail = PW - 36f - titleW - 18f - (tagW > 0f ? tagW + 18f : 0f);
            int size = 20;
            while (size > 14 && LineWidth(tiles, size) > avail) size -= 2;
            float x = 18f + titleW + 18f;
            foreach ((string k, string v) in tiles)
            {
                float tw = TileWidth(k, v, size);
                Kit.Tile(c, $"Line {k}", k, v, x, 12f, tw, POurLineH - 24f, _t, ValueSize(size));
                x += tw + 8f;
            }
            if (strength != HomeAwayStrength.None) StrengthTag(c, strength, PW - 18f);
        }

        // 칸 너비는 Kit.Tile이 그리는 것과 같은 크기 · 글꼴로 잰다 (제목을 작게 재면 칸이 좁아 제목이 두 줄로 넘어가 숫자에 겹친다)
        private static float TileWidth(string k, string v, int size) => Kit.TileWidth(k, v, ValueSize(size));

        private static int ValueSize(int size) => Mathf.RoundToInt(size / 0.72f);

        private static float LineWidth(IReadOnlyList<(string k, string v)> tiles, int size) => tiles.Sum(t => TileWidth(t.k, t.v, size)) + 8f * (tiles.Count - 1);

        private void PlayerConfTable(Conference conf, float x, float y, float w, float h, bool ours)
        {
            Image card = Ui.Card(_content, $"Conf {conf}", x, y, w, h, _t);
            if (ours) Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            Kit.Head(c, "Name", ours ? $"{Labels.ConferenceName(conf)} · 우리 컨퍼런스" : Labels.ConferenceName(conf), null, 18f, 14f, w - 36f, _t, 22);
            float tableW = w - 36f;
            IReadOnlyList<TeamRecord> rows = Season.Standings.Ranked(conf);
            List<(int from, string label)> groups = ConfGroups(rows.Count);

            float contentH = rows.Count * PConfStep + groups.Count * PGroupH;
            const float listY = 86f;
            float viewH = h - listY - 14f;
            float rowW = contentH > viewH ? tableW - 14f : tableW;
            float[] xs = PColumnXs(rowW, out float[] ws);
            for (int k = 0; k < PColumns.Length; k++)
            {
                Ui.Label(c, $"Head {PColumns[k].head}", PColumns[k].head, 18f + xs[k], 52f, ws[k], 30f, 13, _t.Sub,
                    PColumns[k].right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(c, "HeadLine", 18f, 82f, tableW, 2f, _t.Line2);
            RectTransform list = Kit.Scroll(c, "Rows", 18f, listY, tableW, viewH, contentH, _t);
            float ry = 0f;
            for (int i = 0; i < rows.Count; i++)
            {
                (int from, string label) group = groups.FirstOrDefault(g => g.from == i && g.label != null);
                if (group.label != null)
                {
                    GroupBar(list, $"Group {i}", group.label, ry, rowW);
                    ry += PGroupH;
                }
                PlayerConfRow(list, rows, i, ry, rowW, xs, ws);
                ry += PConfStep;
            }
        }

        // 구간: 직행(또는 플레이오프) · 플레이인 · 탈락
        private List<(int from, string label)> ConfGroups(int teams)
        {
            var groups = new List<(int from, string label)>
            {
                (0, HasPlayIn ? $"1~{DirectSpots}위 · 플레이오프 직행" : $"1~{PlayoffSpots}위 · 플레이오프"),
            };
            if (HasPlayIn) groups.Add((DirectSpots, $"{DirectSpots + 1}~{PlayInTournament.LastSeed}위 · 플레이인"));
            int outFrom = HasPlayIn ? PlayInTournament.LastSeed : PlayoffSpots;
            if (teams > outFrom) groups.Add((outFrom, $"{outFrom + 1}위부터 · 탈락"));
            return groups;
        }

        // 구간 머리: "7~10위 · 플레이인" + 가로 선
        private void GroupBar(Transform list, string name, string label, float y, float w)
        {
            float tw = Kit.TextWidth(label, 13, FontStyle.Bold);
            Ui.Label(list, name, label, 0f, y, tw + 4f, PGroupH, 13, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Rect(list, $"{name} Line", tw + 12f, y + PGroupH / 2f - 1f, Mathf.Max(0f, w - tw - 12f), 2f, _t.Line2);
        }

        private void PlayerConfRow(Transform list, IReadOnlyList<TeamRecord> rows, int i, float y, float w, float[] xs, float[] ws)
        {
            TeamRecord r = rows[i];
            bool ours = r.TeamId == Session.TeamId;
            Kit.Row(list, ours ? "Ours" : $"Row{i}", 0f, y, w, PConfRowH, i, ours, _t);
            HomeAwayStrength strength = Season.StrengthOf(r.TeamId);   // 판 35 강세: 강한 쪽 ▲(굵게), 약한 쪽 ▼ (확정 시안 P61StandB)
            string[] cells =
            {
                (i + 1).ToString(), r.Team.Identity.KoreanName, $"{r.Wins}-{r.Losses}", Pct(r), Labels.GamesBehind(Standings.HalfGamesBehind(rows[0], r)),
                HomeAwayText.RecordCell(r, strength, true), HomeAwayText.RecordCell(r, strength, false), Labels.Streak(r.Streak),
                Season.InjuredPlayers(r.TeamId).Count.ToString(),   // 결장 중인 선수만 (통증 선수는 세지 않는다)
            };
            FontStyle style = ours ? FontStyle.Bold : FontStyle.Normal;
            for (int k = 0; k < cells.Length; k++)
            {
                string name = $"Cell{i} {PColumns[k].head}";
                if (k == 1)
                {
                    Kit.TeamName(list, name, r.Team.Identity, cells[k], xs[k], y, PConfRowH, 15, _t.Text, style, 22f, ws[k] - 30f);
                    continue;
                }
                Color color = k == 7 ? (r.Streak > 0 ? _t.GoodText : r.Streak < 0 ? _t.BadText : _t.Sub) : _t.Text;
                Ui.Label(list, name, cells[k], xs[k], y, ws[k], PConfRowH, 15, color, PColumns[k].right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, style);
            }
            int rowTeam = r.TeamId;
            if (_shell.CanShowPlayer) Ui.Button(list, $"TeamLink {rowTeam}", "", xs[1], y, ws[1], PConfRowH, new Color(0f, 0f, 0f, 0f), _t.Text, 6, () => _shell.ShowTeamRoster(rowTeam));
        }

        private static float[] PColumnXs(float rowW, out float[] ws)
        {
            const float gap = 8f, pad = 10f;
            float fixedW = PColumns.Sum(col => col.w);
            float rest = rowW - pad * 2f - gap * (PColumns.Length - 1) - fixedW;
            ws = new float[PColumns.Length];
            float[] xs = new float[PColumns.Length];
            float x = pad;
            for (int k = 0; k < PColumns.Length; k++)
            {
                ws[k] = PColumns[k].w > 0f ? PColumns[k].w : rest;
                xs[k] = x;
                x += ws[k] + gap;
            }
            return xs;
        }

        // ── 개인 기록 (A 배치): 부문 6칸, 1위 줄은 짙은 판, 내 줄은 보조 강조 + "나" ──

        private void PlayerLeaders()
        {
            List<PlayerSeasonLine> lines = Season.RegularSeasonStats.All.Where(l => l.Games > 0).ToList();
            if (lines.Count == 0)
            {
                Ui.Label(_content, "Empty", "아직 치른 경기가 없습니다.", PL, PBodyY, 600f, 24f, 16, _t.Sub);
                return;
            }
            int minGames = Mathf.Max(1, lines.Max(l => l.Games) / 2); // 경기 수가 너무 적은 선수는 뺀다
            const float gap = 16f;
            float w = (PW - gap * 2f) / 3f, h = (PBottom - PNoteH - PBodyY - gap) / 2f;
            for (int i = 0; i < Categories.Length; i++)
            {
                var cat = Categories[i];
                List<PlayerSeasonLine> ranked = cat.perGame
                    ? lines.Where(l => l.Games >= minGames).OrderByDescending(l => (double)cat.total(l) / l.Games).ThenBy(l => l.Player.Id).ToList()
                    : lines.OrderByDescending(cat.total).ThenBy(l => l.Player.Id).ToList();
                PlayerLeaderCard(cat.title, ranked, lines, l => cat.perGame ? ((double)cat.total(l) / l.Games).ToString("0.0") : cat.total(l).ToString(),
                    PL + i % 3 * (w + gap), PBodyY + i / 3 * (h + gap), w, h);
            }
            PlayerNote("MinGames", $"경기당 평균 · {minGames}경기 이상 뛴 선수. 3점슛은 시즌 성공 개수");
        }

        // 상위 10명. 내가 10위 안에 없으면 맨 아래에 내 순위를 덧붙인다 (규정 경기 미달이면 순위 없이)
        private void PlayerLeaderCard(string title, List<PlayerSeasonLine> ranked, List<PlayerSeasonLine> lines, Func<PlayerSeasonLine, string> value,
            float x, float y, float w, float h)
        {
            List<PlayerSeasonLine> top = ranked.Take(LeadersShown).ToList();
            int myId = _shell.Player?.MyId ?? -1;
            PlayerSeasonLine mine = lines.FirstOrDefault(l => l.Player.Id == myId);
            if (mine != null && !top.Contains(mine)) top.Add(mine);
            Transform c = Ui.Card(_content, $"Leaders {title}", x, y, w, h, _t).transform;
            Ui.Label(c, "Title", title, 26f, 10f, w - 52f, 32f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            const float top0 = 46f, rowGap = 2f;
            float unit = (h - top0 - 10f - rowGap * Mathf.Max(0, top.Count - 1)) / (top.Count + 0.35f);
            float ry = top0;
            for (int i = 0; i < top.Count; i++)
            {
                float rh = i == 0 ? unit * 1.35f : unit;
                LeaderRow(c, top[i], ranked.IndexOf(top[i]) + 1, i, myId, value, 12f, ry, w - 24f, rh);
                ry += rh + rowGap;
            }
        }

        private void LeaderRow(Transform c, PlayerSeasonLine l, int rank, int i, int myId, Func<PlayerSeasonLine, string> value, float x, float y, float w, float h)
        {
            bool first = i == 0 && rank == 1, isMe = l.Player.Id == myId, ours = l.TeamId == Session.TeamId;
            if (first) Ui.Rect(c, isMe ? $"Mine{i}" : $"First{i}", x, y, w, h, _t.Dark, 8);
            else if (isMe) Kit.Row(c, $"Mine{i}", x, y, w, h, 0, true, _t);
            else if (ours) Ui.Rect(c, $"Ours{i}", x, y, w, h, _t.RowHi, 8);
            Color ink = first ? _t.SideTitle : _t.Text;
            const float pad = 14f, rankW = 44f, teamW = 56f, valueW = 76f, gap = 8f;
            Color rankColor = first ? _t.Me : rank > 0 && rank <= 3 ? _t.AccentText : _t.Sub;
            Ui.Label(c, $"Rank{i}", rank > 0 ? rank.ToString() : "-", x + pad, y, rankW, h, first ? 26 : 20, rankColor, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            float nx = x + pad + rankW + gap, nw = w - pad * 2f - rankW - teamW - valueW - gap * 3f;
            string name = l.Player.KoreanName;
            int nameSize = first ? 20 : 17;
            FontStyle nameStyle = first || isMe || ours ? FontStyle.Bold : FontStyle.Normal;
            Ui.Label(c, $"Player{i}", name, nx, y, nw, h, nameSize, ink, TextAnchor.MiddleLeft, nameStyle);
            if (isMe) Kit.MeTag(c, Mathf.Min(nx + Kit.TextWidth(name, nameSize, nameStyle) + 8f, nx + nw - 24f), y + (h - 21f) / 2f, _t, 13);
            _shell.AddPlayerLink(c, l.Player.Id, nx, y, nw, h);
            Ui.Label(c, $"Team{i}", Season.League.Teams[l.TeamId].Identity.Abbr, nx + nw + gap, y, teamW, h, 17, first ? _t.SideText : _t.Sub,
                TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(c, $"Value{i}", value(l), x + w - pad - valueW, y, valueW, h, first ? 30 : 23, ink, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }
    }
}
