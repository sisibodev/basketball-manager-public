using System.Collections.Generic;
using System.Linq;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 오늘의 스타팅 움직임 (확정 시안 D07-05 · D08-05).
    // 공통 순서: ① 바탕과 팀 머리(0초) → ② 선수 칸(0.35초부터) → ③ VS 도장(1.6초, 선수 칸이 늦게 끝나면 그 뒤) → ④ 내 칸 금빛(VS + 0.6초) → ⑤ 시작 버튼
    public sealed partial class MyGameScreen
    {
        private const float CellsAt = 0.35f;
        private const float SlideSeconds = 0.5f, SlideStep = 0.14f, SlideSideStep = 0.07f;
        private const float IntroFarAway = 1300f, FarSide = 1500f, IntroStartScale = 0.4f;
        private const float RollStep = 0.26f, RollSideStep = 0.13f;
        private const float FaceoffStep = 0.28f, FaceoffSeconds = 0.6f, FaceoffPush = 23f, FaceoffNear = 420f;
        private const float SweepSeconds = 0.8f, SweepFrom = -400f, SweepTo = 2320f, SweepBeamW = 90f, SweepCellSeconds = 0.3f, SweepNudge = 40f;
        private const float BounceStep = 0.12f, BounceSideStep = 0.5f, BounceSeconds = 0.72f, BounceFall = 760f, BounceHop = 30f;
        private const float VsAtLeast = 1.6f, VsSeconds = 0.4f, FlashAfterVs = 0.6f, FlashSeconds = 0.9f, FootAfterFlash = 0.2f;
        private const float RiseSeconds = 0.5f, RiseDrop = 14f;

        private enum IntroMove { Slide, Flip, Clash, Drop, Stamp }

        private sealed class Entrant
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Vector2 Target, From, Over;
            public float Delay, Seconds, Scale = 1f;
            public IntroMove Move;
        }

        private readonly List<Entrant> _entrants = new List<Entrant>();
        private float _cellsEnd, _vsAt, _flashAt;
        private Image _glow;
        private IntroRing _ring;
        private Graphic _beam;

        private void ResetIntroMotion()
        {
            _entrants.Clear();
            _cellsEnd = CellsAt;
            _vsAt = _flashAt = 0f;
            _glow = null;
            _ring = null;
            _beam = null;
        }

        // 선수 칸이 등장을 시작하는 때
        private static float CellDelay(IntroMotion motion, int order, int index, Rect r) => motion switch
        {
            IntroMotion.RollCall => CellsAt + index * RollStep + order * RollSideStep,
            IntroMotion.Faceoff => CellsAt + index * FaceoffStep,
            IntroMotion.Sweep => CellsAt + SweepSeconds * (r.x + r.width * 0.3f - SweepFrom) / (SweepTo - SweepFrom),
            IntroMotion.Bounce => CellsAt + index * BounceStep + order * BounceSideStep,
            _ => CellsAt + index * SlideStep + order * SlideSideStep,
        };

        // 선수 칸 하나. order 0 = 우리 팀(왼쪽·위), 1 = 상대. near = 포메이션처럼 두 팀이 멀리 떨어진 배치
        private void Enter(RectTransform rect, Rect r, IntroMotion motion, int order, int index, bool near)
        {
            IntroRecenter(rect);
            Vector2 target = rect.anchoredPosition;
            var e = new Entrant { Rect = rect, Group = EntrantGroup(rect, false), Target = target, From = target, Delay = CellDelay(motion, order, index, r), Seconds = SlideSeconds };
            float away = order == 0 ? -1f : 1f;   // 우리 팀은 왼쪽(위) 밖에서, 상대는 오른쪽(아래) 밖에서
            switch (motion)
            {
                case IntroMotion.FromCenter:
                    e.From = target + new Vector2(Ui.Reference.x / 2f - r.center.x, -(Ui.Reference.y / 2f - r.center.y));
                    e.Scale = IntroStartScale;
                    break;
                case IntroMotion.FromAbove: e.From = target + new Vector2(0f, -away * IntroFarAway); break;
                case IntroMotion.FromSides: e.From = target + new Vector2(away * FarSide, 0f); break;
                case IntroMotion.RollCall: e.Move = IntroMove.Flip; break;
                case IntroMotion.Faceoff:
                    e.Move = IntroMove.Clash;
                    e.Seconds = FaceoffSeconds;
                    e.From = target + new Vector2(away * (near ? FaceoffNear : FarSide), 0f);
                    e.Over = target - new Vector2(away * FaceoffPush, 0f);
                    break;
                case IntroMotion.Sweep:
                    e.Seconds = SweepCellSeconds;
                    e.From = target - new Vector2(SweepNudge, 0f);
                    break;
                default:
                    e.Move = IntroMove.Drop;
                    e.Seconds = BounceSeconds;
                    e.From = target + new Vector2(0f, BounceFall);
                    break;
            }
            _entrants.Add(e);
            _cellsEnd = Mathf.Max(_cellsEnd, e.Delay + e.Seconds);
        }

        // 맞대결 줄의 포지션 동그라미: 그 줄 선수와 함께 떠오른다
        private void FadeIn(RectTransform rect, Rect r, float delay)
        {
            IntroRecenter(rect);
            _entrants.Add(new Entrant { Rect = rect, Group = EntrantGroup(rect, false), Target = rect.anchoredPosition, From = rect.anchoredPosition, Delay = delay, Seconds = RiseSeconds });
        }

        // 팀 머리: 살짝 아래에서 떠오른다
        private void RiseIn(RectTransform rect, float delay)
        {
            Vector2 target = rect.anchoredPosition;
            _entrants.Add(new Entrant { Rect = rect, Group = EntrantGroup(rect, false), Target = target, From = target - new Vector2(0f, RiseDrop), Delay = delay, Seconds = RiseSeconds });
        }

        // VS: 2.4배에서 줄어들며 도장처럼 찍힌다. 내 칸 금빛과 시작 버튼 시각도 여기서 정한다
        private void StampIn(RectTransform rect, Rect r)
        {
            IntroRecenter(rect);
            _vsAt = Mathf.Max(VsAtLeast, _cellsEnd + 0.05f);
            _flashAt = _vsAt + FlashAfterVs;
            _entrants.Add(new Entrant { Rect = rect, Group = EntrantGroup(rect, false), Target = rect.anchoredPosition, From = rect.anchoredPosition, Delay = _vsAt, Seconds = VsSeconds, Move = IntroMove.Stamp });
        }

        // 시작 버튼 · 줄어드는 동그라미 · 안내 (누를 수는 처음부터 있다)
        private void FootIn(RectTransform rect)
        {
            _entrants.Add(new Entrant { Rect = rect, Group = EntrantGroup(rect, true), Target = rect.anchoredPosition, From = rect.anchoredPosition, Delay = _flashAt + FootAfterFlash, Seconds = RiseSeconds });
        }

        // 사선 쓸기: 금색 사선 빛줄기 (기울기는 점수판 머리띠와 같게)
        private void SweepBeam(Theme t)
        {
            float slant = Ui.Reference.y * ScoreBand.Slant / ScoreBand.Height;
            _beam = StripeGraphic.Add(_intro, "IntroSweep", SweepFrom, 0f, SweepBeamW, Ui.Reference.y, slant, t.Me, false);
            IntroAlpha(_beam, 0f);
        }

        private static CanvasGroup EntrantGroup(RectTransform rect, bool clickable)
        {
            var group = rect.gameObject.AddComponent<CanvasGroup>();
            group.interactable = clickable;
            group.blocksRaycasts = clickable;
            return group;
        }

        // 가운데를 기준점으로 (뒤집기 · 도장이 제자리에서 돌고 줄도록). 화면 위 자리는 그대로
        private static void IntroRecenter(RectTransform rect)
        {
            Vector2 size = rect.sizeDelta;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition += new Vector2(size.x / 2f, -size.y / 2f);
        }

        private void MoveEntrants()
        {
            foreach (Entrant e in _entrants) ApplyEntrant(e, _introElapsed);
            if (_glow != null) IntroAlpha(_glow, FlashAlpha(_introElapsed - _flashAt));
            if (_ring != null) _ring.Fill = _introLeft / IntroSeconds;
            if (_beam != null) MoveBeam(_introElapsed);
        }

        private static float IntroEase(float u) => 1f - Mathf.Pow(1f - u, 3f);

        private static void ApplyEntrant(Entrant e, float time)
        {
            float u = e.Seconds <= 0f ? 1f : Mathf.Clamp01((time - e.Delay) / e.Seconds);
            if (u >= 1f)
            {
                PlaceEntrant(e, e.Target, Vector3.one, 0f, 1f);
                return;
            }
            float eased = IntroEase(u);
            switch (e.Move)
            {
                case IntroMove.Flip:
                    // 세로축으로 뒤집히며 나타난다: 95도에서 0도로 (가로 폭 = cos) + 0.8배에서 제 크기로
                    float angle = Mathf.Lerp(95f, 0f, eased) * Mathf.Deg2Rad;
                    float s = Mathf.Lerp(0.8f, 1f, eased);
                    PlaceEntrant(e, e.Target, new Vector3(Mathf.Abs(Mathf.Cos(angle)) * s, s, 1f), 0f, Mathf.Clamp01(u * 3f));
                    break;
                case IntroMove.Clash:
                    const float push = 0.6f;
                    Vector2 at = u < push ? Vector2.LerpUnclamped(e.From, e.Over, IntroEase(u / push))
                        : Vector2.Lerp(e.Over, e.Target, Mathf.SmoothStep(0f, 1f, (u - push) / (1f - push)));
                    PlaceEntrant(e, at, Vector3.one, 0f, Mathf.Clamp01(u * 4f));
                    break;
                case IntroMove.Drop:
                    PlaceEntrant(e, DropAt(e, u), Vector3.one, 0f, Mathf.Clamp01(u * 6f));
                    break;
                case IntroMove.Stamp:
                    float scale = u < 0.6f ? Mathf.Lerp(2.4f, 0.92f, IntroEase(u / 0.6f)) : Mathf.Lerp(0.92f, 1f, (u - 0.6f) / 0.4f);
                    PlaceEntrant(e, e.Target, Vector3.one * scale, Mathf.Lerp(8f, 0f, Mathf.Clamp01(u / 0.6f)), Mathf.Clamp01(u * 2.5f));
                    break;
                default:
                    PlaceEntrant(e, Vector2.LerpUnclamped(e.From, e.Target, eased), Vector3.one * Mathf.Lerp(e.Scale, 1f, eased), 0f, Mathf.Clamp01(u * 3f));
                    break;
            }
        }

        // 위에서 떨어져(가속) 한 번 30쯤 튀고 멈춘다
        private static Vector2 DropAt(Entrant e, float u)
        {
            const float fall = 0.55f;
            if (u < fall)
            {
                float v = u / fall;
                return Vector2.Lerp(e.From, e.Target, v * v);
            }
            float w = (u - fall) / (1f - fall);
            return e.Target + new Vector2(0f, BounceHop * Mathf.Sin(w * Mathf.PI));
        }

        private static void PlaceEntrant(Entrant e, Vector2 position, Vector3 scale, float rotation, float alpha)
        {
            e.Rect.anchoredPosition = position;
            e.Rect.localScale = scale;
            e.Rect.localEulerAngles = new Vector3(0f, 0f, rotation);
            e.Group.alpha = alpha;
        }

        // 내 칸 금빛: 0.3초 동안 밝아졌다가 0.6초 동안 사라진다
        private static float FlashAlpha(float since)
        {
            const float peak = 0.55f, rise = 0.3f;
            if (since <= 0f || since >= FlashSeconds) return 0f;
            return since < rise ? peak * since / rise : peak * (1f - (since - rise) / (FlashSeconds - rise));
        }

        private void MoveBeam(float time)
        {
            float u = (time - CellsAt) / SweepSeconds;
            if (u <= 0f || u >= 1f)
            {
                IntroAlpha(_beam, 0f);
                return;
            }
            // 빛줄기 가운데가 SweepFrom에서 SweepTo로 지나간다 (상자 왼쪽 위 기준이라 사선 폭의 반을 뺀다)
            float slantHalf = (_beam.rectTransform.sizeDelta.x - SweepBeamW) / 2f;
            float center = Mathf.Lerp(SweepFrom, SweepTo, u);
            _beam.rectTransform.anchoredPosition = new Vector2(center - SweepBeamW / 2f - slantHalf, 0f);
            IntroAlpha(_beam, 0.55f * Mathf.Sin(u * Mathf.PI));
        }

        // 연출을 끝낸 모습으로 (스크린샷·테스트용)
        public void SettleIntro()
        {
            _introElapsed = IntroSeconds;
            MoveEntrants();
        }

        // 선수 칸 · 팀 머리 · VS · 버튼이 전부 제자리에 와서 다 보이는가
        public bool IntroSettled => _entrants.All(e => (e.Rect.anchoredPosition - e.Target).sqrMagnitude < 1f
            && e.Group.alpha >= 0.999f && (e.Rect.localScale - Vector3.one).sqrMagnitude < 1e-4f);
    }
}
