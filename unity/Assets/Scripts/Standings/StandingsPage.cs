using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.UI;
using UnityEngine;

// 네임스페이스를 Standings로 하면 시뮬의 Standings 타입을 가린다
namespace Basketball.Unity.Rankings
{
    public enum StandingsTab
    {
        Conferences,
        PlayIn,
        Playoffs,
        Leaders,
        History,
    }

    // 순위 (디자인 캔버스의 Standings.dc.html): 컨퍼런스 순위표 2개, 플레이오프 대진(시작 전엔 예상 1라운드), 개인 기록 상위 10명
    public sealed partial class StandingsPage : IPage
    {
        private const float TopY = 140f;
        private const float BodyH = 860f;
        private const float Gap = 20f;
        private const float RowH = 50f;
        private const float TableMarkX = 50f, TableMarkSize = 32f;
        private const float PlayInMarkX = 50f, PlayInMarkSize = 30f, PlayInNameX = 88f;
        private const float BracketMarkX = 30f, BracketMarkSize = 26f, BracketNameX = 62f;
        private const int LeadersShown = 10;
        private static readonly string[] TabLabels = { "컨퍼런스", "플레이인", "플레이오프 대진", "개인 기록", "지난 시즌" };

        // 순위표 열: (머리글, x, 너비, 오른쪽 정렬)
        private static readonly (string head, float x, float w, bool right)[] Columns =
        {
            ("#", 18f, 30f, false), ("팀", 90f, 212f, false), ("승", 310f, 44f, true), ("패", 360f, 44f, true), ("승률", 410f, 60f, true),
            ("승차", 476f, 50f, true), ("홈", 532f, 64f, true), ("원정", 602f, 64f, true), ("연속", 672f, 56f, true), ("부상", 734f, 30f, true),
        };

        // 개인 기록 부문: (제목, 시즌 누적 값) — 경기당 평균으로 줄 세운다
        // perGame: 경기당 평균으로 순위. 아니면 시즌 누적 개수로 순위 (3점슛은 성공한 개수)
        private static readonly (string title, Func<PlayerSeasonLine, int> total, bool perGame)[] Categories =
        {
            ("득점", l => l.Points, true), ("리바운드", l => l.Reb, true), ("어시스트", l => l.Ast, true), ("스틸", l => l.Stl, true), ("블록", l => l.Blk, true),
            ("3점슛 성공", l => l.Tpm, false),
        };

        private Shell _shell;
        private RectTransform _content;
        private Theme _t;

        public StandingsTab Tab { get; private set; }

        private CareerSession Session => _shell.Session;
        private Season Season => Session.Season;
        private int PlayoffSpots => Season.Options.PlayoffTeamsPerConference;

        // "대진표 보기"가 열 탭: 플레이인 중이면 플레이인 표, 아니면 플레이오프 대진
        public static StandingsTab BracketTab(Season season) =>
            season.Playoffs == null && season.PlayIn != null ? StandingsTab.PlayIn : StandingsTab.Playoffs;

        public void SelectTab(StandingsTab tab)
        {
            UiSound.MarkSelect();
            Tab = tab;
            _shell.Rebuild();
        }

        public void Render(Shell shell, RectTransform content)
        {
            _shell = shell;
            _content = content;
            _t = shell.T;
            if (shell.IsPlayerMode)
            {
                RenderPlayer();   // 육성 모드 새 모양 (StandingsPage.Player*.cs)
                return;
            }
            Header();
            switch (Tab)
            {
                case StandingsTab.Conferences:
                    ConferenceTable(Conference.East, Shell.Left);
                    ConferenceTable(Conference.West, Shell.Left + (Shell.Right - Shell.Left + Gap) / 2f);
                    string note = "동률: 상대 전적 → 컨퍼런스 승률 → 득실차. 강조 선 = 플레이오프 커트라인. 부상 = 결장 중인 선수 수."
                        + (Season.Options.UsesHomeAwayForm ? " " + HomeAwayText.Legend : "");
                    float noteW = Shell.Right - Shell.Left;
                    Ui.Label(_content, "Note", note, Shell.Left, TopY + BodyH + 12f, noteW, 20f, Kit.FitSize(note, 13, 11, noteW, FontStyle.Normal), _t.Muted);
                    break;
                case StandingsTab.PlayIn:
                    PlayInTab();
                    break;
                case StandingsTab.Playoffs:
                    Bracket();
                    break;
                case StandingsTab.History:
                    HistoryTab();
                    break;
                default:
                    Leaders();
                    break;
            }
        }

