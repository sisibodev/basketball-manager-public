using UnityEngine;

namespace Basketball.Unity.SpatialTrial
{
    // 공을 몰 때 공이 있는 자리 (본 경기의 HoldOffset과 같은 거리). 옆으로 움직이는 쪽 손에 공이 있고,
    // 반대쪽으로 꺾으면 프레임 앞부분에서 공이 몸 앞을 가로질러 넘어간다 (크로스오버)
    internal static class SpatialDribble
    {
        public const float HoldForward = 1.1f;      // 골대 쪽으로
        public const float HoldSide = 0.7f;         // 옆으로
        public const float BounceGrow = 0.25f;      // 본 경기와 같다: 공이 튀며 손에서 멀어졌다 가까워진다
        public const float SideSwitchShare = 0.3f;  // 크로스오버가 걸리는 프레임 비율
        public const float LateralFeetPerFrame = 3f;    // 한 프레임(0.5초)에 옆으로 이만큼 크게 움직여야 손을 바꾼다 (잔걸음에는 안 바꾼다)
        public const float FeintLateralFeet = 0.5f;     // 페이크 돌파 중에는 작은 옆 걸음에도 그쪽 손으로 (치고 → 반대로 꺾기)

        // 이번 프레임의 손: 옆 움직임이 크면 그쪽, 아니면 지난 프레임 그대로. 처음이면 공격 방향 기준 오른손
        public static int SideOf(float lateralFeet, int previous, int direction, bool feinting = false)
        {
            float needed = feinting ? FeintLateralFeet : LateralFeetPerFrame;
            if (lateralFeet >= needed) return 1;
            if (lateralFeet <= -needed) return -1;
            return previous != 0 ? previous : -direction;
        }

        // 선수 중심에서 공까지 (코트 좌표, 피트): 진행 방향(forward, 단위 벡터) 앞 1.1ft, 그 옆 0.7ft. sideFrom → sideTo로 바뀌면 앞부분에서 넘어간다.
        // 골대 쪽으로 갈 때(forward = (direction, 0)) 옆 방향은 코트 +y다 (서 있을 때와 같다)
        public static Vector2 Offset(Vector2 forward, int direction, int sideFrom, int sideTo, float t, float phase)
        {
            float side = t < SideSwitchShare ? Mathf.Lerp(sideFrom, sideTo, t / SideSwitchShare) : sideTo;
            float bounce = 1f + BounceGrow * Mathf.Sin(phase);
            Vector2 lateral = new Vector2(-forward.y, forward.x) * direction;
            return (forward * HoldForward + lateral * (side * HoldSide)) * bounce;
        }
    }
}
