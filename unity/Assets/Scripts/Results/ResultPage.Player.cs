using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;
using UImage = UnityEngine.UI.Image;

namespace Basketball.Unity.Results
{
    // 경기 요약 · 육성 모드 (확정 시안 D01-11): 점수판 머리띠, 내 활약 | MVP + 양 팀 주요 선수 | 경기 흐름, 아래 버튼 줄
    public sealed partial class ResultPage
    {
        // 시안 여백: 위 22 · 옆 26 · 아래 24, 세 칸 600 | 나머지 | 520, 사이 16
        private const float PX = 26f, PTop = 22f, PGap = 16f;
        private const float PW = 1920f - PX * 2f;
        private const float PBodyY = PTop + ScoreBand.Height + PGap;
        private const float PFootH = 84f, PFootY = 1056f - PFootH;
        private const float PBodyH = PFootY - PGap - PBodyY;
        private const float PLeftW = 600f, PRightW = 520f;
        private const float PMidX = PX + PLeftW + PGap;
        private const float PMidW = PW - PLeftW - PRightW - PGap * 2f;
        private const float PRightX = PMidX + PMidW + PGap;
        private const float In = 18f, InTop = 14f;   // 카드 안 여백
        private const float HighMarkW = 74f;
        public const float DoublesPillW = 120f;
        private const float BestPillW = 140f;

        private void RenderPlayer(GameResult r)
        {
            PlayerBand(r);
            MineCard(PX, PBodyY, PLeftW, PBodyH);
            MidCard(PMidX, PBodyY, PMidW, PBodyH);
            FlowPanel(PRightX, PBodyY, PRightW, PBodyH);
            FootBar(r, PX, PFootY, PW, PFootH);
        }

        // ── 점수판 머리띠: 우리 왼쪽, 상대 오른쪽, 가운데 승패 표시와 "경기 종료" ──

        // 2026-11-16 확정 3안 (P56SummaryHead · P56Summary): 양쪽 팀 색 띠를 한쪽 약 660으로 길게, 가운데 흰 영역에는 점수와 판정만.
        // 이긴 팀 점수는 먹색, 진 팀 점수는 흐리게
        public const float SummaryBandW = 660f;
        private const int SummaryScoreSize = 66;

        private void PlayerBand(GameResult r)
        {
            if (_allStar)
            {
                AllStarBand(r);
                return;
            }
            TeamBox us = r.Box(_ours), them = r.Box(1 - _ours);
            bool won = us.Points > them.Points;
            string final = r.Periods > 4 ? $"경기 종료 · {r.Periods - 4}차 연장" : "경기 종료";
            UImage band = ScoreBand.Draw(_content, PX, PTop, PW, BandSide(us), BandSide(them), "", final, _t, bandMinW: SummaryBandW);
            ScoreColor(band.transform, "LeftScore", won);
            ScoreColor(band.transform, "RightScore", !won);
            OutcomeBadge(band.transform, won ? "승리" : "패배", won, PW / 2f, 14f, _t);
        }

        private static void ScoreColor(Transform band, string name, bool winner)
        {
            if (band.Find(name) is not RectTransform rt) return;
            var score = rt.GetComponent<UnityEngine.UI.Text>();
            score.color = winner ? FixedPalette.Text : FixedPalette.LoserScore;
            score.fontSize = SummaryScoreSize;
            score.horizontalOverflow = HorizontalWrapMode.Overflow;   // 세 자리 점수가 칸 밖(바깥쪽)으로 조금 넘쳐도 줄이 바뀌지 않게
        }

        private ScoreBand.Side BandSide(TeamBox box) => new ScoreBand.Side
        {
            Team = box.Team.Identity, Name = box.Team.Identity.KoreanName, Record = RecordLine(box.Team.Id), Score = box.Points.ToString(),
        };