        private void Header()
        {
            int played = Session.Record.Games;
            Ui.Label(_content, "Sub", $"{Labels.Phase(Season.Phase)} · {Season.Options.GamesPerTeam}경기 중 {played}경기 · 컨퍼런스별 {PlayoffSpots}위까지 플레이오프",
                Shell.Left, 32f, 1000f, 22f, 15, _t.Muted);
            Ui.Label(_content, "Title", "순위", Shell.Left, 58f, 600f, 66f, 48, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            float w = 150f;
            for (int i = 0; i < TabLabels.Length; i++)
            {
                StandingsTab tab = (StandingsTab)i;
                bool on = tab == Tab;
                Ui.Button(_content, $"Tab {TabLabels[i]}", TabLabels[i], Shell.Right - (TabLabels.Length - i) * (w + 6f), 64f, w, 44f,
                    on ? _t.Accent : _t.Panel, on ? _t.OnAccent : _t.Sub, 10, () => SelectTab(tab), on ? (Color?)null : _t.Line2, 15);
            }
        }

        // ── 컨퍼런스 순위표 ──

        private void ConferenceTable(Conference conf, float x)
        {
            float w = (Shell.Right - Shell.Left - Gap) / 2f;
            Transform c = Ui.Card(_content, $"Conf {conf}", x, TopY, w, BodyH, _t).transform;
            Ui.Label(c, "Name", Labels.ConferenceName(conf), 18f, 14f, 300f, 34f, 26, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold, Ui.Display(_t));
            foreach (var col in Columns) Ui.Label(c, $"Head {col.head}", col.head, col.x, 58f, col.w, 20f, 13, _t.Muted, col.right ? TextAnchor.UpperRight : TextAnchor.UpperLeft);
            Ui.Rect(c, "HeadLine", 12f, 82f, w - 24f, 1f, _t.Line);

            IReadOnlyList<TeamRecord> rows = Season.Standings.Ranked(conf);
            for (int i = 0; i < rows.Count; i++)
            {
                float y = 88f + i * RowH;
                TeamRecord r = rows[i];
                bool ours = r.TeamId == Session.TeamId;
                if (ours) Ui.Rect(c, "Ours", 8f, y, w - 16f, RowH - 4f, _t.RowHi, 8);
                Ui.TeamMark(c, $"Mark{i}", TableMarkX, y + (RowH - 4f - TableMarkSize) / 2f, TableMarkSize, r.Team.Identity.Abbr, TeamUniforms.Club(r.Team.Identity, _t.Dim).Fill);
                int rowTeam = r.TeamId;
                HomeAwayStrength strength = Season.StrengthOf(r.TeamId);   // 판 35 강세: 강한 쪽 ▲, 약한 쪽 ▼ (확정 시안 P61StandB)
                string[] cells =
                {
                    (i + 1).ToString(), r.Team.Identity.KoreanName, r.Wins.ToString(), r.Losses.ToString(), Pct(r),
                    Labels.GamesBehind(Standings.HalfGamesBehind(rows[0], r)),
                    HomeAwayText.RecordCell(r, strength, true), HomeAwayText.RecordCell(r, strength, false), Labels.Streak(r.Streak),
                    Season.InjuredPlayers(r.TeamId).Count.ToString(),   // 부상 = 결장 중인 선수만 (통증 선수는 뛰므로 세지 않는다)
                };
                for (int k = 0; k < Columns.Length; k++)
                {
                    var col = Columns[k];
                    Color color = k == 8 ? (r.Streak > 0 ? _t.Good : r.Streak < 0 ? _t.Bad : _t.Sub) : k == 0 || k >= 6 ? _t.Sub : _t.Text;
                    Ui.Label(c, $"Cell{i} {col.head}", cells[k], col.x, y, col.w, RowH - 4f, 15, color,
                        col.right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, ours ? FontStyle.Bold : FontStyle.Normal);
                }
                if (_shell.IsPlayerMode && _shell.CanShowPlayer) Ui.Button(c, $"TeamLink {rowTeam}", "", Columns[1].x, y, Columns[1].w, RowH - 4f, new Color(0f, 0f, 0f, 0f), _t.Text, 6, () => _shell.ShowTeamRoster(rowTeam));
                if (i == PlayoffSpots - 1) Ui.Rect(c, "Cut", 12f, y + RowH - 3f, w - 24f, 2f, _t.Accent);
            }
        }

        private static string Pct(TeamRecord r) => r.Games == 0 ? "-" : (r.WinPctPermille / 1000.0).ToString(".000");

        // ── 플레이오프 대진 ──

        private void Bracket()
        {
            PlayoffBracket bracket = Season.Playoffs;
            bool twoPools = bracket == null ? HasTwoConferences : bracket.Rounds[0].Any(s => s.Pool == WestPool);
            if (twoPools)
            {
                MirroredBracket(bracket);
                return;
            }
            if (bracket == null)
            {
                Ui.Label(_content, "Projected", "플레이오프는 정규 시즌이 끝나면 시작한다. 지금 순위로 본 예상 1라운드:", Shell.Left, TopY, 1200f, 24f, 16, _t.Sub);
                RoundColumn("동부 예상 1라운드", Projected(Conference.East).ToList(), 0, TopY + 40f, showWins: false);
                RoundColumn("서부 예상 1라운드", Projected(Conference.West).ToList(), 1, TopY + 40f, showWins: false);
                return;
            }
            string[] titles = { "1라운드", "컨퍼런스 준결승", "컨퍼런스 결승", "파이널" };
            for (int r = 0; r < bracket.Rounds.Count; r++)
            {
                string title = r < titles.Length ? titles[r] : $"{r + 1}라운드";
                RoundColumn(title, bracket.Rounds[r].Select(SeriesView.Of).ToList(), r, TopY);
            }
            if (bracket.ChampionId.HasValue)
            {
                Ui.Label(_content, "Champion", $"우승: {Season.League.Teams[bracket.ChampionId.Value].Identity.KoreanName}",
                    Shell.Left, TopY + BodyH + 8f, 1200f, 30f, 22, _t.AccentText, TextAnchor.UpperLeft, FontStyle.Bold);
            }
        }

        // ── 대진표 (디자인 StandingsBracket): 왼쪽 서부, 가운데 파이널, 오른쪽 동부. 아직 정해지지 않은 칸은 "미정" ──

        private const int EastPool = 0, WestPool = 1;
        private const float BracketBoxH = 78f;

        private bool HasTwoConferences =>
            Season.Standings.Ranked(Conference.East).Count >= 2 && Season.Standings.Ranked(Conference.West).Count >= 2;

        private void MirroredBracket(PlayoffBracket bracket)
        {
            int perPool = bracket == null ? PlayoffSpots / 2 : bracket.Rounds[0].Count(s => s.Pool == EastPool);
            int confRounds = 1;
            for (int n = perPool; n > 1; n /= 2) confRounds++;
            int columns = confRounds * 2 + 1;
            const float gap = 14f, legendH = 40f;
            float colW = (Shell.Right - Shell.Left - (columns - 1) * gap) / columns;
            float areaY = TopY + 40f, areaH = BodyH - 40f - legendH;
            float ColX(int c) => Shell.Left + c * (colW + gap);
            float Mid(int r, int i) => areaY + (i + 0.5f) * areaH / Math.Max(1, perPool >> r);

            // 연결선을 먼저 그린다 (칸이 위에 덮인다). 시리즈가 끝나면 이긴 팀이 올라간 길을 진하게
            for (int r = 0; r < confRounds; r++)
            {
                int slots = Math.Max(1, perPool >> r);
                int round = r;
                float NextMid(int i) => round + 1 < confRounds ? Mid(round + 1, i / 2) : areaY + areaH / 2f;
                List<SeriesView> west = PoolSeries(bracket, r, WestPool, Conference.West), east = PoolSeries(bracket, r, EastPool, Conference.East);
                for (int i = 0; i < slots; i++)
                {
                    Elbow($"LineW {r}-{i}", ColX(r) + colW, Mid(r, i), ColX(r + 1), NextMid(i), i < west.Count && west[i].Over);
                    Elbow($"LineE {r}-{i}", ColX(columns - 1 - r), Mid(r, i), ColX(columns - 2 - r) + colW, NextMid(i), i < east.Count && east[i].Over);
                }
            }
            for (int r = 0; r < confRounds; r++)
            {
                int slots = Math.Max(1, perPool >> r);
                string name = Labels.RoundName(new PlayoffSeries[slots * 2], r);
                BracketColumn($"서부 {name}", PoolSeries(bracket, r, WestPool, Conference.West), slots, r, colW, gap, areaY, areaH);
                BracketColumn($"동부 {name}", PoolSeries(bracket, r, EastPool, Conference.East), slots, columns - 1 - r, colW, gap, areaY, areaH);
            }
            List<SeriesView> finals = bracket != null && bracket.Rounds.Count > confRounds ? bracket.Rounds[confRounds].Select(SeriesView.Of).ToList() : new List<SeriesView>();
            BracketColumn("파이널", finals, 1, confRounds, colW, gap, areaY, areaH);
            bool champion = bracket != null && bracket.ChampionId.HasValue;
            string note = champion ? $"우승: {Season.League.Teams[bracket.ChampionId.Value].Identity.KoreanName}"
                : Season.PlayIn != null && bracket == null ? "플레이인이 끝나면 7·8번 시드가 정해진다 · 플레이인 탭에서 볼 수 있다"
                : bracket == null ? "정규 시즌이 끝나면 시작한다 · 1라운드는 지금 순위로 본 예상 대진"
                : $"{PlayoffSeries.WinsNeeded}승 먼저 하면 다음 라운드 · 진한 선 = 이긴 팀이 올라간 길 · 왼쪽 서부, 오른쪽 동부, 가운데 파이널";
            Ui.Label(_content, "BracketNote", note, Shell.Left, TopY + BodyH - 30f, Shell.Right - Shell.Left, 26f, champion ? 20 : 15,
                champion ? _t.AccentText : _t.Muted, TextAnchor.MiddleLeft, champion ? FontStyle.Bold : FontStyle.Normal);
        }

        // 플레이인을 하는 리그인가 (컨퍼런스 8팀 진출, 컨퍼런스마다 10팀 이상)
        private bool HasPlayIn => Season.PlayIn != null || (Season.Playoffs == null && PlayoffSpots == PlayInTournament.PlayoffSize
            && Season.Standings.Ranked(Conference.East).Count >= PlayInTournament.LastSeed && Season.Standings.Ranked(Conference.West).Count >= PlayInTournament.LastSeed);

        // 칸과 칸을 잇는 꺾인 선 (가로 → 세로 → 가로)
        private void Elbow(string name, float x0, float y0, float x1, float y1, bool won)
        {
            Color color = won ? _t.Accent : _t.Line2;
            float thick = won ? 3f : 2f, mid = (x0 + x1) / 2f;
            Ui.Rect(_content, $"{name} a", Mathf.Min(x0, mid), y0 - thick / 2f, Mathf.Abs(mid - x0), thick, color);
            Ui.Rect(_content, $"{name} b", mid - thick / 2f, Mathf.Min(y0, y1) - thick / 2f, thick, Mathf.Abs(y1 - y0) + thick, color);
            Ui.Rect(_content, $"{name} c", Mathf.Min(mid, x1), y1 - thick / 2f, Mathf.Abs(x1 - mid), thick, color);
        }

        // ── 플레이인 표 (디자인 PlayInTable): 컨퍼런스마다 7·8위전 → 7번 시드, 패자 + 9·10위전 승자 → 결정전 → 8번 시드 ──

        private const float PiGameW = 230f, PiGameH = 118f, PiResultW = 180f;
        private const float PiCol1 = 20f, PiCol2 = 300f, PiCol3 = 570f;
        private const float PiSevenY = 90f, PiNineY = 500f, PiFinalY = 295f;

        private void PlayInTab()
        {
            if (!HasPlayIn)
            {
                Ui.Label(_content, "NoPlayIn", "이 리그는 플레이인 없이 바로 플레이오프를 치른다", Shell.Left, TopY, 1200f, 30f, 18, _t.Sub);
                return;
            }
            float w = (Shell.Right - Shell.Left - Gap) / 2f, h = BodyH - 50f;
            PlayInPanel("서부 플레이인", WestPool, Conference.West, Shell.Left, TopY, w, h);
            PlayInPanel("동부 플레이인", EastPool, Conference.East, Shell.Left + w + Gap, TopY, w, h);
            string note = Season.PlayIn == null ? "정규 시즌이 끝나면 시작한다 · 지금 순위로 본 예상 · 모두 단판"
                : "모두 단판 · 7·8위전 승자 = 7번 시드, 결정전 승자 = 8번 시드 · 나머지 탈락 · 진한 선 = 이긴 팀, 점선 = 진 팀";
            Ui.Label(_content, "PlayInNote", note, Shell.Left, TopY + h + 12f, Shell.Right - Shell.Left, 26f, 15, _t.Muted, TextAnchor.MiddleLeft);
        }

        private void PlayInPanel(string title, int pool, Conference conf, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(_content, $"PlayInPanel {pool}", x, y, w, h, _t).transform;
            Ui.Label(c, "Title", title, 24f, 18f, w - 48f, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Day1", "1일째", PiCol1, 62f, PiGameW, 20f, 13, _t.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "Day2", "2일째", PiCol2, 62f, PiGameW, 20f, 13, _t.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "Result", "결과", PiCol3, 62f, PiResultW, 20f, 13, _t.Muted, TextAnchor.MiddleCenter, FontStyle.Bold);

            PlayInTournament p = Season.PlayIn;
            PlayInGame seven = p?.Game(pool, PlayInKind.SevenEight), nine = p?.Game(pool, PlayInKind.NineTen), final = p?.Game(pool, PlayInKind.Final);
            IReadOnlyList<TeamRecord> ranked = Season.Standings.Ranked(conf);
            string Abbr(int id) => id < 0 ? "미정" : Season.League.Teams[id].Identity.Abbr;
            bool played7 = seven?.Played == true, played9 = nine?.Played == true, playedF = final?.Played == true;

            PlayInLines(c, played7, played9, playedF);
            PlayInGameBox(c, $"{pool}-7", PlayInKind.SevenEight, seven, ranked[6].TeamId, 7, ranked[7].TeamId, 8, PiCol1, PiSevenY);
            PlayInGameBox(c, $"{pool}-9", PlayInKind.NineTen, nine, ranked[8].TeamId, 9, ranked[9].TeamId, 10, PiCol1, PiNineY);
            PlayInGameBox(c, $"{pool}-F", PlayInKind.Final, final, -1, 0, -1, 0, PiCol2, PiFinalY);

            int top1 = p != null ? p.SeedHolder(pool, 1) : ranked[0].TeamId, top2 = p != null ? p.SeedHolder(pool, 2) : ranked[1].TeamId;
            PlayInResult(c, $"{pool}-s7", played7 ? "7번 시드 확정" : "7번 시드", played7 ? Abbr(seven.WinnerId) : "미정", $"1라운드 vs 2번 시드 {Abbr(top2)}", true, PiSevenY + 6f);
            PlayInResult(c, $"{pool}-s8", playedF ? "8번 시드 확정" : "8번 시드", playedF ? Abbr(final.WinnerId) : "미정", $"1라운드 vs 1번 시드 {Abbr(top1)}", true, PiFinalY + 6f);
            PlayInResult(c, $"{pool}-oF", "탈락", playedF ? Abbr(final.LoserId) : "미정", "결정전 패자", false, 440f);
            PlayInResult(c, $"{pool}-o9", "탈락", played9 ? Abbr(nine.LoserId) : "미정", "9·10위전 패자", false, 546f);
        }

        // 승자는 진한 선, 패자는 점선. 경기 전에는 연하게
        private void PlayInLines(Transform c, bool played7, bool played9, bool playedF)
        {
            void Win(string n, float x, float y, float w, float h, bool on) => Ui.Rect(c, n, x, y, w, h, on ? _t.Accent : _t.Line2);
            Win("Win7", PiCol1 + PiGameW, 135f, PiCol3 - PiCol1 - PiGameW, 3f, played7);
            Win("Win9 a", PiCol1 + PiGameW, 545f, 25f, 3f, played9);
            Win("Win9 b", PiCol1 + PiGameW + 25f, 380f, 3f, 168f, played9);
            Win("Win9 c", PiCol1 + PiGameW + 25f, 380f, 25f, 3f, played9);
            Win("WinF", PiCol2 + PiGameW, 340f, PiCol3 - PiCol2 - PiGameW, 3f, playedF);

            DashH(c, "Lose7 a", PiCol1 + PiGameW, 180f, 25f, played7);
            DashV(c, "Lose7 b", PiCol1 + PiGameW + 25f, 180f, 150f, played7);
            DashH(c, "Lose7 c", PiCol1 + PiGameW + 25f, 330f, 25f, played7);
            DashH(c, "Lose9", PiCol1 + PiGameW, 590f, PiCol3 - PiCol1 - PiGameW, played9);
            DashH(c, "LoseF a", PiCol2 + PiGameW, 395f, 20f, playedF);
            DashV(c, "LoseF b", PiCol2 + PiGameW + 20f, 395f, 75f, playedF);
            DashH(c, "LoseF c", PiCol2 + PiGameW + 20f, 470f, 20f, playedF);

            PiTag(c, "승자", 380f, 123f);
            PiTag(c, "패자", 256f, 248f);
            PiTag(c, "승자", 256f, 460f);
            PiTag(c, "패자", 380f, 580f);
            PiTag(c, "승자", 533f, 322f);
            PiTag(c, "패자", 553f, 420f);
        }

        private void PiTag(Transform c, string text, float x, float y)
        {
            Ui.Rect(c, $"TagBg {x}-{y}", x, y, 34f, 18f, _t.Panel);
            Ui.Label(c, $"Tag {x}-{y}", text, x, y, 34f, 18f, 12, _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private const float DashLen = 7f, DashGap = 5f;

        private void DashH(Transform c, string name, float x, float y, float w, bool on)
        {
            int n = 0;
            for (float d = 0f; d < w; d += DashLen + DashGap) Ui.Rect(c, $"{name} {n++}", x + d, y, Mathf.Min(DashLen, w - d), 2f, on ? _t.Muted : _t.Line2);
        }

        private void DashV(Transform c, string name, float x, float y, float h, bool on)
        {
            int n = 0;
            for (float d = 0f; d < h; d += DashLen + DashGap) Ui.Rect(c, $"{name} {n++}", x, y + d, 2f, Mathf.Min(DashLen, h - d), on ? _t.Muted : _t.Line2);
        }

        // 플레이인 경기 칸: 경기가 있으면 팀·점수, 아직 없으면 예상 팀. 결정전은 7·8위전 패자와 9·10위전 승자를 기다린다
        private void PlayInGameBox(Transform c, string key, PlayInKind kind, PlayInGame g, int homeId, int homeSeed, int awayId, int awaySeed, float x, float y)
        {
            int a = g?.HomeId ?? homeId, b = g?.AwayId ?? awayId;
            bool ours = a == Session.TeamId || b == Session.TeamId;
            UnityEngine.UI.Image box = Ui.Rect(c, $"PlayInGame {key}", x, y, PiGameW, PiGameH, ours ? _t.RowHi : _t.Panel2, 12);
            Ui.Border(box, ours ? _t.Accent : _t.Line, ours ? 2f : 1f);
            Transform t = box.transform;
            Ui.Label(t, "Name", Labels.PlayInName(kind), 14f, 10f, PiGameW - 28f, 22f, 14, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (a < 0)
            {
                Ui.Label(t, "Wait", "7·8위전 패자\n9·10위전 승자", 14f, 36f, PiGameW - 28f, 70f, 15, _t.Muted, TextAnchor.MiddleLeft);
                return;
            }
            bool played = g?.Played == true;
            PlayInRow(t, "Home", a, g?.HomeSeed ?? homeSeed, played, g?.HomeScore ?? 0, played && g.WinnerId == a, 40f);
            PlayInRow(t, "Away", b, g?.AwaySeed ?? awaySeed, played, g?.AwayScore ?? 0, played && g.WinnerId == b, 76f);
        }

        private void PlayInRow(Transform t, string name, int teamId, int seed, bool played, int score, bool won, float y)
        {
            Team team = Season.League.Teams[teamId];
            bool ours = teamId == Session.TeamId, lost = played && !won;
            Color color = lost ? _t.Muted : ours ? _t.AccentText : _t.Text;
            Ui.Label(t, $"{name}Seed", $"{seed}위", 14f, y, 36f, 30f, 13, _t.Muted, TextAnchor.MiddleLeft);
            Ui.TeamMark(t, $"{name}Mark", PlayInMarkX, y, PlayInMarkSize, team.Identity.Abbr, TeamUniforms.Club(team.Identity, _t.Dim).Fill);
            Ui.Label(t, $"{name}Team", team.Identity.Abbr, PlayInNameX, y, 80f, 30f, 19, color, TextAnchor.MiddleLeft, won || ours ? FontStyle.Bold : FontStyle.Normal);
            if (played) Ui.Label(t, $"{name}Score", score.ToString(), PiGameW - 64f, y, 50f, 30f, 19, won ? _t.GoodText : color, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private void PlayInResult(Transform c, string key, string head, string team, string sub, bool good, float y)
        {
            bool ours = Session.TeamId >= 0 && team == Season.League.Teams[Session.TeamId].Identity.Abbr;
            Transform t = Ui.Rect(c, $"PlayInResult {key}", PiCol3, y, PiResultW, 90f, good ? _t.GoodBg : _t.BadBg, 12).transform;
            Ui.Label(t, "Head", head, 14f, 8f, PiResultW - 28f, 18f, 12, good ? _t.GoodText : _t.BadText, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(t, "Team", team, 14f, 28f, PiResultW - 28f, 32f, 22, team == "미정" ? _t.Muted : ours ? _t.AccentText : _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(t, "Sub", sub, 14f, 62f, PiResultW - 28f, 18f, 12, _t.Sub, TextAnchor.MiddleLeft);
        }

        // r라운드의 한 컨퍼런스 시리즈 (대진이 없으면 1라운드만 지금 순위로 예상)
        private List<SeriesView> PoolSeries(PlayoffBracket bracket, int round, int pool, Conference conf)
        {
            if (bracket == null) return round == 0 ? Projected(conf).ToList() : new List<SeriesView>();
            return round < bracket.Rounds.Count ? bracket.Rounds[round].Where(s => s.Pool == pool).Select(SeriesView.Of).ToList() : new List<SeriesView>();
        }

        private void BracketColumn(string title, List<SeriesView> series, int slots, int column, float colW, float gap, float y, float h)
        {
            float x = Shell.Left + column * (colW + gap);
            bool ours = series.Any(s => s.HighId == Session.TeamId || s.LowId == Session.TeamId);
            Ui.Label(_content, $"BracketHead {column}", title, x, TopY, colW, 28f, 15, ours ? _t.AccentText : _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
            float slotH = h / slots;
            for (int i = 0; i < slots; i++)
            {
                float by = y + i * slotH + (slotH - BracketBoxH) / 2f;
                if (i < series.Count) BracketBox(series[i], x, by, colW, $"{column}-{i}", Season.Playoffs != null);
                else EmptyBox(x, by, colW, $"{column}-{i}");
            }
        }

        private void BracketBox(SeriesView s, float x, float y, float w, string key, bool showWins)
        {
            bool ours = s.HighId == Session.TeamId || s.LowId == Session.TeamId;
            UnityEngine.UI.Image box = Ui.Rect(_content, $"Series {key}", x, y, w, BracketBoxH, ours ? _t.RowHi : _t.Panel2, 10);
            Ui.Border(box, ours ? _t.Accent : _t.Line, ours ? 2f : 1f);
            BracketLine(box.transform, s.HighId, s.HighSeed, showWins ? s.HighWins : (int?)null, s.Over, s.HighWins > s.LowWins, 8f, w);
            BracketLine(box.transform, s.LowId, s.LowSeed, showWins ? s.LowWins : (int?)null, s.Over, s.LowWins > s.HighWins, 40f, w);
        }

        private void BracketLine(Transform c, int teamId, int seed, int? wins, bool over, bool ahead, float y, float w)
        {
            if (teamId < 0)
            {
                // 플레이인이 끝나야 정해지는 시드
                Ui.Label(c, $"Seed tbd{y}", seed.ToString(), 10f, y, 20f, 30f, 13, _t.Muted, TextAnchor.MiddleLeft);
                Ui.Label(c, $"Team tbd{y}", "미정", BracketNameX, y, w - 102f, 30f, 16, _t.Muted, TextAnchor.MiddleLeft);
                return;
            }
            Team team = Season.League.Teams[teamId];
            bool ours = teamId == Session.TeamId, won = over && ahead, lost = over && !ahead;
            Color color = lost ? _t.Muted : ours ? _t.AccentText : _t.Text;
            Ui.Label(c, $"Seed {teamId}", seed.ToString(), 10f, y, 20f, 30f, 13, _t.Muted, TextAnchor.MiddleLeft);
            Ui.TeamMark(c, $"Mark {teamId}", BracketMarkX, y + 2f, BracketMarkSize, team.Identity.Abbr, TeamUniforms.Club(team.Identity, _t.Dim).Fill);
            Ui.Label(c, $"Team {teamId}", team.Identity.Abbr, BracketNameX, y, w - 102f, 30f, 18, color, TextAnchor.MiddleLeft, won || ours ? FontStyle.Bold : FontStyle.Normal);
            if (wins.HasValue) Ui.Label(c, $"Wins {teamId}", wins.Value.ToString(), w - 40f, y, 28f, 30f, 20, won ? _t.GoodText : color, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        private void EmptyBox(float x, float y, float w, string key)
        {
            UnityEngine.UI.Image box = Ui.Rect(_content, $"Series {key}", x, y, w, BracketBoxH, _t.Panel, 10);
            Ui.Border(box, _t.Line);
            Ui.Label(box.transform, "Tbd", "미정", 0f, 0f, w, BracketBoxH, 16, _t.Muted, TextAnchor.MiddleCenter);
        }

        // 지금 순위로 본 1라운드 (실제 대진과 같은 순서: 1-8, 4-5, 2-7, 3-6). 플레이인 중이면 7·8번 시드는 정해질 때까지 미정
        private IEnumerable<SeriesView> Projected(Conference conf)
        {
            IReadOnlyList<TeamRecord> ranked = Season.Standings.Ranked(conf);
            PlayInTournament playIn = Season.PlayIn;
            int pool = conf == Conference.East ? EastPool : WestPool;
            int TeamOf(int seed) => playIn != null ? playIn.SeedHolder(pool, seed) : ranked[seed - 1].TeamId;
            int[] order = PlayoffBracket.SeedOrder(PlayoffSpots);
            for (int i = 0; i + 1 < order.Length; i += 2) yield return new SeriesView(TeamOf(order[i]), order[i], 0, TeamOf(order[i + 1]), order[i + 1], 0, false);
        }

        private void RoundColumn(string title, List<SeriesView> series, int column, float y, bool showWins = true)
        {
            const float colW = 380f, boxH = 78f, boxGap = 12f;
            float x = Shell.Left + column * (colW + 20f);
            Ui.Label(_content, $"Round {title}", title, x, y, colW, 26f, 18, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            for (int i = 0; i < series.Count; i++) SeriesBox(series[i], x, y + 36f + i * (boxH + boxGap), colW, boxH, $"{column}-{i}", showWins);
        }

        private void SeriesBox(SeriesView s, float x, float y, float w, float h, string key, bool showWins)
        {
            bool ours = s.HighId == Session.TeamId || s.LowId == Session.TeamId;
            Transform c = Ui.Card(_content, $"Series {key}", x, y, w, h, _t, ours ? _t.RowHi : (Color?)null).transform;
            SeriesLine(c, s.HighId, s.HighSeed, showWins ? s.HighWins : (int?)null, s.Over && s.HighWins > s.LowWins, 10f, w);
            SeriesLine(c, s.LowId, s.LowSeed, showWins ? s.LowWins : (int?)null, s.Over && s.LowWins > s.HighWins, 42f, w);
        }

        private void SeriesLine(Transform c, int teamId, int seed, int? wins, bool winner, float y, float w)
        {
            Team team = Season.League.Teams[teamId];
            bool ours = teamId == Session.TeamId;
            Color color = ours ? _t.Home : winner ? _t.Text : _t.Sub;
            FontStyle style = winner || ours ? FontStyle.Bold : FontStyle.Normal;
            Ui.Label(c, $"Team {teamId}", $"({seed}) {team.Identity.KoreanName}", 16f, y, w - 70f, 26f, 15, color, TextAnchor.MiddleLeft, style);
            if (wins.HasValue) Ui.Label(c, $"Wins {teamId}", wins.Value.ToString(), w - 50f, y, 34f, 26f, 18, color, TextAnchor.MiddleRight, FontStyle.Bold);
        }

        // 대진 칸 하나 (실제 시리즈와 예상 대진을 같은 모양으로 그린다)
        private readonly struct SeriesView
        {
            public SeriesView(int highId, int highSeed, int highWins, int lowId, int lowSeed, int lowWins, bool over)
            {
                HighId = highId;
                HighSeed = highSeed;
                HighWins = highWins;
                LowId = lowId;
                LowSeed = lowSeed;
                LowWins = lowWins;
                Over = over;
            }

            public int HighId { get; }
            public int HighSeed { get; }
            public int HighWins { get; }
            public int LowId { get; }
            public int LowSeed { get; }
            public int LowWins { get; }
            public bool Over { get; }

            public static SeriesView Of(PlayoffSeries s) => new SeriesView(s.HighId, s.HighSeed, s.HighWins, s.LowId, s.LowSeed, s.LowWins, s.IsOver);
        }

        // ── 개인 기록 ──

        private void Leaders()
        {
            List<PlayerSeasonLine> lines = Season.RegularSeasonStats.All.Where(l => l.Games > 0).ToList();
            if (lines.Count == 0)
            {
                Ui.Label(_content, "Empty", "아직 치른 경기가 없다.", Shell.Left, TopY, 600f, 24f, 16, _t.Sub);
                return;
            }
            int minGames = Mathf.Max(1, lines.Max(l => l.Games) / 2); // 경기 수가 너무 적은 선수는 뺀다
            float w = (Shell.Right - Shell.Left - Gap * 2f) / 3f, h = (BodyH - Gap) / 2f;
            for (int i = 0; i < Categories.Length; i++)
            {
                var cat = Categories[i];
                float x = Shell.Left + i % 3 * (w + Gap), y = TopY + i / 3 * (h + Gap);
                List<PlayerSeasonLine> ranked = cat.perGame
                    ? lines.Where(l => l.Games >= minGames).OrderByDescending(l => (double)cat.total(l) / l.Games).ThenBy(l => l.Player.Id).ToList()
                    : lines.OrderByDescending(cat.total).ThenBy(l => l.Player.Id).ToList();
                LeaderCard(cat.title, ranked, lines, l => cat.perGame ? ((double)cat.total(l) / l.Games).ToString("0.0") : cat.total(l).ToString(), x, y, w, h);
            }
            Ui.Label(_content, "MinGames", $"경기당 평균 · {minGames}경기 이상 뛴 선수. 3점슛은 시즌 성공 개수", Shell.Left, TopY + BodyH + 12f, 1200f, 20f, 13, _t.Muted);
        }

        // 상위 10명. 우리 팀 선수는 표기만 다르게 하고, 육성 모드에서 내가 10위 안에 없으면 맨 아래에 내 순위를 덧붙인다 (규정 경기 미달이면 순위 없이)
        private void LeaderCard(string title, List<PlayerSeasonLine> ranked, List<PlayerSeasonLine> lines, Func<PlayerSeasonLine, string> value, float x, float y, float w, float h)
        {
            List<PlayerSeasonLine> top = ranked.Take(LeadersShown).ToList();
            int myId = _shell.Player?.MyId ?? -1;
            PlayerSeasonLine mine = lines.FirstOrDefault(l => l.Player.Id == myId);
            if (mine != null && !top.Contains(mine)) top.Add(mine);
            float pitch = Mathf.Min(34f, (h - 60f) / Mathf.Max(1, top.Count));
            Transform c = Ui.Card(_content, $"Leaders {title}", x, y, w, h, _t).transform;
            Ui.Label(c, "Title", title, 20f, 14f, w - 40f, 28f, 20, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            for (int i = 0; i < top.Count; i++)
            {
                PlayerSeasonLine l = top[i];
                float ry = 52f + i * pitch;
                bool isMe = l.Player.Id == myId;
                bool ours = l.TeamId == Session.TeamId;
                Color color = _t.Text;
                if (isMe) Ui.Rect(c, $"Mine{i}", 12f, ry - 2f, w - 24f, 30f, _t.MeRow, 6);
                else if (ours) Ui.Rect(c, $"Ours{i}", 12f, ry - 2f, w - 24f, 30f, _t.RowHi, 6);
                int rank = ranked.IndexOf(l) + 1;
                Ui.Label(c, $"Rank{i}", rank > 0 ? rank.ToString() : "-", 20f, ry, 40f, 26f, 14, ours ? _t.Text : _t.Muted, TextAnchor.MiddleLeft);
                Ui.Label(c, $"Player{i}", l.Player.KoreanName, 60f, ry, w - 210f, 26f, 15, color, TextAnchor.MiddleLeft, ours ? FontStyle.Bold : FontStyle.Normal);
                _shell.AddPlayerLink(c, l.Player.Id, 60f, ry, w - 210f, 26f);
                Ui.Label(c, $"Team{i}", Season.League.Teams[l.TeamId].Identity.Abbr, w - 140f, ry, 50f, 26f, 13, _t.Sub, TextAnchor.MiddleLeft);
                Ui.Label(c, $"Value{i}", value(l), w - 86f, ry, 66f, 26f, 16, color, TextAnchor.MiddleRight, FontStyle.Bold);
            }
        }
    }
}
