using System.Collections.Generic;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Replay;
using Basketball.Sim.Seasons;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 경기 화면의 글자판 (확정 시안 D01-08: 위 점수판 머리띠 · 코트 아래 내 기록 한 줄 · 오른쪽 문자 중계)
    // 틀(_content): 모드·테마·탭·배너처럼 상태가 바뀔 때만 다시 만든다. 코트를 볼 때의 점수판·내 기록·중계 카드는 틀에 한 번 만들고 글자와 숫자만 바꾼다.
    // 중계 줄: 새 중계가 보일 때 그 줄들만 다시 만든다.
    // 패널(_panels): 벤치 진행·양 팀 기록·내 장면만 보기처럼 모양이 계속 바뀌는 화면은 기록이 바뀔 때·일정 시간마다 이 층만 다시 만든다.
    // (예전에는 경기 시간 1초마다 글자판 전체를 지우고 새로 만들어 한 번에 20~35ms, 느린 PC에서는 훨씬 길어 재생이 끊기고 느려졌다)
    public sealed partial class MyGameScreen
    {
        private const int ValueRedrawDs = 10;    // 코트: 숫자는 경기 시간 1초마다 바꾼다 (글자만 바꿔 싸다)
        private int _valueAtDs;                  // 지금 보이는 값을 계산한 시각 (그 간격의 시작)
        private const int PanelRedrawDs = 100;   // 코트의 패널(양 팀 기록·내 장면만 보기)은 10초마다 다시 만든다 (기록이 바뀌면 바로)
        private const float SidePad = 18f, SideTop = 14f, SideTabsH = 50f, SideBodyY = SideTop + SideTabsH + 10f;

        // 틀·버튼 층을 다시 만들지 정하는 상태. 예전에는 매 프레임 긴 문자열을 만들어 비교했다 (프레임마다 할당)
        private struct BoardState
        {
            public MyGameView Mode;
            public bool Paused, ForcedCourt, HighlightsOnly, Finished, BoxShown, BoxSortAsc, Starter, Alert, InTimeout;
            public float Speed;
            public int BoxSide, BoxSort, Period, AlertId, SideTab, ReplayScene;
            public MySceneKind Kinds;
            public string Theme, Tactic0, Tactic1;
            public bool Open0, Open1, Fresh0, Fresh1;

            public bool Same(in BoardState o) =>
                Mode == o.Mode && Paused == o.Paused && ForcedCourt == o.ForcedCourt && HighlightsOnly == o.HighlightsOnly && Finished == o.Finished
                && BoxShown == o.BoxShown && BoxSortAsc == o.BoxSortAsc && Starter == o.Starter && Alert == o.Alert && InTimeout == o.InTimeout
                && Speed.Equals(o.Speed) && BoxSide == o.BoxSide && BoxSort == o.BoxSort && Period == o.Period && AlertId == o.AlertId
                && SideTab == o.SideTab && ReplayScene == o.ReplayScene && Theme == o.Theme && Tactic0 == o.Tactic0 && Tactic1 == o.Tactic1
                && Open0 == o.Open0 && Open1 == o.Open1 && Fresh0 == o.Fresh0 && Fresh1 == o.Fresh1 && Kinds == o.Kinds;
        }

        private BoardState _boardState, _controlsState;
        private bool _hasBoard, _hasControls, _hasValues, _hasPanels;
        private int _controlsPast;
        private (int tick, int home, int away, int feed) _valueKey, _panelKey;
        private RectTransform _panels;
        private Text _clockLabel, _periodLabel, _myScoreLabel, _theirScoreLabel, _statusLabel;
        private Transform _myCard, _feedCard;
        private RectTransform _feedRows;
        private float _feedH;
        private int _feedShown = -2;
        private readonly Text[] _cellValues = new Text[12];
        private Text _minutesLabel, _energyValue;
        private RectTransform _energyBar;

        // 코트를 보며 내 기록·중계 카드가 나오는 화면 (가장 오래 보는 화면이라 틀에 한 번만 만든다)
        private bool OnCourtBoard => Mode == MyGameView.Court && !HighlightsOnly && SideTab == SideTabFeed;

        // 오른쪽 칸 높이: 내 플레이만 보기는 아래에 경기 흐름 칸이 들어간다
        private float SideH => (HighlightsOnly ? FlowY - 16f : SideBottom) - CourtY;

        private void Refresh(bool force = false)
        {
            BoardState state = CurrentState();
            Theme t = ScreenTheme(ThemeSettings.Current);   // 올스타전이면 먹색 바탕 · 금색 줄
            if (force || !_hasBoard || !state.Same(_boardState) || _content == null)
            {
                _boardState = state;
                _hasBoard = true;
                _hasValues = _hasPanels = false;
                _feedShown = -2;
                BuildBoard(t);
            }

            // 코트에서는 새 기록이 보이면 바로 바꾼다 (좌표 재생은 시계가 멈춘 자유투·작전 타임 사이에도 중계·점수가 바뀐다)
            (int home, int away) pending = Mode == MyGameView.Court ? View.PendingPoints() : (0, 0);
            int feed = Mode == MyGameView.Court ? LastTextFrame(View.FeedIndex) : 0;   // 패스처럼 글이 없는 기록으로는 중계·기록판을 다시 그리지 않는다
            int valueTick = Mode == MyGameView.Skip ? (int)(_realSeconds * SkipRedrawsPerSecond) : (int)View.TimeDs / (Mode == MyGameView.Bench ? 300 : ValueRedrawDs);
            var valueKey = (valueTick, pending.home, pending.away, feed);
            if (!_hasValues || valueKey != _valueKey)
            {
                _valueKey = valueKey;
                _hasValues = true;
                _liveBox ??= new LiveBoxCursor(_timeline);
                // 값은 그 간격의 시작 시각으로 계산한다: 간격 중간에 화면을 새로 그려도 같은 숫자가 나오게
                // (2026-11-18: 다시 그린 화면만 "투입 5분 29초째", 그 자리에서 바꾼 화면은 "5분 28초째"로 1초 어긋났다)
                _valueAtDs = Mode == MyGameView.Skip ? (int)View.TimeDs : valueTick * (Mode == MyGameView.Bench ? 300 : ValueRedrawDs);
                Dictionary<int, LiveLine> live = _liveBox.At(_valueAtDs);
                ReplayFrame f = View.Frame;
                HeaderValues(f, pending);
                if (_myCard != null || _spectatorCard != null) CourtValues(t, live);   // 올스타전 관전 칸도 값이 바뀐다
                if (_feedCard != null && feed != _feedShown)
                {
                    _feedShown = feed;
                    FeedRows(t);
                }
                int panelTick = Mode == MyGameView.Court ? (int)View.TimeDs / PanelRedrawDs : valueTick;
                var panelKey = (panelTick, pending.home, pending.away, feed);
                if (_panels != null && (!_hasPanels || panelKey != _panelKey))
                {
                    _panelKey = panelKey;
                    _hasPanels = true;
                    RebuildPanels(t, f, live);
                }
            }
            RefreshClock();

            // 버튼 층은 지나간 내 장면 수가 바뀔 때도 다시 만든다 (내 장면 탭 목록 · 흐름 칸의 누를 수 있는 점이 늘어난다)
            int past = PastSceneCount;
            if (force || !_hasControls || !state.Same(_controlsState) || past != _controlsPast || _controls == null)
            {
                _controlsState = state;
                _controlsPast = past;
                _hasControls = true;
                Clear(_controls);
                _controls = Ui.Stage(_hud.transform, "Controls");
                if (Mode != MyGameView.Bench) TacticChips(t);   // 코트 위 양쪽의 두 팀 작전 (누르면 펼침)
                if (Mode != MyGameView.Bench) SideTabs(t);      // 오른쪽 칸: 문자 중계 / 양 팀 기록 / 내 장면
                if (Mode != MyGameView.Bench) RewatchControls(t);   // 흐름 칸의 지나간 점 · [이어서 보기] (MyGameScreen.Rewatch.cs)
                if (TacticAlertShown && !StarterBannerShown) TacticAlert(t);   // 눌러서 닫으므로 자주 다시 만들지 않는 쪽에 둔다
                if (Mode == MyGameView.Bench) BenchButtons(t);
                else Footer(t);
            }
            _controls.SetAsLastSibling();
            if (_intro != null) _intro.SetAsLastSibling();
        }

        private BoardState CurrentState()
        {
            string[] names = ChipCards();
            bool bench = Mode == MyGameView.Bench;   // 벤치는 머리띠의 작전 이름만 본다 (칩이 없다)
            return new BoardState
            {
                Mode = Mode, Paused = Paused, Speed = Speed, ForcedCourt = ForcedCourt, HighlightsOnly = HighlightsOnly, Finished = Finished,
                BoxShown = BoxShown, BoxSide = BoxSide, BoxSort = BoxSort, BoxSortAsc = BoxSortAsc, Period = CurrentPeriod, Theme = ThemeSettings.Current.Name,
                Starter = StarterBannerShown, Alert = TacticAlertShown, AlertId = _tacticAlertId, InTimeout = View.InTimeout,
                Tactic0 = names[0], Tactic1 = names[1],
                Open0 = !bench && _chipOpen[0], Open1 = !bench && _chipOpen[1], Fresh0 = !bench && ChipFresh(0), Fresh1 = !bench && ChipFresh(1),
                SideTab = SideTab, ReplayScene = _replayScene, Kinds = SceneKinds,
            };
        }

        // 틀: 점수판, 아래 조작 줄 카드, (코트) 상태 표시·내 기록·중계 카드 또는 (그 밖) 패널 층, 선발 배너
        private void BuildBoard(Theme t)
        {
            Clear(_content);
            _content = Ui.Stage(_hud.transform, "Content");
            _panels = null;
            _myCard = _feedCard = null;
            _feedRows = null;
            _statusLabel = null;
            if (Mode == MyGameView.Bench) Ui.Rect(_content, "Background", 0f, 0f, Ui.Reference.x, Ui.Reference.y, t.Bg);
            Header(t);
            FooterCard(t);
            if (OnCourtBoard)
            {
                if (!View.InTimeout) CourtStatus(_content, t);   // 작전 타임에는 선수들이 그 자리(아래 사이드라인 밖 벤치)에 선다
                MyLineCard(_content, t);
                FeedCard(_content, t);
                if (Replaying) SceneBanner(_content, t);   // 전체 경기 보기에서 지나간 내 장면을 다시 보는 중
            }
            else _panels = Ui.Stage(_content, "Panels");
            if (StarterBannerShown) StarterBanner(t);
        }

        private void RebuildPanels(Theme t, ReplayFrame f, Dictionary<int, LiveLine> live)
        {
            // 벤치 진행 화면 · 장면 사이 넘기기는 한 번 그린 뒤 값만 바꾼다 (MyGameScreen.Bench.cs · MyGameScreen.SkipValues.cs)
            if (Mode == MyGameView.Bench && BenchBuilt)
            {
                BenchValues(t, f, live);
                return;
            }
            if (Mode == MyGameView.Skip && SkipBuilt())
            {
                SkipValues(t, live);
                return;
            }
            int index = _panels.GetSiblingIndex();
            Clear(_panels);
            _panels = Ui.Stage(_content, "Panels");
            _panels.SetSiblingIndex(index);   // 선발 배너 아래
            _myCard = _feedCard = null;
            _statusLabel = null;
            if (Mode == MyGameView.Bench) BenchPage(t, f, live);
            else CourtPanels(t, live);
        }

        // ── 위 점수판 머리띠 (내 팀 왼쪽) ──

        private void Header(Theme t)
        {
            bool court = Mode == MyGameView.Court, skip = Mode == MyGameView.Skip;
            bool shotBox = court && !Finished;   // 코트를 볼 때: 가운데에 쿼터 · 시계, 그 옆에 샷 클락 칸 (MyGameScreen.ShotClock.cs)
            string sub = Finished ? "" : shotBox ? PeriodText(View.Frame) : skip ? (NoSceneKinds ? "볼 장면 종류 없음 · 멈춤" : "내 장면까지 빠르게 넘기는 중") : "빠른 진행 중";
            string center = shotBox ? TimeText() : ClockText(View.Frame);
            Image band = ScoreBand.Draw(_content, PageX, HeadY, PageW, BandSide(_mySide), BandSide(1 - _mySide), center, sub, t,
                centerMinW: shotBox ? ShotCenterW : ScoreBand.MinCenterW, bandMinW: Results.ResultPage.SummaryBandW);   // 팀 칸 길이는 경기 요약과 같게 (2026-11-16)
            band.name = "Scoreboard";
            Transform b = band.transform;
            _clockLabel = Renamed(b, "Center", "Clock");
            _clockShown = long.MinValue;
            Text subLabel = Renamed(b, "CenterSub", shotBox ? "Period" : "Fast");
            _periodLabel = shotBox ? subLabel : null;
            _shotBox = null;
            if (shotBox) ShotClockBox(b, t);
            if (skip && subLabel != null)
            {
                subLabel.color = t.AccentText;
                subLabel.fontStyle = FontStyle.Bold;
            }
            _myScoreLabel = Renamed(b, "LeftScore", "MyScore");
            _theirScoreLabel = Renamed(b, "RightScore", "TheirScore");
            // 1초마다 바뀌는 시계 · 샷 클락과 점수는 제 캔버스에 (큰 HUD 캔버스 전체를 다시 묶지 않게)
            Ui.OwnCanvas(_clockLabel);
            Ui.OwnCanvas(_periodLabel);
            Ui.OwnCanvas(_shotBox);
            Ui.OwnCanvas(_myScoreLabel);
            Ui.OwnCanvas(_theirScoreLabel);
            if (Mode == MyGameView.Bench) BandTactics(b);
        }

        private ScoreBand.Side BandSide(int side)
        {
            TeamIdentity team = Result.Box(side).Team.Identity;
            return new ScoreBand.Side { Team = team, Name = team.KoreanName, Record = AllStar ? AllStarBandLine(side) : BandRecord(side), Score = "" };
        }

        private static Text Renamed(Transform parent, string from, string to)
        {
            Transform child = parent.Find(from);
            if (child == null) return null;
            child.name = to;
            return child.GetComponent<Text>();
        }

        // "6승 6패": 오늘 경기를 뺀 정규 시즌 전적 (경기는 이미 계산돼 있어 그대로 쓰면 결과가 드러난다). 정규 시즌이 아니면 비운다
        private string BandRecord(int side)
        {
            Season season = _player.Season;
            if (season == null || season.Phase != SeasonPhase.RegularSeason) return "";
            TeamBox box = Result.Box(side);
            TeamRecord r = season.Standings.Of(box.Team.Id);
            if (DayPending) return $"{r.Wins}승 {r.Losses}패";   // 오늘 경기는 아직 순위에 없다
            bool won = box.Points > Result.Box(1 - side).Points;
            int wins = Mathf.Max(0, r.Wins - (won ? 1 : 0)), losses = Mathf.Max(0, r.Losses - (won ? 0 : 1));
            return $"{wins}승 {losses}패";
        }

        // 벤치 대기 (시안 D01-10): 작전 표시는 머리띠의 팀 이름 아래. 이름 · 전적을 위로 올리고 그 아래에 작전 꼬리표
        private const float BandTagH = 22f, BandTextX = 98f;   // 머리띠 안 팀 이름 글자 시작 (가장자리 26 + 마크 58 + 14)

        private void BandTactics(Transform band)
        {
            string[] names = ChipCards();
            foreach ((string prefix, int side, bool right) in new[] { ("Left", _mySide, false), ("Right", 1 - _mySide, true) })
            {
                MoveY(band, prefix + " Name", 2f);
                MoveY(band, prefix + " Record", 42f);
                string text = $"작전 · {names[side]}";
                float w = Kit.TextWidth(text, 13, FontStyle.Bold) + 16f;
                float x = right ? PageW - BandTextX - w : BandTextX;
                Image tag = Ui.Rect(band, $"BandTactic {side}", x, 66f, w, BandTagH, new Color(1f, 1f, 1f, 0.16f), 6);
                Ui.Label(tag.transform, "Text", text, 0f, 0f, w, BandTagH, 13, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            }
        }

        private static void MoveY(Transform parent, string name, float y)
        {
            if (parent.Find(name) is RectTransform rt) rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, -y);
        }

        // 슛·자유투 점수는 공이 림에 닿을 때 올라간다 (코트를 보고 있을 때)
        private void HeaderValues(ReplayFrame f, (int home, int away) pending)
        {
            int myScore = _mySide == GameResult.HomeSide ? f.HomeScore - pending.home : f.AwayScore - pending.away;
            int theirScore = _mySide == GameResult.HomeSide ? f.AwayScore - pending.away : f.HomeScore - pending.home;
            if (Finished)
            {
                myScore = Result.Box(_mySide).Points;
                theirScore = Result.Box(1 - _mySide).Points;
            }
            if (_myScoreLabel != null) _myScoreLabel.text = myScore.ToString();
            if (_theirScoreLabel != null) _theirScoreLabel.text = theirScore.ToString();
        }

        private string ClockText(ReplayFrame f) =>
            Finished ? "경기 종료" : $"{ReplayTimeline.PeriodLabel(f.Period)} {ReplayHud.Clock(ReplayHud.ClockDs(View))}";

        // 시계와 샷 클락은 보이는 초 · 쿼터가 바뀔 때만 글자를 만든다 (점수판을 다시 만들면 Header가 _clockShown을 비운다)
        private long _clockShown = long.MinValue;

        private void RefreshClock()
        {
            ReplayFrame f = View.Frame;
            long key = Finished ? -1L : ((long)f.Period << 32) | (uint)(ReplayHud.ClockDs(View) / 10);
            if (key != _clockShown)
            {
                _clockShown = key;
                if (_clockLabel != null) _clockLabel.text = _periodLabel != null ? TimeText() : ClockText(f);
                if (_periodLabel != null) _periodLabel.text = PeriodText(f);
            }
            RefreshShotClock();
        }

        // 아래 조작 줄 카드 (버튼은 버튼 층이 그 위에 올린다)
        private void FooterCard(Theme t)
        {
            bool bench = Mode == MyGameView.Bench;
            Ui.Card(_content, "FooterCard", PageX, bench ? BenchFootY : FootY, PageW, bench ? BenchFootH : FootH, t);
        }

        // ── 코트 화면 패널 ──

        // 패널 층: 내 장면만 보기(장면 표시·넘기기 카드·경기 흐름), 양 팀 기록, 그 밖의 코트 화면. 내 기록 한 줄은 늘 코트 아래에 둔다
        private void CourtPanels(Theme t, Dictionary<int, LiveLine> live)
        {
            if (HighlightsOnly)
            {
                if (Mode == MyGameView.Skip && NoSceneKinds) ZeroCard(t);   // 볼 장면 종류가 없어 멈춰 있다 (MyGameScreen.SceneKinds.cs)
                else if (Mode == MyGameView.Skip) SkipCard(t);
                else SceneBanner(_panels, t);
                FlowStrip(t);
            }
            else
            {
                if (!View.InTimeout) CourtStatus(_panels, t);
                if (Replaying) SceneBanner(_panels, t);
            }

            MyLineCard(_panels, t);
            if (BoxShown) BoxPanel(t, View.Frame, live);
            else if (!ScenesShown)   // 내 장면 탭은 버튼 층에 그린다 (다시 보기 버튼이 다시 그리기에 사라지지 않게. MyGameScreen.SceneList.cs)
            {
                FeedCard(_panels, t);
                FeedRows(t);
            }
            CourtValues(t, live);
            if (Mode == MyGameView.Skip && !NoSceneKinds) MarkSkipBuilt();   // 볼 종류가 없으면 넘기기 카드 대신 멈춤 카드라 값만 바꿀 막대가 없다
        }

        // 코트 왼쪽 아래: 지금 상태
        private void CourtStatus(Transform parent, Theme t)
        {
            Image tag = Ui.Rect(parent, "CourtStatus", CourtX + 12f, CourtY + CourtH - 50f, 520f, 38f, t.Side, 8);
            _statusLabel = Ui.Label(tag.transform, "Text", "", 14f, 0f, 500f, 38f, 15, t.SideTitle, TextAnchor.MiddleLeft);
            Ui.OwnCanvas(_statusLabel);   // "투입 3분 12초째"는 1초마다 바뀐다
        }

        // 내 기록 · 상태 숫자만 바꾼다 (칸은 MyGameScreen.MyLine.cs)
        private void CourtValues(Theme t, Dictionary<int, LiveLine> live)
        {
            live.TryGetValue(MyId, out LiveLine mine);
            mine ??= new LiveLine();
            Player me = _player.Me;
            if (_statusLabel != null)
            {
                int stint = MyGameFlow.StintDs(_timeline, Mode == MyGameView.Skip ? (int)View.TimeDs : _valueAtDs, MyId);
                _statusLabel.text = Spectating ? $"올스타전 관전 중 · 개최 {HostName()}"
                    : stint > 0 ? $"{me?.KoreanName} 코트 위 · 투입 {stint / 600}분 {stint / 10 % 60}초째" : $"{me?.KoreanName} 벤치 · 벤치에서 경기 화면을 보는 중";
            }
            SpectatorValues(live);   // 올스타전 관전: 공헌도 상위 3명 (관전 칸이 없으면 아무것도 안 한다)
            if (_myCard == null) return;
            MyLineValues(t, mine, me);
        }

        // 오른쪽 칸 (문자 중계): 위에 탭(버튼 층), 아래에 중계 줄. 줄은 FeedRows가 채운다
        private void FeedCard(Transform parent, Theme t)
        {
            _feedH = SideH;
            _feedCard = Ui.Card(parent, "Feed", SideX, CourtY, SideW, _feedH, t).transform;
            Ui.Label(_feedCard, "Head", "내 장면은 굵게 · 최근 것이 위", SidePad, _feedH - SideTop - 22f, SideW - SidePad * 2f, 22f, 14, t.Sub, TextAnchor.MiddleLeft);
            _feedRows = null;
        }

        // index 이하에서 중계 글이 있는 마지막 기록 (없으면 -1). 같은 index를 연달아 물으면 앞 답을 쓴다
        private int LastTextFrame(int index)
        {
            if (index == _lastTextAsked) return _lastTextFound;
            int i = index;
            while (i >= 0 && _timeline.Frames[i].Text == null) i--;
            _lastTextAsked = index;
            _lastTextFound = i;
            return i;
        }

        private int _lastTextAsked = int.MinValue, _lastTextFound = -1;
        private LiveBoxCursor _liveBox;   // 새 경기(Init)에서 비운다

        private FeedRowPool _feedPool;

        // 줄 칸은 카드마다 한 번 만들고 글자 · 자리만 바꾼다 (MyGameScreen.FeedPool.cs)
        private void FeedRows(Theme t)
        {
            if (_feedRows == null || _feedPool == null || _feedPool.Parent != _feedRows)
            {
                _feedRows = Ui.Box(_feedCard, "Rows", 0f, 0f, SideW, _feedH);
                _feedPool = new FeedRowPool(_feedRows, t, FeedTextSize, clockColumn: true);
            }
            float fy = SideBodyY, bottom = _feedH - SideTop - 22f - 8f;
            _feedPool.Begin();
            foreach ((ReplayFrame frame, bool isMe) in Feed(FeedLines, keyOnly: false))
            {
                // 긴 중계는 두 줄 높이를 쓴다. 칸 아래로 넘치는 줄은 그리지 않는다
                if (fy + FeedRowH > bottom) break;
                fy += _feedPool.Row(frame, isMe, SidePad, fy, SideW - SidePad * 2f, FeedRowH, bottom - fy);
            }
            _feedPool.End();
        }
    }
}
