using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 육성 모드 소속 팀 (읽기 전용): 위에 팀 요약 한 줄, 아래 화면 전체 폭 선수 명단. 훈련·방출·트레이드는 AI 감독이 맡는다.
    // 다른 팀을 볼 때(shell.RosterTeamId)도 같은 틀 (확정 시안 D01-14)
    public sealed partial class TeamRosterPage : IPage
    {
        private const float L = Shell.PlayerLeft, R = Shell.PlayerRight, W = R - L;
        private const float SummaryY = 110f, SummaryH = 86f;
        private const float RosterY = 214f;
        private const float RowH = 46f, RowStep = 47f, RowPad = 10f, Gap = 8f;
        private const int StateColumn = 11;
        private const float NameShare = 0.52f;   // 남는 폭에서 이름 칸 몫 (나머지는 계약)

        private static readonly (string head, float w, bool right)[] Columns =
        {
            ("#", 36f, false), ("포지션", 52f, false), ("선수", 0f, false), ("종합", 64f, true), ("나이", 44f, true),
            ("경기", 48f, true), ("출전", 56f, true), ("득점", 56f, true), ("리바", 50f, true),
            ("어시", 50f, true), ("계약", 0f, false), ("상태", 136f, false),   // 종합 · 상태는 통증 표시(B안) 자리만큼 넓힌다
        };
        private const int NameColumn = 2, OvrColumn = 3, ContractColumn = 10;

        private static string DirectionName(Basketball.Sim.Trades.TeamDirection d) =>
            d == Basketball.Sim.Trades.TeamDirection.WinNow ? "윈나우" : d == Basketball.Sim.Trades.TeamDirection.Rebuild ? "리빌딩" : "균형";

        public void Render(Shell shell, RectTransform content)
        {
            Theme t = shell.T;
            PlayerCareerSession p = shell.Player;
            bool other = shell.RosterTeamId >= 0 && shell.RosterTeamId != p.TeamId;
            Team team = other ? p.League.Teams[shell.RosterTeamId] : p.Team;
            if (team == null)
            {
                Ui.Label(content, "Empty", "소속 팀이 없습니다.", L, 140f, 900f, 30f, 20, t.Sub);
                return;
            }
            if (team.Id != _tabTeam) _tab = RosterTab;   // 다른 팀을 열면 명단부터
            _tabTeam = team.Id;
            _shell = shell;
            Header(shell, content, t, team, other);
            Summary(content, t, p, shell.Session, team, other);
            if (_tab == PastTab) PastCard(content, t, p, team);
            else RosterCard(shell, content, t, p, team);
            CardTabs(content, t);
        }

        private static void Header(Shell shell, Transform content, Theme t, Team team, bool other)
        {
            string sub = other ? $"다른 구단 · {Labels.ConferenceName(team.Identity.Conference)} · 로스터는 감독이 관리합니다" : "소속 팀 · 로스터는 감독이 관리합니다";
            Ui.Label(content, "Sub", sub, L, Shell.PlayerTop, 1200f, 22f, 15, t.Sub);
            Kit.TeamName(content, "Title", team.Identity, team.Identity.KoreanName, L, Shell.PlayerTop + 22f, 48f, 40, t.Text, FontStyle.Bold, 40f, 1100f);
            if (other) Kit.Secondary(content, "BackToMyTeam", "우리 팀으로", R - 160f, 42f, 160f, 48f, t, () => shell.Navigate(Page.TeamRoster), 16);
            // 순위 등 다른 화면에서 이 팀을 열었으면 그 화면으로 돌아가는 버튼
            if (other && shell.RosterBack is Page back)
            {
                string label = back == Page.Standings ? "← 순위로" : "← 돌아가기";
                Kit.Secondary(content, "BackToPrevious", label, R - 160f - 12f - 150f, 42f, 150f, 48f, t, () => shell.Navigate(back), 16);
            }
            else Kit.Secondary(content, "TacticBookLink", "작전 안내", R - 160f, 42f, 160f, 48f, t, () => shell.Navigate(Page.TacticBook), 16);
        }

        // 팀 요약 한 줄: 전적 · 순위 · 방향 · 감독 · 팀 기조
        private static void Summary(Transform content, Theme t, PlayerCareerSession p, Career.CareerSession view, Team team, bool other)
        {
            var tiles = new List<(string label, string value)>();
            if (other)
            {
                tiles.Add(("전적", Labels.Record(p.Season.Standings.Of(team.Id))));
                tiles.Add(("컨퍼런스", Labels.ConferenceName(team.Identity.Conference)));
            }
            else
            {
                tiles.Add(("전적", Labels.Record(view.Record)));
                tiles.Add(("순위", $"{Labels.ConferenceName(team.Identity.Conference)} {view.ConferenceRank()}위"));
            }
            Basketball.Sim.Trades.TeamDirection? direction = p.Season.League.DirectionOf(team.Id);   // 규칙 판 23부터
            if (direction.HasValue) tiles.Add(("방향", DirectionName(direction.Value)));
            Basketball.Sim.Coaching.Coach coach = p.Season.League.CoachOf(team.Id);   // 규칙 판 22부터
            if (coach != null) tiles.Add(("감독", coach.KoreanName));
            tiles.Add(("팀 기조", other ? TacticCatalog.Get(p.Season.StyleOf(team.Id)).Name : PlayerLabels.StyleName(p.Season.TeamStyle(team.Id))));

            Transform card = Ui.Card(content, "Summary", L, SummaryY, W, SummaryH, t).transform;
            float tileW = (W - 32f - Gap * (tiles.Count - 1)) / tiles.Count;
            for (int i = 0; i < tiles.Count; i++)
            {
                Kit.Tile(card, $"Summary {tiles[i].label}", tiles[i].label, tiles[i].value, 16f + i * (tileW + Gap), 12f, tileW, SummaryH - 24f, t);
            }
        }

        private static void RosterCard(Shell shell, Transform content, Theme t, PlayerCareerSession p, Team team)
        {
            float cardH = Shell.PlayerBottom - RosterY;
            Transform c = Ui.Card(content, "Roster", L, RosterY, W, cardH, t).transform;
            Kit.Head(c, "RosterHead", "선수 명단", "이름을 누르면 선수 정보 · 선발 5명이 위 · 내 선수는 제자리에 강조 줄", 18f, 14f, W - 36f - TabsW(), t, 18);

            float tableW = W - 36f;
            List<Player> roster = Ordered(team.Roster, id => p.Season.InjuryGamesRemaining(id) == 0, out int starters, p.Season.Options.UsesLineupFit);
            float listY = 86f, listH = cardH - listY - 14f;
            bool overflow = roster.Count * RowStep > listH;
            float rowW = overflow ? tableW - 14f : tableW;   // 스크롤 막대 자리
            float[] xs = ColumnXs(rowW, out float[] ws);
            for (int k = 0; k < Columns.Length; k++)
            {
                Ui.Label(c, $"Head {Columns[k].head}", Columns[k].head, 18f + xs[k], 50f, ws[k], 30f, 13, t.Sub,
                    Columns[k].right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, FontStyle.Bold);
            }
            Ui.Rect(c, "HeadLine", 18f, 80f, tableW, 2f, t.Line2);

            Dictionary<int, int> numbers = JerseyNumbers.Assign(team.Roster);
            RectTransform list = Kit.Scroll(c, "RosterList", 18f, listY, tableW, listH, roster.Count * RowStep, t);
            for (int i = 0; i < roster.Count; i++) Row(shell, list, t, p, roster[i], numbers[roster[i].Id], i, i * RowStep, rowW, xs, ws);
            if (starters > 0 && starters < roster.Count) Ui.Rect(list, "BenchLine", 0f, starters * RowStep - 1f, rowW, 2f, t.Line2);
        }

        // 칸 왼쪽 위치와 폭 (줄 안쪽 여백 포함). 이름 · 계약은 남는 폭을 나눠 쓴다
        private static float[] ColumnXs(float rowW, out float[] ws)
        {
            float fixedW = 0f;
            foreach (var col in Columns) fixedW += col.w;
            float rest = rowW - RowPad * 2f - Gap * (Columns.Length - 1) - fixedW;
            ws = new float[Columns.Length];
            float[] xs = new float[Columns.Length];
            float x = RowPad;
            for (int k = 0; k < Columns.Length; k++)
            {
                ws[k] = k == NameColumn ? rest * NameShare : k == ContractColumn ? rest * (1f - NameShare) : Columns[k].w;
                xs[k] = x;
                x += ws[k] + Gap;
            }
            return xs;
        }

        // 주전을 포지션 순서(PG~C)로 먼저, 그 뒤 벤치를 종합 능력치 순으로
        public static List<Player> Ordered(IReadOnlyList<Player> roster, System.Func<int, bool> isAvailable, out int starters, bool fit = false)
        {
            int[] lineup = StartingLineup.Pick(roster, isAvailable, null, fit);   // 판 38: 시뮬과 같은 자리
            List<Player> order = lineup.Select(id => roster.First(x => x.Id == id)).ToList();
            starters = order.Count;
            order.AddRange(roster.Where(x => !lineup.Contains(x.Id)).OrderByDescending(x => x.DisplayOvr).ThenBy(x => x.Id));
            return order;
        }

        private static void Row(Shell shell, Transform c, Theme t, PlayerCareerSession p, Player pl, int number, int index, float y, float w, float[] xs, float[] ws)
        {
            bool me = pl.Id == p.MyId;
            Kit.Row(c, me ? "MeRow" : $"Row {pl.Id}", 0f, y, w, RowH, index, me, t);
            PlayerSeasonLine s = p.Season.RegularSeasonStats.Find(pl.Id);
            int g = s?.Games ?? 0;
            string Avg(int total) => g == 0 ? "-" : (total / (double)g).ToString("0.0");
            int injured = p.Season.InjuryGamesRemaining(pl.Id);
            int pain = injured > 0 ? 0 : p.Season.PainGamesLeft(pl.Id);   // 판 35 통증: 결장 없이 뛴다 (확정 시안 P61Pain ① B안)
            Contract contract = p.League.Contracts.Of(pl.Id);
            string[] cells =
            {
                number.ToString(), pl.Primary.ToString(), me ? $"{pl.KoreanName}  <b>(나)</b> ›" : $"{pl.KoreanName} ›", pl.DisplayOvr.ToString(), pl.Age.ToString(),
                g.ToString(), g == 0 ? "-" : (s.TimeDs / 600.0 / g).ToString("0.0"), Avg(s?.Points ?? 0), Avg(s?.Reb ?? 0), Avg(s?.Ast ?? 0),
                contract == null ? "-" : $"{Labels.Money(contract.CurrentSalary)} · {Labels.Contract(contract, false)}",
                pain > 0 ? HomeAwayText.PainState(pain, t.Sub) : injured <= 0 ? "출전 가능" : Labels.SeasonOut(injured, Labels.GamesLeft(p.Season, p.TeamId)) ? "시즌 아웃" : $"부상 {injured}경기",
            };
            for (int k = 0; k < Columns.Length; k++)
            {
                Color color = k == StateColumn && injured > 0 ? t.Bad : k == NameColumn ? t.AccentText : k == OvrColumn || me ? t.Text : t.Sub;
                bool bold = k == NameColumn || k == OvrColumn || me;
                if (k == OvrColumn && pain > 0)
                {
                    // 종합: 낮아진 값(주황 굵게) + 작은 회색 원래 값에 취소선 ("80 84")
                    HomeAwayText.PainOvr(c, $"Cell {pl.Id} {Columns[k].head}", PlayingHurt.DisplayOvr(pl), pl.DisplayOvr, xs[k], y, ws[k], RowH, 15, t.Sub);
                    continue;
                }
                Ui.Label(c, $"Cell {pl.Id} {Columns[k].head}", cells[k], xs[k], y, ws[k], RowH, 15, color,
                    Columns[k].right ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft, bold ? FontStyle.Bold : FontStyle.Normal);
            }
            shell.AddPlayerLink(c, pl.Id, xs[NameColumn], y, ws[NameColumn], RowH);
        }
    }
}