        // 판정 칩 (3안): 승리 = 초록 채움, 패배 = 빨강 채움, 둘 다 흰 글자. 팀과 상관없는 고정 색.
        // 머리띠 가운데 글자는 숫자 글꼴이라 한글은 따로 그린다
        internal static void OutcomeBadge(Transform parent, string text, bool won, float centerX, float y, Theme t)
        {
            const int size = 20;
            const float h = 32f, padX = 18f;
            float w = Kit.TextWidth(text, size, FontStyle.Bold) + padX * 2f;
            UImage chip = Ui.Rect(parent, "OutcomeBox", centerX - w / 2f, y, w, h, won ? FixedPalette.Good : FixedPalette.Bad, 8);
            Ui.Label(chip.transform, "Outcome", text, 0f, 0f, w, h, size, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // ── 내 활약: 고정 4칸(오늘 vs 시즌 평균), 하이 기록 한 줄, 오늘 기록 칸들 ──

        private void MineCard(float x, float y, float w, float h)
        {
            UImage card = Ui.Card(_content, "MyGame", x, y, w, h, _t);
            Ui.Border(card, _t.Accent, 3f);
            Transform c = card.transform;
            PlayerCareerSession p = _shell.Player;
            float iw = w - In * 2f;
            string title = $"내 활약 · {p.Me?.KoreanName}";
            Ui.Label(c, "Title", title, In, InTop, iw, 30f, 22, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            PlayerLine mine = _sum.MyLine;
            if (mine == null || !mine.Played)
            {
                Ui.Label(c, "Dnp", DnpLine(mine), In, 64f, iw, 30f, 18, _t.Sub);
                return;
            }

            int rank = Ranked(_sum.Result.Box(_sum.MySide)).FindIndex(l => l.Player.Id == mine.Player.Id) + 1;
            float titleW = Kit.TextWidth(title, 22, FontStyle.Bold);
            string sub = _allStar ? AllStarMineSub(mine) : $"팀 내 공헌도 {rank}위";
            Ui.Label(c, "Rank", sub, In + titleW + 10f, InTop, 200f, 30f, 14, _t.Sub, TextAnchor.MiddleLeft);

            // 방금 치른 경기에서 세운 기록만 표시한다
            bool justPlayed = ReferenceEquals(p.LastResult, _sum.Result);
            IReadOnlyList<(string name, int value, bool career)> highs = justPlayed ? p.LastHighs : new List<(string name, int value, bool career)>();
            Pills(c, w, mine, justPlayed ? p.LastBestGame : null);

            float ty = MineTiles(c, mine, highs, In, 54f, iw);
            if (highs.Count > 0) ty = HighLine(c, highs, In, ty, iw);
            Extras(c, mine, highs, In, ty, iw, h);
        }

        // 최고 경기 · 더블더블 꼬리표 (오른쪽 위)
        private void Pills(Transform c, float w, PlayerLine mine, string best)
        {
            float px = w - In;
            if (best != null)
            {
                bool careerBest = best == PlayerCareerSession.CareerBestLabel;
                px -= BestPillW;
                UImage pill = Ui.Rect(c, "BestGame", px, InTop + 1f, BestPillW, 28f, careerBest ? _t.Me : _t.MeRow, 7);
                if (!careerBest) Ui.Border(pill, _t.Me, 2f);
                Ui.Label(pill.transform, "Text", best, 0f, 0f, BestPillW, 28f, 13, careerBest ? _t.MeOn : _t.Text, TextAnchor.MiddleCenter, FontStyle.Bold);
                px -= 8f;
            }
            // 더블더블·트리플더블·쿼드러플더블 (지난 경기 요약에서도 그 경기 기록으로)
            string doubles = MultiDoubles.Name(mine.DoubleDigits);
            if (doubles == null) return;
            UImage d = Ui.Rect(c, "Doubles", px - DoublesPillW, InTop + 1f, DoublesPillW, 28f, _t.Me, 7);
            Ui.Label(d.transform, "Text", doubles, 0f, 0f, DoublesPillW, 28f, 13, _t.MeOn, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 고정 4칸: 0이어도 항상 같은 자리. 다 그린 아래 y를 돌려준다
        private float MineTiles(Transform c, PlayerLine mine, IReadOnlyList<(string name, int value, bool career)> highs, float x, float y, float w)
        {
            PlayerCareerSession p = _shell.Player;
            PlayerSeasonLine s = p.Season.RegularSeasonStats.Find(p.MyId);
            if (p.Season.Phase == SeasonPhase.Playoffs || p.Season.Phase == SeasonPhase.Completed) s = p.Season.PlayoffStats.Find(p.MyId) ?? s;
            int g = s?.Games ?? 0;
            (string k, string high, int today, double avg, string unit)[] cells =
            {
                ("득점", "득점", mine.Points, g == 0 ? 0 : s.Points / (double)g, ""),
                ("리바", "리바운드", mine.Reb, g == 0 ? 0 : s.Reb / (double)g, ""),
                ("어시", "어시스트", mine.Ast, g == 0 ? 0 : s.Ast / (double)g, ""),
                ("출전", null, mine.TimeDs / 600, g == 0 ? 0 : s.TimeDs / 600.0 / g, "분"),
            };
            const float tileH = 104f, gap = 8f;
            float cw = (w - gap * (cells.Length - 1)) / cells.Length;
            for (int i = 0; i < cells.Length; i++)
            {
                var cell = cells[i];
                int vs = g == 0 ? 0 : AvgCompare(cell.today, cell.avg);
                string avg = g == 0 ? "-" : $"{(vs > 0 ? "▲" : vs < 0 ? "▼" : "=")} 평균 {cell.avg:0.0}";
                Color avgColor = vs > 0 ? _t.Good : vs < 0 ? _t.Bad : _t.Sub;   // 평균보다 높으면 초록, 낮으면 빨강, 같으면 회색
                bool? high = cell.high == null ? null : HighOf(highs, cell.high);
                MineTile(c, cell.k, cell.today.ToString(), cell.unit, avg, avgColor, high, x + i * (cw + gap), y, cw, tileH);
            }
            return y + tileH + 10f;
        }

        // 오늘 기록과 시즌 평균 비교: 평균을 소수 첫째 자리로 반올림해 같으면 0
        internal static int AvgCompare(int today, double avg)
        {
            double rounded = System.Math.Round(avg, 1);
            return today > rounded ? 1 : today < rounded ? -1 : 0;
        }

        private void MineTile(Transform c, string k, string value, string unit, string avg, Color avgColor, bool? high, float x, float y, float w, float h)
        {
            UImage tile = Ui.Rect(c, $"Mine {k}", x, y, w, h, _t.Panel2, 12);
            Transform b = tile.transform;
            Ui.Label(b, "Label", k, 14f, 10f, w - 28f, 20f, 14, _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(b, "Value", value, 14f, 28f, w - 28f, 50f, 49, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            if (!string.IsNullOrEmpty(unit))
            {
                float vw = Kit.TextWidth(value, 49, FontStyle.Bold, Ui.Num);
                Ui.Label(b, "Unit", unit, 14f + vw + 3f, 28f, 40f, 44f, 20, _t.Text, TextAnchor.LowerLeft, FontStyle.Bold);
            }
            Ui.Label(b, "Avg", avg, 14f, h - 28f, w - 28f, 20f, 14, avgColor, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (!high.HasValue) return;
            UImage mark = Ui.Rect(b, $"High {k}", w - HighMarkW - 8f, 8f, HighMarkW, 22f, high.Value ? _t.Me : _t.MeRow, 6);
            if (!high.Value) Ui.Border(mark, _t.Me, 1f);
            Ui.Label(mark.transform, "Text", high.Value ? "커리어 하이" : "시즌 하이", 0f, 0f, HighMarkW, 22f, 11, high.Value ? _t.MeOn : _t.Text,
                TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 이 경기에서 세운 하이 기록을 한 줄로 (예: "어시스트 9 · 시즌 하이")
        private float HighLine(Transform c, IReadOnlyList<(string name, int value, bool career)> highs, float x, float y, float w)
        {
            const float h = 38f, border = 2f;
            string text = string.Join("     ", highs.Select(hi => $"{hi.name} {hi.value} · {(hi.career ? "커리어 하이" : "시즌 하이")}"));
            UImage outer = Ui.Rect(c, "Highs", x, y, w, h, _t.Accent, 8);
            Ui.Rect(outer.transform, "Inner", border, border, w - border * 2f, h - border * 2f, _t.Panel, 7);
            Ui.Label(outer.transform, "Text", text, 12f, 0f, w - 24f, h, 16, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            return y + h + 12f;
        }

        // 오늘 기록: 제목 한 줄, 그 아래 3열 칸 (0이 아닌 것만, 하나도 없으면 통째로 숨긴다)
        private void Extras(Transform c, PlayerLine mine, IReadOnlyList<(string name, int value, bool career)> highs, float x, float y, float w, float cardH)
        {
            IReadOnlyList<(string k, string v)> extras = TodayExtras(mine);
            if (extras.Count == 0) return;
            Ui.Label(c, "ExtraHead", "오늘 기록", x, y, w, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            const float tileH = 62f, gap = 8f;
            float cw = (w - gap * 2f) / 3f, top = y + 34f;
            for (int i = 0; i < extras.Count; i++)
            {
                float ty = top + i / 3 * (tileH + gap);
                if (ty + tileH > cardH - InTop) break;
                (string k, string v) = extras[i];
                ExtraTile(c, k, v, HighOf(highs, k), x + i % 3 * (cw + gap), ty, cw, tileH);
            }
        }

        private void ExtraTile(Transform c, string k, string v, bool? high, float x, float y, float w, float h)
        {
            Color fill = high == true ? _t.Me : high == false ? _t.MeRow : _t.Panel2;
            UImage tile = Ui.Rect(c, $"Extra {k}", x, y, w, h, fill, 12);
            if (high == false) Ui.Border(tile, _t.Me, 2f);
            string label = high.HasValue ? $"{k} · {(high.Value ? "커리어 하이" : "시즌 하이")}" : k;
            Ui.Label(tile.transform, "Label", label, 12f, 7f, w - 24f, 18f, 13, high == true ? _t.MeOn : _t.Sub, TextAnchor.MiddleLeft);
            Ui.Label(tile.transform, "Value", v, 12f, 25f, w - 24f, 32f, 27, high == true ? _t.MeOn : _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
        }

        private static bool? HighOf(IReadOnlyList<(string name, int value, bool career)> highs, string name)
        {
            foreach ((string n, int _, bool career) in highs)
            {
                if (n == name) return career;
            }
            return null;
        }

        // ── 아래 버튼 줄: 다시 보기 · 보관하기 · 세부 정보 · 순위 보기 | 다음 경기 안내 · 내 선수 홈 · 다음 경기 진행 ──
        // 3안 (P56Summary): 보조 버튼은 모두 흰 바탕 + 먹색 테두리 2 · 먹색 글자, 금색은 "다음 경기 진행 ▶"(주 버튼) 하나뿐

        private void FootBar(GameResult r, float x, float y, float w, float h)
        {
            Transform c = Ui.Card(_content, "Actions", x, y, w, h, _t).transform;
            const float bh = 52f;
            float by = (h - bh) / 2f, bx = 16f;
            bx = FootButton(c, "Rewatch", "다시 보기", bx, by, bh, () => _shell.PlayerRewatch(r, Page.Result));
            bx = KeepButton(c, r, bx, by, bh);
            bx = FootButton(c, "Details", "세부 정보", bx, by, bh, () => _shell.Navigate(Page.Details));
            if (_allStar)
            {
                AllStarFoot(c, w, h);   // 순위 보기 · 다음 경기 없이 금색 "내 선수 홈으로" (ResultPage.AllStar.cs)
                return;
            }
            FootButton(c, "Standings", "순위 보기", bx, by, bh, () => _shell.Navigate(Page.Standings));
            FootNext(c, w, h);   // 다음 경기 진행 · 내 선수 홈 (지난 경기 요약이면 계속) — ResultPage.Next.cs
        }

        private float FootButton(Transform c, string name, string label, float x, float y, float h, UnityEngine.Events.UnityAction onClick)
        {
            float w = Kit.TextWidth(label, 17, FontStyle.Bold) + 40f;
            InkButton(c, name, label, x, y, w, h, onClick, 17);
            return x + w + 10f;
        }

        public const float InkButtonBorder = 2f;

        // 흰 칸 위 보조 버튼: 흰 바탕 + 먹색 테두리 + 먹색 글자 (팀과 상관없는 고정 색)
        internal static UnityEngine.UI.Button InkButton(Transform c, string name, string label, float x, float y, float w, float h, UnityEngine.Events.UnityAction onClick, int fontSize)
        {
            UnityEngine.UI.Button b = Ui.Button(c, name, label, x, y, w, h, Color.white, FixedPalette.Ink, Kit.ButtonRadius, onClick, FixedPalette.Ink, fontSize);
            if (b.GetComponent<UnityEngine.UI.Outline>() is UnityEngine.UI.Outline line) line.effectDistance = new Vector2(InkButtonBorder, -InkButtonBorder);
            return b;
        }

        // 보관하기 (디자인 ReplaySave.dc.html). 보관한 뒤에는 "보관됨 · 빼기"
        private float KeepButton(Transform c, GameResult r, float x, float y, float h)
        {
            PlayerCareerSession p = _shell.Player;
            bool kept = KeptGames.IsKept(p, r);
            void Toggle()
            {
                if (kept) KeptGames.Forget(p, KeptGames.IdOf(r));
                else if (KeptGames.IsFull(p)) _choosingDrop = true;
                else KeptGames.Keep(p, r);
                if (!_choosingDrop) _shell.SaveNow();
                _shell.Rebuild();
            }
            if (!kept) return FootButton(c, "KeepGame", "보관하기", x, y, h, Toggle);
            const string label = "보관됨 · 빼기";
            float w = Kit.TextWidth(label, 17, FontStyle.Bold) + 40f;
            // 보관한 뒤: 고른 칸 색 (옅은 금색 바탕 + 금색 테두리 2). 주 버튼과 헷갈리지 않게 금색 채움은 쓰지 않는다
            UnityEngine.UI.Button keep = Ui.Button(c, "KeepGame", label, x, y, w, h, FixedPalette.PickedRow, FixedPalette.Text, Kit.ButtonRadius, Toggle, FixedPalette.Gold, 17);
            if (keep.GetComponent<UnityEngine.UI.Outline>() is UnityEngine.UI.Outline line) line.effectDistance = new Vector2(FixedPalette.PickedBorder, -FixedPalette.PickedBorder);
            return x + w + 10f;
        }
    }
}
