using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 지나간 내 장면 다시 보기 (확정 시안 P45SceneHover · P45SceneWatch). 경기 흐름 칸의 지나간 점이나 오른쪽 '내 장면' 탭에서 고른다.
    // 어느 쪽으로 들어가도 같은 "다시 보는 중" 상태다. 다시 보기 전 자리(_resumeDs)가 경기 진행 자리로 남는다 (흐름 칸의 지금 위치 막대도 그 자리).
    // 다시 보던 장면이 끝나도 바로 돌아가지 않고 이어서 재생하다가 (내 활약이 연달아 이어질 수 있다), 내 장면이 끊겨 넘기기 창이 뜰 차례가 되면
    // 아직 안 본 새 내 장면(다시 보기 전 자리의 다음 장면)으로 간다. 이미 본 장면들을 차례로 다시 재생하지 않는다.
    // [이어서 보기]는 기다리지 않고 바로 다시 보기 전 자리로 간다
    public sealed partial class MyGameScreen
    {
        private const float BannerResumeGap = 8f;   // 전체 경기 보기: 코트 위 장면 표시 옆 [이어서 보기]

        private int _replayScene = -1;   // 다시 보는 장면 순번 (-1 = 다시 보는 중이 아니다)
        private float _resumeDs;         // 다시 보기 전 경기 진행 자리
        private bool _resumeForced;      // 다시 보기 전 "벤치에서 경기 화면 보기" 상태

        public bool Replaying => _replayScene >= 0;
        public int ReplayingScene => _replayScene;

        // 경기 진행 자리 (다시 보는 중이면 다시 보기 전 자리)
        public float LiveDs => Replaying ? _resumeDs : View.TimeDs;

        // 이미 재생된 내 장면인가 (경기 진행 자리보다 앞에서 끝났다). 아직 안 나온 장면은 다시 보기로 고를 수 없다
        public bool ScenePast(int index) => index >= 0 && index < _scenes.Count && _scenes[index].EndDs <= LiveDs;

        public int PastSceneCount
        {
            get
            {
                int n = 0;
                for (int i = 0; i < _scenes.Count && ScenePast(i); i++) n++;
                return n;
            }
        }

        // 지나간 장면을 처음(StartDs)부터 다시 재생한다. 다시 보는 중에 다른 장면을 골라도 돌아갈 자리는 처음 자리 그대로
        public void ReplayScene(int index)
        {
            if (_done || !ScenePast(index)) return;
            UiSound.MarkSelect();
            if (!Replaying)
            {
                _resumeDs = View.TimeDs;
                _resumeForced = ForcedCourt;
            }
            _replayScene = index;
            _endHold = 0f;
            _tacticAlertUntil = -1f;   // 떠 있던 작전 카드는 닫는다 (카드가 떠 있으면 경기가 멈춘다)
            Paused = false;
            View.Seek(_scenes[index].StartDs);
            CheckMode();
            Refresh(force: true);
        }

        // [이어서 보기]: 바로 다시 보기 전 자리로
        public void ResumeLive()
        {
            if (!Replaying) return;
            UiSound.MarkSelect();
            float target = _resumeDs;
            CancelReplay();
            View.Seek(target);
            CheckMode();
            Refresh(force: true);
        }

        // 다시 보던 흐름이 끊겼다 (내 장면 밖으로 나왔다, 또는 다시 보기 전 자리에 닿았다): 경기 진행 자리로 돌아간다
        private void CheckReplayEnd()
        {
            int now = (int)View.TimeDs;
            if (MyScenes.At(_scenes, now) >= 0 && View.TimeDs < _resumeDs) return;
            float target = ReplayExitDs();
            CancelReplay();
            View.Seek(target);
        }

        // 다시 보기를 마치고 갈 곳. 내 플레이 보기: 다시 보기 전에 보던 장면 안이었으면 그 자리, 장면 사이였으면 아직 안 본 다음 장면의 처음.
        // 전체 경기 보기: 다시 보기 전 자리
        private float ReplayExitDs()
        {
            if (!HighlightsOnly) return _resumeDs;
            int resume = (int)_resumeDs;
            if (ActiveSceneAt(resume) >= 0) return _resumeDs;
            int next = NextActiveScene(resume);
            return next >= 0 ? _scenes[next].StartDs : _resumeDs;
        }

        // 다시 보기 상태만 접는다 (시간은 옮기지 않는다). 다시 보던 동안의 작전 변화는 카드로 띄우지 않는다:
        // 다음에 코트를 보는 순간을 "보지 않다가 돌아옴"으로 쳐서 칩에 "새 작전"만 붙는다 (MyGameScreen.TacticAlert.cs)
        private void CancelReplay()
        {
            if (!Replaying) return;
            _replayScene = -1;
            ForcedCourt = _resumeForced;
            _endHold = 0f;
            _wasWatching = false;
        }

        private static float BannerResumeW() => Kit.TextWidth("이어서 보기", 15, FontStyle.Bold) + 32f;

        // 버튼 층: 흐름 칸의 지나간 점 · 이어서 보기 (내 플레이 보기), 코트 위 장면 표시 옆 이어서 보기 (전체 경기 보기)
        private void RewatchControls(Theme t)
        {
            if (HighlightsOnly)
            {
                FlowDotButtons(t);
                SceneKindChecks(t);   // 볼 장면 종류 체크 (MyGameScreen.SceneKinds.cs)
                if (Replaying) FlowResumeButton(t);
                else if (Mode == MyGameView.Skip && NoSceneKinds) ZeroCardButtons(t);
                return;
            }
            if (!Replaying || Mode != MyGameView.Court) return;
            float w = SceneBannerWidth();
            float x = SceneBannerX(w) + w + BannerResumeGap, y = CourtY + ChipTop - 2f;
            Kit.Primary(_controls, "ResumeLive", "이어서 보기", x, y, BannerResumeW(), SceneBannerH, t, ResumeLive, 15);
        }
    }
}
