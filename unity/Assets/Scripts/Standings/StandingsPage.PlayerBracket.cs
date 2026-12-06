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
    // 육성 모드 플레이오프 대진 (확정 시안 D01-18): 우리 팀 한 줄 + 왼쪽 서부 · 가운데 파이널 · 오른쪽 동부, 칸 사이 토너먼트 선(우리 팀 길은 굵게).
    // 플레이인 (확정 시안 D04-07): 컨퍼런스마다 7·8위전 · 9·10위전 → 결정전 → 결과
    public sealed partial class StandingsPage
    {
        private const float PBoxH = 84f, PLineThin = 3f, PLineOurs = 5f;

        // ── 대진 ──

        private void PlayerBracketTab()
        {
            PlayoffBracket bracket = Season.Playoffs;
            bool twoPools = bracket == null ? HasTwoConferences : bracket.Rounds[0].Any(s => s.Pool == WestPool);
            if (!twoPools)
            {
                Bracket();   // 컨퍼런스가 하나뿐인 리그: 예전 대진 그대로
                return;
            }
            OurPlayoffLine(bracket);
            PlayerMirroredBracket(bracket, PBodyY + POurLineH + PGap);
        }

        // 우리 팀 한 줄: 시드 · 지금 라운드 · 상대 · 시리즈 전적
        private void OurPlayoffLine(PlayoffBracket bracket)
        {
            int team = Session.TeamId;
            if (team < 0) return;
            (string title, List<(string k, string v)> tiles) = bracket == null ? ProjectedLine(team) : SeriesLine(bracket, team);
            OurLine("OurLine", title, tiles, PBodyY);
        }

        private (string, List<(string k, string v)>) ProjectedLine(int team)
        {
            Conference conf = Season.Standings.Of(team).Team.Identity.Conference;
            string confName = Labels.ConferenceName(conf);
            IReadOnlyList<TeamRecord> ranked = Season.Standings.Ranked(conf);
            int rank = ranked.ToList().FindIndex(r => r.TeamId == team) + 1;
            PlayInGame pi = Season.PlayIn?.Pending.FirstOrDefault(g => g.Involves(team));
            if (pi != null)
            {
                int opp = pi.HomeId == team ? pi.AwayId : pi.HomeId;
                return ($"우리 팀 · {confName} {rank}위", new List<(string, string)>
                {
                    ("지금 라운드", "플레이인"), ("상대", $"{Labels.PlayInName(pi.Kind)} · {Abbr(opp)}"), ("시리즈", "단판"),
                });
            }
            if (rank <= 0 || rank > DirectSpots)
            {
                string state = HasPlayIn && rank <= PlayInTournament.LastSeed ? "플레이인 예정" : "플레이오프 진출권 밖";
                return ($"우리 팀 · {confName} {rank}위", new List<(string, string)> { ("지금 라운드", state) });
            }
            int oppSeed = PlayoffSpots + 1 - rank;
            int pool = conf == Conference.East ? EastPool : WestPool;
            int oppId = Season.PlayIn != null ? Season.PlayIn.SeedHolder(pool, oppSeed) : oppSeed - 1 < ranked.Count ? ranked[oppSeed - 1].TeamId : -1;
            string opponent = oppId < 0 ? $"{oppSeed}번 시드 · 플레이인 뒤 결정" : $"{oppSeed}번 시드 {Abbr(oppId)}";
            return ($"우리 팀 · {confName} {rank}번 시드 (예상)", new List<(string, string)>
            {
                ("지금 라운드", "1라운드 (예상)"), ("상대", opponent), ("시리즈", $"0 - 0 · {PlayoffSeries.MaxGames}전 {PlayoffSeries.WinsNeeded}선승"),
            });
        }

        private (string, List<(string k, string v)>) SeriesLine(PlayoffBracket bracket, int team)
        {
            PlayoffSeries mine = null;
            int round = -1;
            for (int r = bracket.Rounds.Count - 1; r >= 0 && mine == null; r--)
            {
                mine = bracket.Rounds[r].FirstOrDefault(s => s.HighId == team || s.LowId == team);
                round = r;
            }
            if (mine == null) return ("우리 팀 · 플레이오프 진출 못 함", new List<(string, string)> { ("지금 라운드", "시즌 끝") });
            bool high = mine.HighId == team;
            int seed = high ? mine.HighSeed : mine.LowSeed, oppSeed = high ? mine.LowSeed : mine.HighSeed;
            int us = high ? mine.HighWins : mine.LowWins, them = high ? mine.LowWins : mine.HighWins;
            string conf = mine.Pool == EastPool ? "동부 " : mine.Pool == WestPool ? "서부 " : "";
            string roundName = Labels.RoundName(bracket.Rounds[round], round);
            string state = !mine.IsOver ? roundName : mine.WinnerId != team ? $"{roundName} 탈락" : bracket.ChampionId == team ? "우승" : $"{roundName} 통과";
            return ($"우리 팀 · {conf}{seed}번 시드", new List<(string, string)>
            {
                ("지금 라운드", state), ("상대", $"{oppSeed}번 시드 {Abbr(high ? mine.LowId : mine.HighId)}"),
                ("시리즈", $"{us} - {them} · {PlayoffSeries.MaxGames}전 {PlayoffSeries.WinsNeeded}선승"),
            });
        }

        private string Abbr(int teamId) => teamId < 0 ? "미정" : Season.League.Teams[teamId].Identity.Abbr;

        private void PlayerMirroredBracket(PlayoffBracket bracket, float top)
        {
            int perPool = bracket == null ? PlayoffSpots / 2 : bracket.Rounds[0].Count(s => s.Pool == EastPool);
            int confRounds = 1;
            for (int n = perPool; n > 1; n /= 2) confRounds++;
            int columns = confRounds * 2 + 1;
            const float gap = 20f;
            float colW = (PW - (columns - 1) * gap) / columns;
            float areaY = top + 40f, areaH = PBottom - PNoteH - 8f - areaY;
            float ColX(int c) => PL + c * (colW + gap);
            float Mid(int r, int i) => areaY + (i + 0.5f) * areaH / Math.Max(1, perPool >> r);

            // 연결선을 먼저 그린다 (칸이 위에 덮인다)
            for (int r = 0; r < confRounds; r++)
            {
                int slots = Math.Max(1, perPool >> r);
                int round = r;
                float NextMid(int i) => round + 1 < confRounds ? Mid(round + 1, i / 2) : areaY + areaH / 2f;
                List<SeriesView> west = PoolSeries(bracket, r, WestPool, Conference.West), east = PoolSeries(bracket, r, EastPool, Conference.East);
                for (int i = 0; i < slots; i++)
                {
                    PlayerElbow($"LineW {r}-{i}", ColX(r) + colW, Mid(r, i), ColX(r + 1), NextMid(i), i < west.Count && OnOurPath(west[i]));
                    PlayerElbow($"LineE {r}-{i}", ColX(columns - 1 - r), Mid(r, i), ColX(columns - 2 - r) + colW, NextMid(i), i < east.Count && OnOurPath(east[i]));
                }
            }
            for (int r = 0; r < confRounds; r++)
            {
                int slots = Math.Max(1, perPool >> r);
                string name = Labels.RoundName(new PlayoffSeries[slots * 2], r);
                PlayerBracketColumn($"서부 {name}", PoolSeries(bracket, r, WestPool, Conference.West), slots, r, ColX(r), colW, top, areaY, areaH);
                PlayerBracketColumn($"동부 {name}", PoolSeries(bracket, r, EastPool, Conference.East), slots, columns - 1 - r, ColX(columns - 1 - r), colW, top, areaY, areaH);
            }
            List<SeriesView> finals = bracket != null && bracket.Rounds.Count > confRounds ? bracket.Rounds[confRounds].Select(SeriesView.Of).ToList() : new List<SeriesView>();
            PlayerBracketColumn("파이널", finals, 1, confRounds, ColX(confRounds), colW, top, areaY, areaH);
            PlayerNote("BracketNote", BracketNoteText(bracket));
        }

        private string BracketNoteText(PlayoffBracket bracket)
        {
            if (bracket != null && bracket.ChampionId.HasValue) return $"우승: {Season.League.Teams[bracket.ChampionId.Value].Identity.KoreanName}";
            if (Season.PlayIn != null && bracket == null) return "플레이인이 끝나면 7·8번 시드가 정해집니다 · 플레이인 탭에서 볼 수 있습니다";
            if (bracket == null) return "정규 시즌이 끝나면 시작합니다 · 1라운드는 지금 순위로 본 예상 대진 · 굵은 선 = 우리 팀 길";
            return $"{PlayoffSeries.WinsNeeded}승 먼저 하면 다음 라운드 · 굵은 선 = 우리 팀 길 · 왼쪽 서부, 오른쪽 동부, 가운데 파이널";
        }

        // 우리 팀이 지나왔거나 지나갈 길: 우리 팀이 든 시리즈 (지면 거기서 끝)
        private bool OnOurPath(SeriesView s)
        {
            int team = Session.TeamId;
            if (team < 0 || (s.HighId != team && s.LowId != team)) return false;
            if (!s.Over) return true;
            return s.HighId == team ? s.HighWins > s.LowWins : s.LowWins > s.HighWins;
        }

        // 칸과 칸을 잇는 꺾인 선 (가로 → 세로 → 가로). 우리 팀 길은 굵게
        private void PlayerElbow(string name, float x0, float y0, float x1, float y1, bool ours)
        {
            float thick = ours ? PLineOurs : PLineThin, mid = (x0 + x1) / 2f;
            Ui.Rect(_content, $"{name} a", Mathf.Min(x0, mid), y0 - thick / 2f, Mathf.Abs(mid - x0), thick, _t.Accent);
            Ui.Rect(_content, $"{name} b", mid - thick / 2f, Mathf.Min(y0, y1) - thick / 2f, thick, Mathf.Abs(y1 - y0) + thick, _t.Accent);
            Ui.Rect(_content, $"{name} c", Mathf.Min(mid, x1), y1 - thick / 2f, Mathf.Abs(x1 - mid), thick, _t.Accent);
        }

        private void PlayerBracketColumn(string title, List<SeriesView> series, int slots, int column, float x, float colW, float top, float y, float h)
        {
            bool ours = series.Any(s => s.HighId == Session.TeamId || s.LowId == Session.TeamId);
            Ui.Label(_content, $"BracketHead {column}", title, x, top, colW, 28f, 15, ours ? _t.AccentText : _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
            float slotH = h / slots;
            for (int i = 0; i < slots; i++)
            {
                float by = y + i * slotH + (slotH - PBoxH) / 2f;
                if (i < series.Count)
                {
                    PlayerSeriesBox(series[i], x, by, colW, $"{column}-{i}", Season.Playoffs != null);
                    continue;
                }
                Transform empty = Ui.Card(_content, $"Series {column}-{i}", x, by, colW, PBoxH, _t, _t.Panel2).transform;
                Ui.Label(empty, "Tbd", "미정", 0f, 0f, colW, PBoxH, 17, _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
        }

        private void PlayerSeriesBox(SeriesView s, float x, float y, float w, string key, bool showWins)
        {
            bool ours = s.HighId == Session.TeamId || s.LowId == Session.TeamId;
            Image box = Ui.Card(_content, $"Series {key}", x, y, w, PBoxH, _t, ours ? _t.MeRow : (Color?)null);
            if (ours) Ui.Border(box, _t.Me, 3f);
            PlayerSeriesRow(box.transform, s.HighId, s.HighSeed, showWins ? s.HighWins : (int?)null, s.Over, s.HighWins > s.LowWins, 10f, w);
            PlayerSeriesRow(box.transform, s.LowId, s.LowSeed, showWins ? s.LowWins : (int?)null, s.Over, s.LowWins > s.HighWins, 44f, w);
        }

        private void PlayerSeriesRow(Transform c, int teamId, int seed, int? wins, bool over, bool ahead, float y, float w)
        {
            const float rowH = 30f, mark = 26f;
            Ui.Label(c, teamId < 0 ? $"Seed tbd{y}" : $"Seed {teamId}", seed.ToString(), 12f, y, 22f, rowH, 17, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (teamId < 0)
            {
                Ui.Label(c, $"Team tbd{y}", "미정", 38f, y, w - 80f, rowH, 18, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);   // 플레이인이 끝나야 정해지는 시드
                return;
            }
            Team team = Season.League.Teams[teamId];
            bool ours = teamId == Session.TeamId, won = over && ahead, lost = over && !ahead;
            Color color = lost ? _t.Sub : _t.Text;
            Kit.Mark(c, $"Mark {teamId}", team.Identity, 38f, y + (rowH - mark) / 2f, mark);
            Ui.Label(c, $"Team {teamId}", team.Identity.Abbr, 38f + mark + 6f, y, w - 120f, rowH, 19, color, TextAnchor.MiddleLeft,
                won || ours || !over ? FontStyle.Bold : FontStyle.Normal);
            if (wins.HasValue) Ui.Label(c, $"Wins {teamId}", wins.Value.ToString(), w - 44f, y, 32f, rowH, 24, won ? _t.GoodText : color, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }

        // ── 플레이인 (A 배치) ──

        private const float PPiGameW = 236f, PPiGameH = 130f, PPiResultW = 190f, PPiResultH = 100f;
        private const float PPiCol1 = 20f, PPiCol2 = 290f, PPiCol3 = 548f;
        private const float PPiSevenY = 96f, PPiFinalY = 336f, PPiNineY = 576f;
        private const float PPiLine = 3f;

        private void PlayerPlayInTab()
        {
            if (!HasPlayIn)
            {
                Ui.Label(_content, "NoPlayIn", "이 리그는 플레이인 없이 바로 플레이오프를 치릅니다", PL, PBodyY, 1200f, 30f, 18, _t.Sub);
                return;
            }
            float w = (PW - PGap) / 2f, h = PBottom - PNoteH - PBodyY;
            PlayerPlayInPanel("서부 플레이인", WestPool, Conference.West, PL, PBodyY, w, h);
            PlayerPlayInPanel("동부 플레이인", EastPool, Conference.East, PL + w + PGap, PBodyY, w, h);
            PlayerNote("PlayInNote", Season.PlayIn == null ? "정규 시즌이 끝나면 시작합니다 · 지금 순위로 본 예상 · 모두 단판"
                : "모두 단판 · 7·8위전 승자 = 7번 시드, 결정전 승자 = 8번 시드 · 나머지 탈락 · 실선 = 이긴 팀, 점선 = 진 팀");
        }

        private void PlayerPlayInPanel(string title, int pool, Conference conf, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(_content, $"PlayInPanel {pool}", x, y, w, h, _t).transform;
            Ui.Label(c, "Title", title, 24f, 12f, w - 48f, 40f, 26, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "Day1", "1일째", PPiCol1, 62f, PPiGameW, 22f, 15, _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "Day2", "2일째", PPiCol2, 62f, PPiGameW, 22f, 15, _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(c, "Result", "결과", PPiCol3, 62f, PPiResultW, 22f, 15, _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);

            PlayInTournament p = Season.PlayIn;
            PlayInGame seven = p?.Game(pool, PlayInKind.SevenEight), nine = p?.Game(pool, PlayInKind.NineTen), final = p?.Game(pool, PlayInKind.Final);
            IReadOnlyList<TeamRecord> ranked = Season.Standings.Ranked(conf);
            bool played7 = seven?.Played == true, played9 = nine?.Played == true, playedF = final?.Played == true;

            PlayerPlayInLines(c, played7, played9, playedF);
            PlayerPlayInGame(c, $"{pool}-7", PlayInKind.SevenEight, seven, ranked[6].TeamId, 7, ranked[7].TeamId, 8, PPiCol1, PPiSevenY);
            PlayerPlayInGame(c, $"{pool}-9", PlayInKind.NineTen, nine, ranked[8].TeamId, 9, ranked[9].TeamId, 10, PPiCol1, PPiNineY);
            PlayerPlayInGame(c, $"{pool}-F", PlayInKind.Final, final, -1, 0, -1, 0, PPiCol2, PPiFinalY);

            int top1 = p != null ? p.SeedHolder(pool, 1) : ranked[0].TeamId, top2 = p != null ? p.SeedHolder(pool, 2) : ranked[1].TeamId;
            PlayerPlayInResult(c, $"{pool}-s7", played7 ? "7번 시드 확정" : "7번 시드", played7 ? seven.WinnerId : -1, $"1라운드 vs 2번 시드 {Abbr(top2)}", true, 108f);
            PlayerPlayInResult(c, $"{pool}-s8", playedF ? "8번 시드 확정" : "8번 시드", playedF ? final.WinnerId : -1, $"1라운드 vs 1번 시드 {Abbr(top1)}", true, 336f);
            PlayerPlayInResult(c, $"{pool}-oF", "탈락", playedF ? final.LoserId : -1, "결정전 패자", false, 476f);
            PlayerPlayInResult(c, $"{pool}-o9", "탈락", played9 ? nine.LoserId : -1, "9·10위전 패자", false, 630f);
        }

        // 승자는 실선(강조색), 패자는 점선. 경기 전에는 옅게
        private void PlayerPlayInLines(Transform c, bool played7, bool played9, bool playedF)
        {
            void Win(string n, float x, float y, float w, float h, bool on) => Ui.Rect(c, n, x, y, w, h, on ? _t.Accent : _t.Line2);
            Win("Win7", 256f, 156f, 292f, PPiLine, played7);
            Win("Win9 a", 256f, 636f, 9f, PPiLine, played9);
            Win("Win9 b", 262f, 438f, PPiLine, 201f, played9);
            Win("Win9 c", 262f, 438f, 28f, PPiLine, played9);
            Win("WinF", 526f, 384f, 22f, PPiLine, playedF);

            PlayerDashH(c, "Lose7 a", 256f, 198f, 19f, played7);
            PlayerDashV(c, "Lose7 b", 272f, 198f, 200f, played7);
            PlayerDashH(c, "Lose7 c", 272f, 396f, 18f, played7);
            PlayerDashH(c, "Lose9", 256f, 678f, 292f, played9);
            PlayerDashH(c, "LoseF a", 526f, 438f, 12f, playedF);
            PlayerDashV(c, "LoseF b", 535f, 438f, 88f, playedF);
            PlayerDashH(c, "LoseF c", 535f, 524f, 13f, playedF);

            PlayerPiTag(c, "승자", 402f, 158f, played7, true);
            PlayerPiTag(c, "패자", 274f, 276f, played7, false);
            PlayerPiTag(c, "승자", 264f, 542f, played9, true);
            PlayerPiTag(c, "패자", 402f, 680f, played9, false);
        }

        // 선 위 작은 글 (가운데 좌표)
        private void PlayerPiTag(Transform c, string text, float cx, float cy, bool on, bool win)
        {
            float w = Kit.TextWidth(text, 13, FontStyle.Bold) + 12f;
            Ui.Rect(c, $"TagBg {cx}-{cy}", cx - w / 2f, cy - 10f, w, 20f, _t.Panel);
            Ui.Label(c, $"Tag {cx}-{cy}", text, cx - w / 2f, cy - 10f, w, 20f, 13, on && win ? _t.AccentText : _t.Sub, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        private void PlayerDashH(Transform c, string name, float x, float y, float w, bool on)
        {
            int n = 0;
            for (float d = 0f; d < w; d += DashLen + DashGap) Ui.Rect(c, $"{name} {n++}", x + d, y, Mathf.Min(DashLen, w - d), PPiLine, on ? _t.Sub : _t.Line2);
        }

        private void PlayerDashV(Transform c, string name, float x, float y, float h, bool on)
        {
            int n = 0;
            for (float d = 0f; d < h; d += DashLen + DashGap) Ui.Rect(c, $"{name} {n++}", x, y + d, PPiLine, Mathf.Min(DashLen, h - d), on ? _t.Sub : _t.Line2);
        }

        // 플레이인 경기 칸: 경기가 있으면 팀 · 점수, 아직 없으면 예상 팀. 결정전은 7·8위전 패자와 9·10위전 승자를 기다린다
        private void PlayerPlayInGame(Transform c, string key, PlayInKind kind, PlayInGame g, int homeId, int homeSeed, int awayId, int awaySeed, float x, float y)
        {
            int a = g?.HomeId ?? homeId, b = g?.AwayId ?? awayId;
            bool ours = a == Session.TeamId || b == Session.TeamId;
            Image box = Ui.Rect(c, $"PlayInGame {key}", x, y, PPiGameW, PPiGameH, ours ? _t.MeRow : _t.Panel2, 14);
            Ui.Border(box, ours ? _t.Me : _t.Line2, ours ? 2f : 1f);
            Transform t = box.transform;
            Ui.Label(t, "Name", Labels.PlayInName(kind), 14f, 8f, PPiGameW - 28f, 24f, 15, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (a < 0)
            {
                Ui.Label(t, "Wait", "7·8위전 패자\n9·10위전 승자", 14f, 38f, PPiGameW - 28f, 80f, 16, _t.Sub, TextAnchor.MiddleLeft);
                return;
            }
            bool played = g?.Played == true;
            PlayerPlayInRow(t, "Home", a, g?.HomeSeed ?? homeSeed, played, g?.HomeScore ?? 0, played && g.WinnerId == a, 36f);
            PlayerPlayInRow(t, "Away", b, g?.AwaySeed ?? awaySeed, played, g?.AwayScore ?? 0, played && g.WinnerId == b, 80f);
        }

        private void PlayerPlayInRow(Transform t, string name, int teamId, int seed, bool played, int score, bool won, float y)
        {
            const float rowH = 42f, mark = 34f;
            Team team = Season.League.Teams[teamId];
            bool lost = played && !won;
            Ui.Label(t, $"{name}Seed", $"{seed}위", 14f, y, 36f, rowH, 14, _t.Sub, TextAnchor.MiddleLeft);
            Kit.Mark(t, $"{name}Mark", team.Identity, 58f, y + (rowH - mark) / 2f, mark);
            Ui.Label(t, $"{name}Team", team.Identity.Abbr, 100f, y, 80f, rowH, 28, lost ? _t.Sub : _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            if (played) Ui.Label(t, $"{name}Score", score.ToString(), PPiGameW - 70f, y, 56f, rowH, 30, won ? _t.GoodText : _t.Sub, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }

        private void PlayerPlayInResult(Transform c, string key, string head, int teamId, string sub, bool good, float y)
        {
            Transform t = Ui.Rect(c, $"PlayInResult {key}", PPiCol3, y, PPiResultW, PPiResultH, good ? _t.GoodBg : _t.BadBg, 14).transform;
            Ui.Label(t, "Head", head, 14f, 8f, PPiResultW - 28f, 22f, 14, good ? _t.GoodText : _t.BadText, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (teamId < 0) Ui.Label(t, "Team", "미정", 14f, 30f, PPiResultW - 28f, 40f, 24, _t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            else
            {
                // 정해진 팀은 대진 칸처럼 마크 + 약칭 (예전에는 약칭만 그려 아이콘이 빠져 보였다)
                const float mark = 34f;
                Kit.Mark(t, "TeamMark", Season.League.Teams[teamId].Identity, 14f, 30f + (40f - mark) / 2f, mark);
                Ui.Label(t, "Team", Abbr(teamId), 14f + mark + 8f, 30f, PPiResultW - 36f - mark, 40f, 34, teamId == Session.TeamId ? _t.AccentText : _t.Text,
                    TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            }
            Ui.Label(t, "Sub", sub, 14f, 72f, PPiResultW - 28f, 20f, 13, _t.Sub, TextAnchor.MiddleLeft);
        }
    }
}
