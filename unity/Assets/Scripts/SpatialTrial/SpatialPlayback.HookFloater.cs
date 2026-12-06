using Basketball.Unity.Replay;
using UnityEngine;

namespace Basketball.Unity.SpatialTrial
{
    // 훅슛·플로터 연출 (규칙 판 30의 4ft 밖 페인트 슛). 슛 계산은 미드레인지 그대로이고 그리는 모양만 다르다.
    // 훅슛: 드리블하던 공(진행 방향 앞)을 골대 반대쪽 몸 뒤로 크게 돌렸다가 머리 위로 들어 늦게 놓는다. 선수는 제자리에서 살짝만 뜬다.
    // 플로터: 골대 쪽으로 가던 걸음을 멈추지 않고 일찍 한 손으로 띄워, 보통 슛보다 높이 떴다가 림에 떨어진다
    public sealed partial class SpatialPlayback
    {
        public const float HookReleaseAt = 0.45f;     // 공을 몸 뒤로 돌리는 동안 (보통 슛 0.25)
        public const float HookReach = 1.6f;          // 몸 뒤로 돌린 공이 몸 중심에서 떨어진 거리 (피트)
        private const float HookLiftGrowth = 0.35f;   // 돌리며 머리 위로 들어 올리는 동안 공이 커진다
        private const float HookJumpHeight = 0.45f;   // 제자리에서 살짝만 뜬다 (점프슛 1)
        private const float HookOppositeDegrees = 170f;   // 공이 거의 골대 쪽에 있으면 공을 쥔 손 쪽으로 돈다

        public const float FloaterReleaseAt = 0.15f;  // 걸음을 멈추지 않고 일찍 띄운다
        private const float FloaterBallGrowth = 1.15f;   // 보통 슛(0.7)·레이업(1.0)보다 높이 띄운다
        private const float FloaterJumpHeight = 0.7f;
        public const float FloaterStride = 2f;        // 띄우며 골대 쪽으로 더 가는 거리 (피트)
        private const float FloaterLandAt = 0.45f;    // 그때 내려선다
        private const float FloaterRimGap = 3f;       // 림 바로 밑까지는 가지 않는다

        private readonly bool[] _hookLeg;     // 프레임 i → i+1 사이 훅슛
        private readonly bool[] _floaterLeg;  // 프레임 i → i+1 사이 플로터

        public bool IsHook(int f) => f >= 0 && f <= LastFrame && _hookLeg[f];
        public bool IsFloater(int f) => f >= 0 && f <= LastFrame && _floaterLeg[f];

        // 놓는 시점이 보통 슛과 다른 슛: 놓은 뒤 림에 닿을 때까지가 비행 시간이 되게 프레임 길이를 정한다
        public static float ShotFrameSeconds(float feet, float releaseAt) =>
            Mathf.Max(SecondsPerFrame, ShotFlightSeconds(feet) / (ShotRimAt - releaseAt));

        // 훅슛의 공 (슈터 중심에서): a = 0이면 드리블하던 자리, 1이면 골대 반대쪽 몸 뒤. 몸을 감싸듯 옆으로 돌아간다
        private Vector2 HookHold(int from, float a)
        {
            Vector2 start = HoldOffset(from, from, 0f);
            Vector2 toRim = CourtLayout.Basket(DirectionOf(_shotTeam[from])) - _ball[from];
            Vector2 behind = (toRim.sqrMagnitude > 0.01f ? -toRim.normalized : Vector2.left) * HookReach;
            if (start.sqrMagnitude < 0.0001f) start = behind;
            float from0 = Mathf.Atan2(start.y, start.x) * Mathf.Rad2Deg;
            float delta = Mathf.DeltaAngle(from0, Mathf.Atan2(behind.y, behind.x) * Mathf.Rad2Deg);
            if (Mathf.Abs(delta) > HookOppositeDegrees) delta = Mathf.Abs(delta) * (_side[from] >= 0 ? 1f : -1f);
            float s = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(a));
            float angle = (from0 + delta * s) * Mathf.Deg2Rad;
            float radius = Mathf.Lerp(start.magnitude, HookReach, s);
            return new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
        }

        // 훅슛의 공 크기: 돌리며 머리 위로 들어 올리고, 놓으면 점프슛처럼 떴다가 림으로
        private float HookBallScale(float t, float flight)
        {
            if (t < HookReleaseAt) return 1f + HookLiftGrowth * Mathf.SmoothStep(0f, 1f, t / HookReleaseAt);
            return 1f + HookLiftGrowth * (1f - flight) + ShotBallGrowth * Mathf.Sin(Mathf.PI * flight);
        }

        // 플로터 슈터: 띄우면서 골대 쪽으로 한 걸음 더 가 내려서고, 공이 림에 닿은 뒤 기록된 자리로
        private Vector2 FloaterPose(int from, float t, Vector2 start, Vector2 end)
        {
            Vector2 rim = CourtLayout.Basket(DirectionOf(_shotTeam[from]));
            Vector2 toRim = rim - start;
            float room = Mathf.Max(0f, toRim.magnitude - FloaterRimGap);
            Vector2 land = toRim.sqrMagnitude > 0.01f ? start + toRim.normalized * Mathf.Min(FloaterStride, room) : start;
            float rimAt = RimAt(from);
            if (t < FloaterLandAt) return Vector2.Lerp(start, land, t / FloaterLandAt);
            if (t < rimAt) return land;
            return Vector2.Lerp(land, end, (t - rimAt) / (1f - rimAt));
        }
    }
}
