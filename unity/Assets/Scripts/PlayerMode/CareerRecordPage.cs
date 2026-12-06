using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 커리어 기록 (사이드바 메뉴, 확정 시안 D12S01 · D12S02) / 은퇴 (화면 전체, D01-23 · CareerRecordPage.Retirement.cs).
    // 커리어: 제목 오른쪽에 탭 [커리어 하이 | 시즌별 기록] (커리어 하이가 처음 열리는 탭), 통산 숫자 8칸은 두 탭 모두 위에 그대로.
    // 커리어 하이 탭 = CareerRecordPage.Highs.cs, 시즌별 기록 탭 = CareerRecordPage.Seasons.cs
    public sealed partial class CareerRecordPage : IPage
    {
        private const float RightW = 520f, StackGap = 12f;   // 은퇴 화면 배치
        private const float HeadH = 68f, HeadGap = 14f, TotalsH = 68f, TotalsGap = 10f, BodyGap = 16f, SideW = 440f;
        private const float TabH = 46f;
        private const int TabFont = 18;
        private const int HighsTab = 0, SeasonsTab = 1;
        private static readonly string[] HighLabels = { "득점", "리바운드", "어시스트", "스틸", "블록", "3점 성공" };
        private static readonly string[] TabLabels = { "커리어 하이", "시즌별 기록" };

        private readonly bool _retirement;
        private Theme _t;
        private Shell _shell;
        private int _tab = HighsTab;   // 처음 열면 커리어 하이 (사용자 요청: 하이를 먼저 보고 시즌별 기록을 본다)

        public CareerRecordPage(bool retirement) => _retirement = retirement;

        public void Render(Shell shell, RectTransform content)
        {
            _t = shell.T;
            _shell = shell;
            PlayerCareerSession p = shell.Player;
            List<(CareerSeasonLine line, string record, bool current)> rows = Rows(p);
            if (_retirement) RetirementView(shell, content, p, rows);
            else CareerView(shell, content, p, rows);
        }

        private void CareerView(Shell shell, RectTransform content, PlayerCareerSession p, List<(CareerSeasonLine line, string record, bool current)> rows)
        {
            const float left = Shell.PlayerLeft, top = Shell.PlayerTop, bottom = Shell.PlayerBottom;
            float width = Shell.PlayerRight - left, tabsW = TabsWidth();
            Header(content, $"{p.Me?.KoreanName} · 프로 {rows.Count}년", "커리어 기록", left, top, width - tabsW - 24f);
            Kit.Tabs(content, "CareerTabs", Shell.PlayerRight - tabsW, top + HeadH - TabH - Kit.TabBarPad * 2f, TabLabels, _tab, _t, PickTab, TabH, TabFont);
            float y = top + HeadH + HeadGap;
            TotalsRow(content, p, rows, left, y, width);
            y += TotalsH + HeadGap;
            float h = bottom - y;
            if (_tab == SeasonsTab) SeasonsView(content, p, rows, left, y, width, h);
            else HighsView(shell, content, p, rows, left, y, width, h);
        }

        public void PickTab(int index)
        {
            UiSound.MarkSelect();
            _tab = index == SeasonsTab ? SeasonsTab : HighsTab;
            _shell?.Rebuild();
        }

        private static float TabsWidth()
        {
            float w = Kit.TabBarPad * 2f;
            for (int i = 0; i < TabLabels.Length; i++) w += Kit.TextWidth(TabLabels[i], TabFont, FontStyle.Bold) + 32f + (i > 0 ? 4f : 0f);
            return w;
        }

        // 통산 숫자 8칸 (흰 칸, 시안 D12S01)
        private void TotalsRow(Transform content, PlayerCareerSession p, List<(CareerSeasonLine line, string record, bool current)> rows, float x, float y, float w)
        {
            List<CareerSeasonLine> lines = rows.Select(r => r.line).ToList();
            int games = lines.Sum(l => l.Games), pts = lines.Sum(l => l.Points);
            int peak = rows.Count == 0 ? p.Me?.Ovr ?? 0 : lines.Max(l => l.Ovr);
            (string k, string v)[] tiles =
            {
                ("경기", games.ToString("N0")), ("통산 득점", pts.ToString("N0")), ("평균 득점", games == 0 ? "-" : (pts / (double)games).ToString("0.0")),
                ("리바운드", lines.Sum(l => l.Reb).ToString("N0")), ("어시스트", lines.Sum(l => l.Ast).ToString("N0")),
                ("최고 종합", Ovr.Scale(peak).ToString()), ("우승", $"{lines.Count(l => l.Champion)}회"), (AllStarTile, $"{AllStarMarks.Count(p.Data.Awards)}회"),
            };
            float tw = (w - TotalsGap * (tiles.Length - 1)) / tiles.Length;
            for (int i = 0; i < tiles.Length; i++)
            {
                UnityEngine.UI.Image tile = Kit.Tile(content, $"Total {tiles[i].k}", tiles[i].k, tiles[i].v, x + i * (tw + TotalsGap), y, tw, TotalsH, _t, 28);
                tile.color = _t.Panel;   // 짙은 바탕 위 흰 칸
                if (tiles[i].k != AllStarTile) continue;
                tile.color = AllStarStyle.MeRow;   // 올스타 칸은 옅은 금색 + 금색 테두리 (시안 P60Marks ①)
                Ui.Border(tile, AllStarStyle.Gold, 2f);
            }
        }

        // 2026-11-16 시안 P60Marks ①: "3점" 칸을 빼고 맨 끝에 "올스타" 칸 (칸 수 8개 그대로)
        public const string AllStarTile = "올스타";

        // 받은 상(시상식)이 먼저, 그다음 기록. 올스타 선정 글은 한 줄씩 늘어놓지 않고 우승 줄 바로 뒤에 "올스타 N회 (시즌 …)"로 모은다
        private static List<string> AwardList(PlayerCareerSession p, List<CareerSeasonLine> lines)
        {
            List<string> awards = p.Data.Awards.Where(a => !AllStarMarks.IsAllStarAward(a) && !AllRookieMarks.IsAllRookie(a)).ToList();
            List<string> list = awards.Concat(Awards(lines, p.Retired ? -1 : p.Data.SeasonGameMvps)).ToList();
            int title = list.FindIndex(a => a.StartsWith("우승 "));
            list.InsertRange(title >= 0 ? title + 1 : awards.Count, AllRookieMarks.Lines(p.Data.Awards).Concat(AllStarMarks.Lines(p.Data.Awards)));   // "올루키 1군 (시즌 1)"
            return list;
        }

        // 지난 시즌 + (은퇴 전이면) 이번 시즌 진행 중 기록
        public static List<(CareerSeasonLine line, string record, bool current)> Rows(PlayerCareerSession p)
        {
            var rows = new List<(CareerSeasonLine, string, bool)>();
            for (int i = 0; i < p.Data.Seasons.Count; i++)
            {
                rows.Add((p.Data.Seasons[i], i < p.Data.TeamRecords.Count ? p.Data.TeamRecords[i] : "", false));
            }
            if (!p.Retired && p.Me != null)
            {
                CareerSeasonLine now = CareerSeasonLine.From(p.Season, p.MyId);
                now.GameMvps = p.Data.SeasonGameMvps;
                MultiDoubles.Add(now, p.Data.SeasonDoubles);
                TeamRecord rec = p.TeamId >= 0 ? p.Season.Standings.Of(p.TeamId) : null;
                rows.Add((now, rec == null ? "" : $"{rec.Wins}승 {rec.Losses}패 (진행 중)", true));
            }
            return rows;
        }

        // thisSeason: 진행 중인 시즌의 경기 MVP 수 (은퇴했으면 -1)
        private static IEnumerable<string> Awards(List<CareerSeasonLine> lines, int thisSeason)
        {
            List<CareerSeasonLine> champs = lines.Where(l => l.Champion).ToList();
            if (champs.Count > 0) yield return $"우승 {champs.Count}회 (시즌 {string.Join(", ", champs.Select(l => l.SeasonNumber))})";
            int mvps = lines.Sum(l => l.GameMvps);
            if (lines.Count > 0) yield return thisSeason >= 0 ? $"경기 MVP 통산 {mvps}회 (이번 시즌 {thisSeason}회)" : $"경기 MVP 통산 {mvps}회";
            foreach (string doubles in Doubles(lines)) yield return doubles;
            CareerSeasonLine scorer = lines.Where(l => l.Games > 0).OrderByDescending(l => l.PointsTenths).FirstOrDefault();
            if (scorer != null) yield return $"단일 시즌 평균 {PlayerLabels.Tenths(scorer.PointsTenths)}점";
            int playoffs = lines.Sum(l => l.PlayoffGames);
            if (playoffs > 0) yield return $"플레이오프 {playoffs}경기";
            int starts = lines.Sum(l => l.Starts);
            if (starts > 0) yield return $"선발 {starts}경기";
        }

        // 통산 더블더블·트리플더블·쿼드러플더블 (한 번이라도 한 것만, 이번 시즌 진행분 포함)
        public static IEnumerable<string> Doubles(IReadOnlyList<CareerSeasonLine> lines)
        {
            int[] totals = { lines.Sum(l => l.DoubleDoubles), lines.Sum(l => l.TripleDoubles), lines.Sum(l => l.QuadrupleDoubles) };
            for (int k = 0; k < MultiDoubles.Kinds; k++)
            {
                if (totals[k] > 0) yield return $"{MultiDoubles.Names[k]} 통산 {totals[k]}회";
            }
        }
    }
}
