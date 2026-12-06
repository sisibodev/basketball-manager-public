using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Rankings
{
    public enum HistoryView
    {
        Rank,
        PlayIn,
        Playoff,
    }

    // 지난 시즌 결과 (디자인 P23History): 순위 10위까지, 플레이인 경기, 플레이오프 대진
    public sealed partial class StandingsPage
    {
        private const int HistoryRankedTeams = 10;
        private const int FirstPlayInRank = 7;
        private const float HistoryRankRowH = 36f;
        private const float HistoryColumnGap = 28f;
        private const float HistoryGameH = 104f;
        private const float HistoryGameRowH = 34f;
        private const float HistoryBoxW = 150f;
        private const float HistoryBoxH = 64f;
        private const float HistoryBoxRowH = 30f;
        private const float HistoryBoxGap = 20f;
        private const float HistoryBracketTop = 34f;
        private const float HistoryBracketH = 384f;
        private const float HistoryChampionMark = 64f;
        private const float HistoryLineW = 2f;
        private const float LoserMarkAlpha = .55f;

        private static readonly (HistoryView view, string label)[] HistoryViews = { (HistoryView.Rank, "순위"), (HistoryView.PlayIn, "플레이인"), (HistoryView.Playoff, "플레이오프") };

        private HistoryView _historyView = HistoryView.Rank;

        public HistoryView HistoryShown => _historyView;

        public void SelectHistoryView(HistoryView view)
        {
            _historyView = view;
            _shell.Rebuild();
        }

        private void HistoryResults(Transform c, SeasonSummary s, float x, float y, float w)
        {
            if (_shell.IsPlayerMode)
            {
                // 육성 모드: 짙은 판 가로 탭 (확정 시안 D01-19)
                Kit.Tabs(c, "HistoryViews", x, y, HistoryViews.Select(v => v.label).ToList(), (int)_historyView, _t, i => SelectHistoryView(HistoryViews[i].view));
                y += 10f;   // 탭 높이 50 + 간격 10 (아래에서 50을 더한다)
            }
            float tx = x;
            foreach ((HistoryView view, string label) in HistoryViews)
            {
                if (_shell.IsPlayerMode) break;
                bool on = view == _historyView;
                float bw = label.Length * 16f + 44f;
                HistoryView picked = view;
                Ui.Button(c, $"HistoryView {view}", label, tx, y, bw, 38f, on ? _t.Accent : _t.Panel2, on ? _t.OnAccent : _t.Text, 8, () => SelectHistoryView(picked), on ? (Color?)null : _t.Line2, 15);
                tx += bw + 6f;
            }
            y += 50f;
            switch (_historyView)
            {
                case HistoryView.PlayIn:
                    HistoryPlayIn(c, s, x, y, w);
                    break;
                case HistoryView.Playoff:
                    HistoryPlayoff(c, s, x, y, w);
                    break;
                default:
                    HistoryRanks(c, s, true, x, y, (w - HistoryColumnGap) / 2f);
                    HistoryRanks(c, s, false, x + (w + HistoryColumnGap) / 2f, y, (w - HistoryColumnGap) / 2f);
                    break;
            }
        }

        private void HistoryNoResults(Transform c, string text, float x, float y, float w) =>
            Ui.Label(c, "HistoryNoResults", text, x, y + 10f, w, 30f, 17, _t.Sub);

        // ── 순위 ──

        private void HistoryRanks(Transform c, SeasonSummary s, bool east, float x, float y, float w)
        {
            bool oursHere = _shell.IsPlayerMode && s.Team(s.MyTeamId)?.East == east;
            Ui.Label(c, east ? "HeadEast" : "HeadWest", (east ? "동부" : "서부") + (oursHere ? " · 우리 컨퍼런스" : ""), x, y, w, 26f, 17, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            float ry = y + 28f;
            foreach (SeasonTeamLine t in s.Teams.Where(t => t.East == east).OrderBy(t => t.Rank).Take(HistoryRankedTeams))
            {
                if (t.Rank == FirstPlayInRank && s.PlayIn.Length > 0)
                {
                    Ui.Rect(c, $"PlayInLine {east}", x, ry + 2f, w, 2f, _t.Line2);
                    Ui.Label(c, $"PlayInHead {east}", "플레이인", x, ry + 4f, w, 20f, 12, _t.Muted);
                    ry += 24f;
                }
                HistoryRankRow(c, s, t, east, x, ry, w);
                ry += HistoryRankRowH;
            }
        }

        private void HistoryRankRow(Transform c, SeasonSummary s, SeasonTeamLine t, bool east, float x, float y, float w)
        {
            string key = $"{east} {t.Rank}";
            bool ours = t.TeamId == s.MyTeamId;
            bool player = _shell.IsPlayerMode;
            if (ours && player) Kit.Row(c, $"OurRow {key}", x - 6f, y, w + 12f, HistoryRankRowH, 0, true, _t);
            else if (ours) Ui.Rect(c, $"OurRow {key}", x - 6f, y, w + 12f, HistoryRankRowH, _t.MeRow, 6);
            Ui.Label(c, $"Rank {key}", t.Rank.ToString(), x, y, 26f, HistoryRankRowH, 15, _t.Muted, TextAnchor.MiddleLeft);
            if (player && t.TeamId >= 0 && t.TeamId < Season.League.Teams.Count) Kit.Mark(c, $"TeamMark {key}", Season.League.Teams[t.TeamId].Identity, x + 28f, y + 5f, 26f);
            else Ui.TeamMark(c, $"TeamMark {key}", x + 28f, y + 5f, 26f, t.Abbr, _t.Dim);
            Ui.Label(c, $"Team {key}", t.Name, x + 62f, y, w - 62f - 216f, HistoryRankRowH, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, $"Record {key}", $"{t.Wins}-{t.Losses}", x + w - 212f, y, 60f, HistoryRankRowH, 15, _t.Text, TextAnchor.MiddleLeft);
            Ui.Label(c, $"Finish {key}", t.Finish, x + w - 150f, y, 150f, HistoryRankRowH, 14, t.Finish == "우승" ? _t.AccentText : _t.Sub, TextAnchor.MiddleRight);
        }

        // ── 플레이인 ──

        private void HistoryPlayIn(Transform c, SeasonSummary s, float x, float y, float w)
        {
            if (s.PlayIn.Length == 0)
            {
                HistoryNoResults(c, "이 시즌은 플레이인 기록이 남아 있지 않습니다", x, y, w);
                return;
            }
            float cw = (w - HistoryColumnGap) / 2f;
            HistoryPlayInColumn(c, s, 0, x, y, cw);
            HistoryPlayInColumn(c, s, 1, x + cw + HistoryColumnGap, y, cw);
        }

        private void HistoryPlayInColumn(Transform c, SeasonSummary s, int pool, float x, float y, float w)
        {
            Ui.Label(c, $"PlayInPool {pool}", pool == 0 ? "동부" : "서부", x, y, w, 26f, 17, _t.Text, TextAnchor.UpperLeft, FontStyle.Bold);
            float gy = y + 30f;
            List<SeasonPlayInLine> games = s.PlayIn.Where(g => g.Pool == pool).ToList();
            foreach (SeasonPlayInLine g in games)
            {
                HistoryPlayInGame(c, s, g, x, gy, w);
                gy += HistoryGameH + 8f;
            }
            HistorySeed(c, s, $"{pool} 7", "7번 시드", games.FirstOrDefault(g => g.Kind == PlayInKind.SevenEight), x, gy, w / 2f);
            HistorySeed(c, s, $"{pool} 8", "8번 시드", games.FirstOrDefault(g => g.Kind == PlayInKind.Final), x + w / 2f, gy, w / 2f);
        }

        private void HistoryPlayInGame(Transform c, SeasonSummary s, SeasonPlayInLine g, float x, float y, float w)
        {
            string key = $"{g.Pool} {g.Kind}";
            Transform box = Ui.Rect(c, $"PlayIn {key}", x, y, w, HistoryGameH, _t.Panel2, 10).transform;
            Ui.Label(box, "Kind", Labels.PlayInName(g.Kind), 16f, 8f, w - 32f, 20f, 13, _t.Muted);
            HistoryGameRow(box, s, g.HomeId, g.HomeSeed, g.HomeScore, g.WinnerId == g.HomeId, 30f, w);
            HistoryGameRow(box, s, g.AwayId, g.AwaySeed, g.AwayScore, g.WinnerId == g.AwayId, 30f + HistoryGameRowH, w);
        }

        private void HistoryGameRow(Transform box, SeasonSummary s, int teamId, int seed, int score, bool won, float y, float w)
        {
            SeasonTeamLine t = s.Team(teamId);
            FontStyle weight = won ? FontStyle.Bold : FontStyle.Normal;
            Color ink = won ? _t.Text : _t.Muted;
            Ui.Label(box, $"Seed {teamId}", seed.ToString(), 16f, y, 20f, HistoryGameRowH, 13, ink, TextAnchor.MiddleRight, weight);
            HistoryMark(box, $"Mark {teamId}", 44f, y + 4f, 26f, t?.Abbr ?? "", won);
            Ui.Label(box, $"Team {teamId}", t?.Name ?? "", 78f, y, w - 78f - 70f, HistoryGameRowH, 16, ink, TextAnchor.MiddleLeft, weight);
            Ui.Label(box, $"Score {teamId}", score.ToString(), w - 66f, y, 50f, HistoryGameRowH, 16, ink, TextAnchor.MiddleRight, weight);
        }

        private void HistorySeed(Transform c, SeasonSummary s, string key, string label, SeasonPlayInLine game, float x, float y, float w)
        {
            SeasonTeamLine t = game == null ? null : s.Team(game.WinnerId);
            if (t == null) return;
            Ui.Label(c, $"SeedHead {key}", label, x, y, 66f, 34f, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.TeamMark(c, $"SeedMark {key}", x + 68f, y + 5f, 24f, t.Abbr, _t.Dim);
            Ui.Label(c, $"SeedTeam {key}", t.Name, x + 98f, y, w - 98f, 34f, 15, _t.Sub, TextAnchor.MiddleLeft);
        }

        private void HistoryMark(Transform parent, string name, float x, float y, float size, string abbr, bool won)
        {
            if (_shell.IsPlayerMode)
            {
                // 육성 모드: 흰 동그라미 안 마크, 진 팀은 옅게
                Basketball.Sim.Model.Team team = Season.League.Teams.FirstOrDefault(tm => tm.Identity.Abbr == abbr);
                if (team != null)
                {
                    UnityEngine.UI.Image circle = Kit.Mark(parent, name, team.Identity, x, y, size);
                    if (!won) circle.gameObject.AddComponent<CanvasGroup>().alpha = LoserMarkAlpha;
                    return;
                }
            }
            UnityEngine.UI.Image mark = Ui.TeamMark(parent, name, x, y, size, abbr, _t.Dim);
            if (won) return;
            Color faded = mark.color;
            faded.a = LoserMarkAlpha;
            mark.color = faded;
        }

        // ── 플레이오프: 왼쪽 서부, 가운데 파이널, 오른쪽 동부 ──

        private void HistoryPlayoff(Transform c, SeasonSummary s, float x, float y, float w)
        {
            int perPool = s.Series.Count(l => l.Round == 1 && l.Pool == EastPool);
            if (perPool == 0 || s.Series.All(l => l.Pool != WestPool))
            {
                HistoryNoResults(c, "이 시즌은 플레이오프 대진 기록이 남아 있지 않습니다", x, y, w);
                return;
            }
            int confRounds = 1;
            for (int n = perPool; n > 1; n /= 2) confRounds++;
            int columns = confRounds * 2 + 1;
            float left = x + (w - (columns * HistoryBoxW + (columns - 1) * HistoryBoxGap)) / 2f;
            float ColumnX(int column) => left + column * (HistoryBoxW + HistoryBoxGap);
            float BoxY(int round, int index)
            {
                float slot = HistoryBracketH / (perPool >> round);
                return y + HistoryBracketTop + index * slot + (slot - HistoryBoxH) / 2f;
            }
            List<SeasonSeriesLine> Pool(int round, int pool) => s.Series.Where(l => l.Round == round + 1 && l.Pool == pool).ToList();

            // 줄 먼저, 칸은 그 위에
            for (int r = 0; r < confRounds; r++)
            {
                int round = r;
                float NextY(int index) => round + 1 < confRounds ? BoxY(round + 1, index / 2) : BoxY(confRounds - 1, 0);
                HistoryPoolLines(c, Pool(r, WestPool), ColumnX(r), r, true, index => BoxY(round, index), NextY);
                HistoryPoolLines(c, Pool(r, EastPool), ColumnX(columns - 1 - r), r, false, index => BoxY(round, index), NextY);
            }
            for (int r = 0; r < confRounds; r++)
            {
                string name = Labels.RoundName(new PlayoffSeries[(perPool >> r) * 2], r);
                HistoryBracketHead(c, $"West {r}", name, ColumnX(r), y);
                HistoryBracketHead(c, $"East {r}", name, ColumnX(columns - 1 - r), y);
                List<SeasonSeriesLine> west = Pool(r, WestPool), east = Pool(r, EastPool);
                for (int i = 0; i < west.Count; i++) HistoryBox(c, s, west[i], ColumnX(r), BoxY(r, i));
                for (int i = 0; i < east.Count; i++) HistoryBox(c, s, east[i], ColumnX(columns - 1 - r), BoxY(r, i));
            }

            float finalY = BoxY(confRounds - 1, 0);
            HistoryBracketHead(c, "Final", "파이널", ColumnX(confRounds), y);
            SeasonSeriesLine finals = s.Series.FirstOrDefault(l => l.Round == confRounds + 1);
            if (finals != null) HistoryBox(c, s, finals, ColumnX(confRounds), finalY);
            HistoryChampion(c, s, ColumnX(confRounds), finalY);
            float bottom = y + HistoryBracketTop + HistoryBracketH;
            Ui.Label(c, "SideWest", "서부", ColumnX(0), bottom, HistoryBoxW, 22f, 13, _t.Muted);
            Ui.Label(c, "SideEast", "동부", ColumnX(columns - 1), bottom, HistoryBoxW, 22f, 13, _t.Muted, TextAnchor.UpperRight);
        }

        private void HistoryBracketHead(Transform c, string key, string text, float x, float y) =>
            Ui.Label(c, $"HistoryRound {key}", text, x, y, HistoryBoxW, 24f, 14, _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);

        private void HistoryChampion(Transform c, SeasonSummary s, float x, float finalY)
        {
            SeasonTeamLine champ = s.Team(s.ChampionId);
            if (champ == null) return;
            float top = finalY - HistoryChampionMark - 48f;
            Ui.TeamMark(c, "BracketChampion", x + (HistoryBoxW - HistoryChampionMark) / 2f, top, HistoryChampionMark, champ.Abbr, _t.Dim);
            Ui.Label(c, "BracketChampionName", $"우승 {champ.Abbr}", x, top + HistoryChampionMark + 2f, HistoryBoxW, 24f, 15, _t.AccentText, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 이긴 팀의 줄에서 다음 라운드 칸의 가운데로 잇는 선
        private void HistoryPoolLines(Transform c, List<SeasonSeriesLine> series, float boxX, int round, bool toRight, System.Func<int, float> boxY, System.Func<int, float> nextBoxY)
        {
            for (int k = 0; k < series.Count; k++)
            {
                bool highWon = series[k].HighWins > series[k].LowWins;
                float fromY = boxY(k) + 2f + (highWon ? HistoryBoxRowH / 2f : HistoryBoxRowH * 1.5f);
                float toY = nextBoxY(k) + HistoryBoxH / 2f;
                float fromX = toRight ? boxX + HistoryBoxW : boxX - HistoryBoxGap;
                HistoryElbow(c, $"{(toRight ? "West" : "East")} {round} {k}", fromX, fromY, toY, toRight);
            }
        }

        private void HistoryElbow(Transform c, string key, float x, float fromY, float toY, bool toRight)
        {
            float half = HistoryBoxGap / 2f;
            float nearX = toRight ? x : x + half, farX = toRight ? x + half : x;
            Ui.Rect(c, $"LineFrom {key}", nearX, fromY - HistoryLineW / 2f, half, HistoryLineW, _t.Accent);
            Ui.Rect(c, $"LineUp {key}", x + half - HistoryLineW / 2f, Mathf.Min(fromY, toY) - HistoryLineW / 2f, HistoryLineW, Mathf.Abs(toY - fromY) + HistoryLineW, _t.Accent);
            Ui.Rect(c, $"LineTo {key}", farX, toY - HistoryLineW / 2f, half, HistoryLineW, _t.Accent);
        }

        private void HistoryBox(Transform c, SeasonSummary s, SeasonSeriesLine l, float x, float y)
        {
            Transform box = Ui.Rect(c, $"HistorySeries {l.Round} {l.Pool} {l.HighId}", x, y, HistoryBoxW, HistoryBoxH, _t.Panel2, 8).transform;
            HistoryBoxRow(box, s, l.HighId, l.HighSeed, l.HighWins, l.HighWins > l.LowWins, 2f);
            HistoryBoxRow(box, s, l.LowId, l.LowSeed, l.LowWins, l.LowWins > l.HighWins, 2f + HistoryBoxRowH);
        }

        private void HistoryBoxRow(Transform box, SeasonSummary s, int teamId, int seed, int wins, bool won, float y)
        {
            SeasonTeamLine t = s.Team(teamId);
            FontStyle weight = won ? FontStyle.Bold : FontStyle.Normal;
            Color ink = won ? _t.Text : _t.Muted;
            Ui.Label(box, $"Seed {teamId}", seed.ToString(), 6f, y, 14f, HistoryBoxRowH, 12, ink, TextAnchor.MiddleRight, weight);
            HistoryMark(box, $"Mark {teamId}", 24f, y + 4f, 22f, t?.Abbr ?? "", won);
            Ui.Label(box, $"Team {teamId}", t?.Abbr ?? "", 52f, y, 62f, HistoryBoxRowH, 14, ink, TextAnchor.MiddleLeft, weight);
            Ui.Label(box, $"Wins {teamId}", wins.ToString(), HistoryBoxW - 30f, y, 22f, HistoryBoxRowH, 14, ink, TextAnchor.MiddleRight, weight);
        }
    }
}
