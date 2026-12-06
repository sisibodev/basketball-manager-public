using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 벤치 대기 화면 (확정 시안 D01-10): 머리띠(팀 이름 아래 작전) → 왼쪽 600 '언제 들어가나' · 오늘 내 기록 | 가운데 지금 코트 위 5명(내 자리 표시) | 오른쪽 480 주요 장면 → 아래 조작 줄.
    // 패널 층에 한 번 만들고(BenchPage) 그 뒤로는 글자 · 막대 · 표의 값만 바꾼다(BenchValues). 예전에는 실제 초당 5번쯤 화면 전체를 지우고 다시 만들었다
    public sealed partial class MyGameScreen
    {
        private const float BenchLeftW = 600f, BenchRightW = 480f, BenchColGap = 16f;
        private const float BenchTop = 134f, BenchBottom = 964f;
        private const float BenchFootY = 980f, BenchFootH = 76f;
        private const float BenchPad = 18f, BenchWaitH = 300f, BenchRowH = 46f;
        private const float BenchBarH = 14f;
        private const float BenchNameX = 10f + 44f + 8f, BenchHeadY = 54f;

        private static float BenchMidX => PageX + BenchLeftW + BenchColGap;
        private static float BenchMidW => PageW - BenchLeftW - BenchRightW - BenchColGap * 2f;
        private static float BenchRightX => PageX + PageW - BenchRightW;

        private RectTransform _benchBuiltIn;        // 벤치 화면을 그린 패널 층 (패널 층이 바뀌면 다시 만든다)
        private Text _benchProgress;
        private Image _benchBar;
        private float _benchBarW;
        private readonly Text[] _benchWait = new Text[3];     // 내 체력 · 내 자리 선수 체력 · 오늘 출전
        private readonly Text[] _benchToday = new Text[4];    // 득점 · 리바 · 어시 · 야투
        private Transform _benchOnCourt;
        private RectTransform _benchRows;
        private readonly Text[] _benchLines = new Text[5];
        private readonly int[] _benchFive = new int[5];
        private int _benchFiveCount = -1, _benchSpot = -1;
        private FeedRowPool _benchFeedPool;
        private float _benchFeedH;
        private int _benchFeedShown = -2;

        private bool BenchBuilt => _panels != null && _benchBuiltIn == _panels;

        private void BenchPage(Theme t, ReplayFrame f, Dictionary<int, LiveLine> live)
        {
            live.TryGetValue(MyId, out LiveLine mine);
            _benchBuiltIn = _panels;
            _benchFiveCount = -1;
            _benchFeedShown = -2;
            BenchWait(t, f, live, mine);
            BenchToday(t, mine);
            BenchOnCourt(t, f, live);
            BenchFeed(t);
        }

        // 이미 그린 벤치 화면의 글자 · 막대 · 표만 바꾼다 (BenchPage가 처음 그린 것과 같은 값)
        private void BenchValues(Theme t, ReplayFrame f, Dictionary<int, LiveLine> live)
        {
            live.TryGetValue(MyId, out LiveLine mine);
            string progress = ProgressText(f);
            if (_benchProgress.text != progress) _benchProgress.text = progress;
            Ui.SetBar(_benchBar, _benchBarW, BenchBarH, Mathf.Clamp01(View.TimeDs / _timeline.LengthDs), t.Accent);
            string[] wait = WaitValues(f, live, mine);
            for (int i = 0; i < wait.Length; i++) Kit.TileValue(_benchWait[i], wait[i], 38);
            (string name, string label, string value)[] today = TodayTiles(mine);
            for (int i = 0; i < today.Length; i++) Kit.TileValue(_benchToday[i], today[i].value, 34);
            OnCourtRows(t, f, live);
            BenchFeedRows();
        }

        // 왼쪽 위: 언제 들어가나 (진행 막대 · 지난 경기 첫 투입 시점 · 내 체력 · 내 자리 선수 체력 · 오늘 출전)
        private void BenchWait(Theme t, ReplayFrame f, Dictionary<int, LiveLine> live, LiveLine mine)
        {
            const float w = BenchLeftW, inner = w - BenchPad * 2f;
            Image card = Ui.Card(_panels, "Bench", PageX, BenchTop, w, BenchWaitH, t);
            Ui.Border(card, t.Accent, 3f);
            Transform c = card.transform;
            Player me = _player.Me;
            bool listed = Result.Box(_mySide).Lines.Any(l => l.Player.Id == MyId);
            string name = me?.KoreanName ?? "내 선수";
            PlayerUi.Number(c, "Number", BenchPad + 2f, 16f, 40f, SideUniform(_mySide, t), _player.Jersey.ToString(), 20, t, true);
            Ui.Label(c, "Waiting", listed ? $"벤치 대기 중 · {name}" : $"오늘 결장 · {name}", BenchPad + 54f, 12f, inner - 54f, 36f, 27, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "WaitingHelp", listed ? "코트에 들어가면 경기 화면으로 바로 바뀝니다" : "부상이나 명단 제외로 이 경기에는 뛰지 않습니다", BenchPad + 54f, 48f, inner - 54f, 20f, 14, t.Sub,
                TextAnchor.MiddleLeft);

            _benchProgress = Ui.Label(c, "ProgressText", ProgressText(f), BenchPad, 80f, inner, 26f, 17, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            BenchProgressBar(c, t, BenchPad, 114f, inner);

            float tw = (inner - 16f) / 3f, ty = 204f;
            string[] values = WaitValues(f, live, mine);
            _benchWait[0] = Kit.TileValueLabel(Kit.Tile(c, "Energy", "내 체력", values[0], BenchPad, ty, tw, 80f, t, 38));
            _benchWait[1] = Kit.TileValueLabel(Kit.Tile(c, "SameSpot", "내 자리 선수 체력", values[1], BenchPad + tw + 8f, ty, tw, 80f, t, 38));
            _benchWait[2] = Kit.TileValueLabel(Kit.Tile(c, "Minutes", "오늘 출전", values[2], BenchPad + (tw + 8f) * 2f, ty, tw, 80f, t, 38));
        }

        private string ProgressText(ReplayFrame f)
        {
            float ratio = Mathf.Clamp01(View.TimeDs / _timeline.LengthDs);
            int elapsed = Mathf.Max(0, (int)View.TimeDs - _timeline.PeriodStartDs(Mathf.Max(1, f.Period)));
            return $"경기 진행 · {ReplayTimeline.PeriodLabel(Mathf.Max(1, f.Period))} {elapsed / 600}분 {elapsed / 10 % 60}초 지남 · 전체 {ratio * 100f:0}%";
        }

        // 내 체력 · 내 자리 선수 체력 · 오늘 출전
        private string[] WaitValues(ReplayFrame f, Dictionary<int, LiveLine> live, LiveLine mine) => new[]
        {
            mine == null ? "-" : $"{mine.EnergyPct}%", SpotEnergy(f, live), mine == null ? "0분" : $"{mine.TimeDs / 600}분",
        };

        // 진행 막대: 쿼터 눈금 · 쿼터 이름, 지난 경기 첫 투입 시점(주황 선)
        private void BenchProgressBar(Transform c, Theme t, float x, float y, float w)
        {
            _benchBar = Ui.Bar(c, "Progress", x, y + 10f, w, BenchBarH, Mathf.Clamp01(View.TimeDs / _timeline.LengthDs), t.Line2, t.Accent);
            _benchBarW = w;
            int periods = _timeline.Periods;
            for (int p = 1; p <= periods; p++)
            {
                float px = x + w * _timeline.PeriodStartDs(p) / _timeline.LengthDs;
                if (p > 1) Ui.Rect(c, $"Quarter {p}", px - 1f, y + 6f, 2f, 22f, t.Line2);
                Ui.Label(c, $"QuarterLabel {p}", ReplayTimeline.PeriodLabel(p), px + 3f, y + 34f, 120f, 18f, 12, t.Sub);
            }
            if (_lastGameEntryDs < 0) return;
            float gx = x + w * Mathf.Clamp01((float)_lastGameEntryDs / _timeline.LengthDs);
            Ui.Rect(c, "LastEntry", gx - 2f, y, 4f, 34f, t.WarnFill, 2);
            Ui.Label(c, "LastEntryText", $"주황 선 · 지난 경기 첫 투입 시점 ({EntryText(_lastGameEntryDs)})", x, y + 54f, w, 20f, 14, t.Sub, TextAnchor.MiddleLeft);
        }

        // 내 자리(포지션 슬롯)에서 뛰는 우리 선수의 체력 (그 선수는 가운데 칸에 표시)
        private string SpotEnergy(ReplayFrame f, Dictionary<int, LiveLine> live)
        {
            int id = SpotPlayer(f);
            if (id < 0) return "-";
            if (id == MyId) return "나";
            return live.TryGetValue(id, out LiveLine l) ? $"{l.EnergyPct}%" : "-";
        }

        // 내 포지션 자리에 있는 선수 id (없으면 -1)
        private int SpotPlayer(ReplayFrame f)
        {
            Player me = _player.Me;
            IReadOnlyList<int> five = f.OnCourt(_mySide);
            if (me == null || five.Count == 0) return -1;
            return five[Mathf.Clamp((int)me.Primary, 0, five.Count - 1)];
        }

        // 왼쪽 아래: 오늘 내 기록
        private void BenchToday(Theme t, LiveLine mine)
        {
            float y = BenchTop + BenchWaitH + 12f, w = BenchLeftW, inner = w - BenchPad * 2f;
            Transform c = Ui.Card(_panels, "Today", PageX, y, w, BenchBottom - y, t).transform;
            Kit.Head(c, "Head", "오늘 내 기록", null, BenchPad, 14f, inner, t, 18);
            (string name, string label, string value)[] tiles = TodayTiles(mine);
            float tw = (inner - 24f) / 4f;
            for (int i = 0; i < tiles.Length; i++)
                _benchToday[i] = Kit.TileValueLabel(Kit.Tile(c, tiles[i].name, tiles[i].label, tiles[i].value, BenchPad + i * (tw + 8f), 52f, tw, 76f, t, 34));
        }

        private static (string name, string label, string value)[] TodayTiles(LiveLine mine)
        {
            mine ??= new LiveLine();
            return new[]
            {
                ("TodayPts", "득점", mine.Points.ToString()), ("TodayReb", "리바", mine.Reb.ToString()),
                ("TodayAst", "어시", mine.Ast.ToString()), ("TodayFg", "야투", $"{mine.Fgm}/{mine.Fga}"),
            };
        }

        // 가운데: 지금 코트 위 다섯 명, 내 자리 선수 표시
        private void BenchOnCourt(Theme t, ReplayFrame f, Dictionary<int, LiveLine> live)
        {
            float w = BenchMidW, inner = w - BenchPad * 2f;
            Transform c = Ui.Card(_panels, "OnCourt", BenchMidX, BenchTop, w, BenchBottom - BenchTop, t).transform;
            TeamIdentity team = Result.Box(_mySide).Team.Identity;
            float hw = Kit.TeamName(c, "Head", team, $"지금 코트 위 · {team.Abbr}", BenchPad, 14f, 28f, 18, t.Text, FontStyle.Bold, 24f, inner - 200f);
            Ui.Label(c, "HeadSub", "내 자리 선수를 표시", BenchPad + hw + 10f, 14f, inner - hw - 10f, 28f, 14, t.Sub, TextAnchor.MiddleLeft);

            // 표: 포지션 44 | 선수 1fr | 오늘 1.3fr (시안 grid)
            float colW = (inner - 20f - 44f - 16f) / 2.3f, lineX = BenchNameX + colW + 8f, lineW = colW * 1.3f;
            Ui.Label(c, "ColName", "선수", BenchPad + BenchNameX, BenchHeadY, colW, 30f, 13, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(c, "ColLine", "오늘", BenchPad + lineX, BenchHeadY, lineW, 30f, 13, t.Sub, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Rect(c, "HeadLine", BenchPad, BenchHeadY + 28f, inner, 2f, t.Line2);
            _benchOnCourt = c;
            _benchRows = null;
            OnCourtRows(t, f, live);
        }

        // 다섯 명 줄: 코트 위 선수 · 내 자리 선수가 바뀌면 줄을 다시 만들고, 아니면 기록 글자만 바꾼다
        private void OnCourtRows(Theme t, ReplayFrame f, Dictionary<int, LiveLine> live)
        {
            IReadOnlyList<int> five = f.OnCourt(_mySide);
            int spot = SpotPlayer(f);
            bool same = _benchRows != null && five.Count == _benchFiveCount && spot == _benchSpot && five.Count <= _benchFive.Length;
            for (int i = 0; same && i < five.Count; i++) same = five[i] == _benchFive[i];
            if (!same)
            {
                if (_benchRows != null) Clear(_benchRows);
                _benchRows = Ui.Box(_benchOnCourt, "Rows", 0f, 0f, BenchMidW, BenchBottom - BenchTop);
                _benchFiveCount = five.Count;
                _benchSpot = spot;
                for (int i = 0; i < five.Count && i < _benchFive.Length; i++) _benchFive[i] = five[i];
            }
            float inner = BenchMidW - BenchPad * 2f;
            float colW = (inner - 20f - 44f - 16f) / 2.3f, lineX = BenchNameX + colW + 8f, lineW = colW * 1.3f;
            for (int i = 0; i < five.Count; i++)
            {
                live.TryGetValue(five[i], out LiveLine l);
                l ??= new LiveLine();
                bool mine = five[i] == spot;
                string line = mine ? $"{ShortLine(l)} · 체력 {l.EnergyPct}%" : ShortLine(l);
                if (same)
                {
                    if (_benchLines[i].text != line) _benchLines[i].text = line;
                    continue;
                }
                Player p = _timeline.PlayerOf(five[i]);
                Transform r = Kit.Row(_benchRows, $"Row {i}", BenchPad, BenchHeadY + 32f + i * (BenchRowH + 1f), inner, BenchRowH, i, mine, t).transform;
                Ui.Label(r, $"Pos {i}", SlotName(i), 10f, 0f, 44f, BenchRowH, 17, t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
                Ui.Label(r, $"Name {i}", mine ? $"{p.ShortKoreanName} ← 내 자리" : p.ShortKoreanName, BenchNameX, 0f, colW, BenchRowH, 17, t.Text, TextAnchor.MiddleLeft,
                    mine ? FontStyle.Bold : FontStyle.Normal);
                Text label = Ui.Label(r, $"Line {i}", line, lineX, 0f, lineW, BenchRowH, 17, t.Text, TextAnchor.MiddleLeft, mine ? FontStyle.Bold : FontStyle.Normal);
                if (i < _benchLines.Length) _benchLines[i] = label;
            }
        }

        // 오른쪽: 내가 없는 동안의 주요 장면 (득점 · 블록 · 스틸 · 교체 · 작전 타임 · 쿼터 시작)
        private void BenchFeed(Theme t)
        {
            float w = BenchRightW, h = BenchBottom - BenchTop, inner = w - BenchPad * 2f;
            Transform c = Ui.Card(_panels, "Feed", BenchRightX, BenchTop, w, h, t).transform;
            Kit.Head(c, "Head", "주요 장면", "내가 없는 동안 일어난 일", BenchPad, 14f, inner, t, 18);
            _benchFeedPool = new FeedRowPool(Ui.Box(c, "Rows", 0f, 0f, w, h), t, 15, clockColumn: false);
            _benchFeedH = h;
            BenchFeedRows();
        }

        // 주요 장면 줄: 보이는 중계가 바뀔 때만 고쳐 쓴다 (줄 칸은 다시 쓴다)
        private void BenchFeedRows()
        {
            int feed = View.FeedIndex;
            if (feed == _benchFeedShown) return;
            _benchFeedShown = feed;
            float inner = BenchRightW - BenchPad * 2f;
            float fy = 54f, bottom = _benchFeedH - 14f;
            _benchFeedPool.Begin();
            foreach ((ReplayFrame frame, bool highlight) in Feed(FeedLines, keyOnly: true))
            {
                if (fy + 50f > bottom) break;
                fy += _benchFeedPool.Row(frame, highlight, BenchPad, fy, inner, 50f, bottom - fy);
            }
            _benchFeedPool.End();
        }

        // 벤치 화면 아래 조작 줄: 벤치에서 경기 화면 보기(주 버튼) · 내 플레이만 보기 … 넘기기
        private void BenchButtons(Theme t)
        {
            const float h = 52f;
            float y = BenchFootY + (BenchFootH - h) / 2f, x = PageX + 16f;
            float watchW = Kit.TextWidth("벤치에서 경기 화면 보기", 17, FontStyle.Bold) + 40f;
            Kit.Primary(_controls, "WatchFromBench", "벤치에서 경기 화면 보기", x, y, watchW, h, t, WatchFromBench, 17);
            x += watchW + 12f;
            float mineW = Kit.TextWidth("내 플레이만 보기", 17, FontStyle.Bold) + 40f;
            Kit.Secondary(_controls, "HighlightsOnly", "내 플레이만 보기", x, y, mineW, h, t, () => SetHighlightsOnly(true), 17);
            SkipGroup(t, PageX + PageW - 16f - SkipGroupWidth(), BenchFootY + (BenchFootH - FootBtnH) / 2f, FootBtnH);
        }
    }
}
