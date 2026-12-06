using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 커리어 기록 · 커리어 하이 탭 (확정 시안 D12S01): 왼쪽 부문별 카드 3×2, 오른쪽 커리어 최고 경기(팀 메뉴 색 판)와 "새로 쓴 기록" 목록.
    // 예전 세이브처럼 하이 경기의 자세한 기록이 없으면 글자 · "-"로 대신하고 경기 요약 · 다시 보기 버튼을 끈다
    public sealed partial class CareerRecordPage
    {
        private const float HighPad = 22f, HighColGap = 14f, HighRowGap = 16f, BigNumber = 150f, ChipH = 26f;
        private const float BestH = 444f, BestPad = 22f, BestTileH = 62f, BestButtonH = 52f, RecordRowH = 44f;

        private void HighsView(Shell shell, Transform content, PlayerCareerSession p, List<(CareerSeasonLine line, string record, bool current)> rows,
            float x, float y, float w, float h)
        {
            float leftW = w - SideW - BodyGap;
            float cw = (leftW - HighColGap * 2f) / 3f, ch = (h - HighRowGap) / 2f;
            CareerSeasonLine now = rows.Where(r => r.current).Select(r => r.line).FirstOrDefault();
            for (int i = 0; i < HighLabels.Length; i++)
            {
                HighCard(shell, content, p, now, i, x + i % 3 * (cw + HighColGap), y + i / 3 * (ch + HighRowGap), cw, ch);
            }
            float rx = x + leftW + BodyGap;
            BestPanel(shell, content, p, rx, y, SideW, BestH);
            NewRecords(content, p, rx, y + BestH + BodyGap, SideW, h - BestH - BodyGap);
        }

        // ── 부문 카드 ──

        private void HighCard(Shell shell, Transform content, PlayerCareerSession p, CareerSeasonLine now, int kind, float x, float y, float w, float h)
        {
            int value = kind < p.Data.CareerHighs.Length ? p.Data.CareerHighs[kind] : 0;
            CareerHighEntry e = CareerHighBook.DetailOf(p.Data, kind);
            if (e != null && e.Value != value) e = null;   // 기록장이 지금 하이와 어긋나면 (옛 세이브를 이어 쓴 경우 등) 글자로 대신
            Transform c = Ui.Card(content, $"High {HighLabels[kind]}", x, y, w, h, _t).transform;
            float iw = w - HighPad * 2f;
            Ui.Label(c, "Name", HighLabels[kind], HighPad, 18f, iw, 28f, 20, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (e != null && e.Year == p.Year && !p.Retired)
            {
                const string chip = "이번 시즌에 새로 씀";
                float chipW = Kit.TextWidth(chip, 13, FontStyle.Bold) + 16f;
                Kit.Tag(c, "NewChip", chip, w - HighPad - chipW, 19f, _t.MeRow, _t.Text, 13, ChipH);
            }
            HighNumber(c, value, e);
            HighAverage(c, now, kind, value, iw);
            Kit.Divider(c, "GameLine", HighPad, 256f, iw, _t);
            HighGame(c, p, kind, e, iw);
            HighButtons(shell, c, p, kind, e, iw, h);
        }

        // 큰 숫자 + 금색 짧은 막대 + 종전 기록
        private void HighNumber(Transform c, int value, CareerHighEntry e)
        {
            string v = value > 0 ? value.ToString() : "-";
            float nw = Kit.TextWidth(v, (int)BigNumber, FontStyle.Bold, Ui.Num) + 6f;
            Text big = Ui.Label(c, "Value", v, HighPad, 40f, nw, BigNumber, (int)BigNumber, _t.Accent, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            big.horizontalOverflow = HorizontalWrapMode.Overflow;
            float sx = HighPad + nw + 14f;
            Ui.Rect(c, "Mark", sx, 144f, 64f, 6f, _t.Me, 3);
            string before = e == null ? (value > 0 ? "지난 기록" : "아직 기록 없음") : e.Previous > 0 ? $"종전 {e.Previous}" : "첫 기록";
            Ui.Label(c, "Before", before, sx, 156f, 200f, 20f, 14, _t.Sub, TextAnchor.MiddleLeft);
        }

        // "이번 시즌 평균 대 하이" 막대: 채움 = 평균 / 하이
        private void HighAverage(Transform c, CareerSeasonLine now, int kind, int value, float iw)
        {
            double? avg = SeasonAverage(now, kind);
            string avgText = avg.HasValue ? avg.Value.ToString("0.0") : "-";
            Ui.Label(c, "Average", $"이번 시즌 평균 <b><color=#{PlayerUi.Hex(_t.Text)}>{avgText}</color></b>", HighPad, 205f, iw, 20f, 14, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(c, "High", value > 0 ? $"하이 {value}" : "하이 -", HighPad, 205f, iw, 20f, 14, _t.Sub, TextAnchor.MiddleRight);
            float ratio = avg.HasValue && value > 0 ? (float)(avg.Value / value) : 0f;
            Ui.Bar(c, "AverageBar", HighPad, 230f, iw, 12f, ratio, _t.Me, _t.Marker);   // 금색 트랙 위 채움은 먹색 (팀 색 테마)
        }

        private static double? SeasonAverage(CareerSeasonLine l, int kind)
        {
            if (l == null || l.Games <= 0) return null;
            int total = kind switch { 0 => l.Points, 1 => l.Reb, 2 => l.Ast, 3 => l.Stl, 4 => l.Blk, _ => l.Tpm };
            return total / (double)l.Games;
        }

        // 상대 · 시즌 · 일차 · 홈/원정 · 결과, 그날 내 기록
        private void HighGame(Transform c, PlayerCareerSession p, int kind, CareerHighEntry e, float iw)
        {
            const float gy = 269f, mark = 44f, textX = HighPad + mark + 12f;
            float tw = iw - mark - 12f;
            string line = "-";
            if (e == null)
            {
                string where = kind < p.Data.CareerHighGames.Length ? p.Data.CareerHighGames[kind] : null;
                Ui.Label(c, "Match", where ?? "경기 정보 없음", HighPad, gy, iw, mark, 16, _t.Sub, TextAnchor.MiddleLeft);
            }
            else
            {
                OpponentMark(c, "OpponentMark", p, e.OpponentAbbr, HighPad, gy, mark, _t.Panel2, _t.Sub);
                Cell(c, "Match", $"vs {e.OpponentName}", textX, gy + 1f, tw, 23f, 17, _t.Text, true);
                Cell(c, "When", $"시즌 {e.Year} · {e.Day}일차 · {(e.Home ? "홈" : "원정")} · {(e.Won ? "승" : "패")} {e.MyScore}:{e.TheirScore}",
                    textX, gy + 24f, tw, 20f, 14, _t.Sub);
                if (e.HasBox()) line = BoxLine(e, kind);
            }
            Image box = Ui.Rect(c, "DayLine", HighPad, 321f, iw, 34f, _t.Panel2, 8);
            Cell(box.transform, "Text", $"그날 내 기록 · <b><color=#{PlayerUi.Hex(_t.Text)}>{line}</color></b>", 12f, 0f, iw - 24f, 34f, 14, _t.Sub);
        }

        // 부문에 맞춘 그날 내 기록 한 줄 (시안 D12S01)
        private static string BoxLine(CareerHighEntry e, int kind)
        {
            int pts = e.BoxAt(CareerHighEntry.BoxPoints);
            string shots = $"야투 {e.BoxAt(CareerHighEntry.BoxFgm)}/{e.BoxAt(CareerHighEntry.BoxFga)}";
            if (kind == 5) return $"{pts}점 · 3점 {e.BoxAt(CareerHighEntry.BoxTpm)}/{e.BoxAt(CareerHighEntry.BoxTpa)} · {shots}";
            string head = $"{pts}점 · {e.BoxAt(CareerHighEntry.BoxReb)}리바 · {e.BoxAt(CareerHighEntry.BoxAst)}어시";
            if (kind == 3) return $"{head} · {e.BoxAt(CareerHighEntry.BoxStl)}스틸";
            if (kind == 4) return $"{head} · {e.BoxAt(CareerHighEntry.BoxBlk)}블록";
            return $"{head} · {shots}";
        }

        private void HighButtons(Shell shell, Transform c, PlayerCareerSession p, int kind, CareerHighEntry e, float iw, float h)
        {
            KeptGame kept = CareerHighBook.KeptOf(p.Data, e);
            bool can = kept != null;
            float bw = (iw - 8f) / 2f, by = h - 18f - 44f;
            Kit.Secondary(c, $"HighSummary {kind}", "경기 요약", HighPad, by, bw, 44f, _t,
                can ? () => shell.ShowPastResult(KeptGames.Open(kept), Page.CareerRecord) : (UnityEngine.Events.UnityAction)null, 16, can);
            Kit.Secondary(c, $"HighRewatch {kind}", "다시 보기", HighPad + bw + 8f, by, bw, 44f, _t,
                can ? () => shell.PlayerRewatch(KeptGames.Open(kept), Page.CareerRecord) : (UnityEngine.Events.UnityAction)null, 16, can);
        }

        // 상대 팀 마크 (리그에서 약자로 찾고, 없으면 약자 동그라미)
        private static void OpponentMark(Transform c, string name, PlayerCareerSession p, string abbr, float x, float y, float size, Color fill, Color text)
        {
            TeamIdentity id = p.League?.Teams.Select(t => t.Identity).FirstOrDefault(i => i != null && i.Abbr == abbr);
            if (id != null) Kit.Mark(c, name, id, x, y, size);
            else Ui.Circle(c, name, x, y, size, fill, abbr ?? "", 14, text);
        }

        // ── 커리어 최고 경기 (팀 메뉴 색 판) ──

        private void BestPanel(Shell shell, Transform content, PlayerCareerSession p, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "BestGame", x, y, w, h, _t, _t.Dark).transform;
            float iw = w - BestPad * 2f;
            const string title = "커리어 최고 경기";
            Cell(c, "Head", title, BestPad, 20f, iw, 28f, 20, _t.SideTitle, true);
            Cell(c, "Head Sub", "공헌도가 가장 높았던 날", BestPad + Kit.TextWidth(title, 20, FontStyle.Bold) + 10f, 20f, iw, 28f, 14, _t.SideText);
            string score = p.Data.CareerBestGame > 0 ? PlayerLabels.Tenths(p.Data.CareerBestGame) : "-";
            float nw = Kit.TextWidth(score, 96, FontStyle.Bold, Ui.Num) + 6f;
            Cell(c, "Score", score, BestPad, 58f, nw, 96f, 96, _t.Me, true).font = Ui.Num;
            Cell(c, "ScoreName", "공헌도", BestPad + nw + 12f, 124f, 100f, 20f, 15, _t.SideText);

            KeptGame g = p.Data.BestGame;
            if (g == null)
            {
                Ui.Label(c, "BestEmpty", p.Data.CareerBestGame > 0 ? "최고 경기 기록을 새로 세우면 그 경기가 여기에 남습니다" : "경기를 치르면 가장 잘한 경기가 여기에 남습니다",
                    BestPad, 172f, iw, 48f, 15, _t.SideText);
                return;
            }
            GameResult r = KeptGames.Open(g);
            GameSummary sum = GameSummary.Build(r, p.MyId);
            BestMatch(c, g, r, sum, iw);
            BestTiles(c, sum.MyLine, iw);
            float bw = (iw - 8f) / 2f, by = h - 20f - BestButtonH;
            Button open = Ui.Button(c, "BestSummary", "경기 요약", BestPad, by, bw, BestButtonH, _t.Me, _t.MeOn, Kit.ButtonRadius,
                () => shell.ShowPastResult(r, Page.CareerRecord), fontSize: 18);
            Kit.Drop(open.targetGraphic, Color.Lerp(_t.Me, Color.black, 0.3f), 5f);
            Ui.Button(c, "BestRewatch", "다시 보기", BestPad + bw + 8f, by, bw, BestButtonH, new Color(0f, 0f, 0f, 0f), _t.SideTitle, Kit.ButtonRadius,
                () => shell.PlayerRewatch(r, Page.CareerRecord), _t.SideText, 18);
        }

        private void BestMatch(Transform c, KeptGame g, GameResult r, GameSummary sum, float iw)
        {
            const float gy = 168f, mark = 44f;
            bool home = sum.MySide != GameResult.AwaySide;
            TeamIdentity rival = home ? r.Away.Team.Identity : r.Home.Team.Identity;
            int mine = home ? r.HomeScore : r.AwayScore, theirs = home ? r.AwayScore : r.HomeScore;
            Kit.Mark(c, "BestMark", rival, BestPad, gy, mark);
            float tx = BestPad + mark + 12f, tw = iw - mark - 12f;
            Cell(c, "BestMatch", $"vs {rival.KoreanName}", tx, gy + 1f, tw, 23f, 17, _t.SideTitle, true);
            Cell(c, "BestScore", $"{g.When} · {g.Stage} · {(home ? "홈" : "원정")} · {(g.Won ? "승" : "패")} {mine}:{theirs}", tx, gy + 24f, tw, 20f, 14, _t.SideText);
        }

        // 기록 8칸 (4 × 2)
        private void BestTiles(Transform c, PlayerLine l, float iw)
        {
            string pm = l == null ? "-" : l.PlusMinus > 0 ? $"+{l.PlusMinus}" : l.PlusMinus.ToString();
            (string k, string v)[] tiles =
            {
                ("득점", l?.Points.ToString() ?? "-"), ("리바", l?.Reb.ToString() ?? "-"), ("어시", l?.Ast.ToString() ?? "-"), ("스틸", l?.Stl.ToString() ?? "-"),
                ("야투", l == null ? "-" : $"{l.Fgm}/{l.Fga}"), ("3점", l == null ? "-" : $"{l.Tpm}/{l.Tpa}"), ("자유투", l == null ? "-" : $"{l.Ftm}/{l.Fta}"), ("+/-", pm),
            };
            const float gap = 8f, top = 224f;
            float tw = (iw - gap * 3f) / 4f;
            for (int i = 0; i < tiles.Length; i++)
            {
                Kit.Tile(c, $"Best {tiles[i].k}", tiles[i].k, tiles[i].v, BestPad + i % 4 * (tw + gap), top + i / 4 * (BestTileH + gap), tw, BestTileH, _t, 28, true);
            }
        }

        // ── 새로 쓴 기록 (최근 것이 위) ──

        private void NewRecords(Transform content, PlayerCareerSession p, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(content, "NewRecords", x, y, w, h, _t).transform;
            float iw = w - HighPad * 2f;
            Kit.Head(c, "Head", "새로 쓴 기록", "최근 것이 위", HighPad, 16f, iw, _t, 18);
            IReadOnlyList<CareerHighEntry> list = CareerHighBook.Recent(p.Data);
            if (list.Count == 0)
            {
                Ui.Label(c, "Empty", "아직 새로 쓴 기록이 없습니다", HighPad, 60f, iw, 30f, 15, _t.Sub);
                return;
            }
            float dayW = list.Any(e => e.Year != p.Year) ? 130f : 70f;
            RectTransform rows = Kit.Scroll(c, "RecordList", HighPad, 52f, iw, h - 52f - 10f, list.Count * RecordRowH, _t);
            float rw = rows.sizeDelta.x;
            for (int i = 0; i < list.Count; i++)
            {
                CareerHighEntry e = list[i];
                Transform r = Ui.Box(rows, $"Record {i}", 0f, i * RecordRowH, rw, RecordRowH);
                Ui.Rect(r, "Line", 0f, 0f, rw, 1f, _t.Line2);
                Cell(r, "Day", e.Year == p.Year ? $"{e.Day}일차" : $"시즌 {e.Year} · {e.Day}일차", 0f, 0f, dayW, RecordRowH, 14, _t.Sub);
                string kind = e.Kind >= 0 && e.Kind < HighLabels.Length ? HighLabels[e.Kind] : "";
                Cell(r, "Kind", kind, dayW, 0f, rw - dayW, RecordRowH, 16, _t.Text, true);
                Change(r, rw, e.Previous, e.Value);
            }
        }

        // 오른쪽 끝에 "3 → 5" (숫자는 숫자 글꼴)
        private void Change(Transform r, float right, int before, int after)
        {
            const int numSize = 22, arrowSize = 16;
            string a = after.ToString(), b = before.ToString(), arrow = " → ";
            float aw = Kit.TextWidth(a, numSize, FontStyle.Bold, Ui.Num) + 2f, arw = Kit.TextWidth(arrow, arrowSize, FontStyle.Bold) + 2f;
            float bw = Kit.TextWidth(b, numSize, FontStyle.Bold, Ui.Num) + 2f;
            Color c = _t.GoodText;
            Ui.Label(r, "After", a, right - aw, 0f, aw, RecordRowH, numSize, c, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            Ui.Label(r, "Arrow", arrow, right - aw - arw, 0f, arw, RecordRowH, arrowSize, c, TextAnchor.MiddleCenter, FontStyle.Bold);
            Ui.Label(r, "Before", b, right - aw - arw - bw, 0f, bw, RecordRowH, numSize, c, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
        }
    }
}
