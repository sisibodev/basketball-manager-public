using System.Collections.Generic;
using Basketball.Sim.Replay;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 플레이만 보기의 장면 사이 넘기기: 패널 층(넘기기 카드 · 경기 흐름 · 내 기록 · 중계)을 한 번 그린 뒤
    // 넘기는 동안(실제 초당 6번)은 막대 · 남은 시간 · 지나간 중계 · 흐름 위치만 바꾼다. 예전에는 그때마다 패널 층 전체를 다시 만들었다.
    // 다음 · 이전 장면이나 넘기는 구간이 바뀌면(모양이 달라지면) 예전처럼 다시 만든다. 양 팀 기록 탭은 값이 많아 늘 다시 만든다
    public sealed partial class MyGameScreen
    {
        private RectTransform _skipBuiltIn;          // 넘기기 화면을 그린 패널 층
        private (int next, int prev, int dot, int from, int to) _skipShape;
        private Transform _skipCard;
        private Image _skipBar;
        private Text _skipLeft;
        private readonly List<Text> _skipPassed = new List<Text>();
        private int _skipFeedShown = -2;

        // 지금 모양 (이 값이 그린 때와 같으면 값만 바꿔도 된다)
        private (int next, int prev, int dot, int from, int to) SkipShape()
        {
            int now = (int)View.TimeDs, live = (int)LiveDs;
            int dot = ActiveSceneAt(live);
            if (dot < 0) dot = NextActiveScene(live);   // 켠 종류 기준 (흐름 칸의 큰 점과 같다)
            return (NextActiveScene(now), PreviousActiveScene(now), dot, (int)_skipFromDs, (int)_skipToDs);
        }

        private bool SkipBuilt()
        {
            if (_panels == null || _skipBuiltIn != _panels || BoxShown) return false;
            if (_flowPlayed == null && LiveDs > 0f) return false;   // 지나간 구간 막대가 처음 생기는 때는 다시 그린다 (그리는 순서를 지키려고)
            return SkipShape() == _skipShape;
        }

        private void MarkSkipBuilt()
        {
            _skipBuiltIn = _panels;
            _skipShape = SkipShape();
            _skipFeedShown = View.FeedIndex;
        }

        private void SkipValues(Theme t, Dictionary<int, LiveLine> live)
        {
            float now = View.TimeDs, span = Mathf.Max(1f, _skipToDs - _skipFromDs);
            Ui.SetBar(_skipBar, SkipCardW - 64f, 12f, (now - _skipFromDs) / span, t.Me);
            string left = SkipLeftText(_skipShape.next, now);
            if (_skipLeft.text != left) _skipLeft.text = left;
            PassedLines(t);
            FlowPlayValues();
            int feed = View.FeedIndex;
            if (_feedCard != null && feed != _skipFeedShown)
            {
                _skipFeedShown = feed;
                FeedRows(t);
            }
            CourtValues(t, live);
        }
    }
}
