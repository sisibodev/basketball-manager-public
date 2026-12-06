using Basketball.Sim.Game;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 코트 좌표 (1 유닛 = 1피트, 중앙이 원점, x = 코트 길이 방향). NBA 규격 94 × 50
    // "공격 좌표"는 오른쪽(+x) 골대를 공격하는 기준이고, 왼쪽을 공격하면 180도 돌린다 (공격수 기준 왼쪽 윙이 그대로 왼쪽)
    public static class CourtLayout
    {
        public const float Length = 94f;
        public const float Width = 50f;
        public const float HalfLength = Length / 2f;
        public const float HalfWidth = Width / 2f;
        public const float BasketX = 41.75f;         // 골대 중심 (베이스라인에서 5.25피트)
        public const float ThreeRadius = 23.75f;
        public const float CornerThreeY = 22f;
        public const float PaintLength = 19f;        // 베이스라인에서 자유투 라인까지
        public const float PaintWidth = 16f;
        public const float CircleRadius = 6f;        // 센터 서클·자유투 서클
        public const float RimRadius = 0.75f;

        // ── 코트 표시 (NBA 규칙 1 코트 그림). 거리는 모두 피트, 선 폭 2인치 ──
        public const float LineWidth = 2f / 12f;              // 안쪽 선 (실제 2인치)
        public const float BoundaryLineWidth = 0.25f;         // 사이드라인·베이스라인은 조금 굵게
        public const float BackboardFromBaseline = 4f;        // 백보드 면
        public const float RestrictedRadius = 4f;             // 노 차지 존 (골대 중심에서 선 안쪽 가장자리까지)
        public const int FtDashCount = 8;                     // 자유투 서클 레인 쪽 반원 점선 개수
        public const float FtDashFill = 0.55f;                // 점선 한 칸 중 칠한 비율

        // 레인 자리 표시 (베이스라인에서 거리). 7ft부터 중립 구역 블록 1ft, 그 뒤 3ft 자리 셋을 2인치 표시가 나눈다
        public const float NeutralZoneFromBaseline = 7f;
        public const float NeutralZoneLength = 1f;
        public const float NeutralZoneDepth = 8f / 12f;       // 레인 밖으로 8인치 (칠한 블록)
        public const float LaneSpaceLength = 3f;
        public const float LaneMarkDepth = 0.5f;              // 레인 자리 표시는 레인 밖으로 6인치
        public const float LaneSpace1FromBaseline = NeutralZoneFromBaseline + NeutralZoneLength + LaneSpaceLength / 2f;   // 9.5 (첫 자리 가운데)
        public const float LaneSpace2FromBaseline = LaneSpace1FromBaseline + LaneSpaceLength + LineWidth;                 // ≈ 12.67
        public const float LaneSpace3FromBaseline = LaneSpace2FromBaseline + LaneSpaceLength + LineWidth;                 // ≈ 15.83

        // 그 밖의 짧은 표시
        public const float SidelineHashFromBaseline = 28f;    // 사이드라인 28ft 표시, 코트 안으로 3ft
        public const float SidelineHashLength = 3f;
        public const float EndHashFromLane = 3f;              // 베이스라인 표시: 레인 선 밖 3ft, 코트 안으로 6인치
        public const float EndHashLength = 0.5f;
        public const float BoxOutHashFromBaseline = 13f;      // 레인 밖 13ft 표시: 레인 선에서 3ft, 길이 6인치
        public const float BoxOutHashLength = 0.5f;

        // 레인 자리(1~3번째) 가운데의 월드 x. side +1 = 오른쪽 골대
        public static float LaneSpaceX(int side, int index)
        {
            float from = index <= 1 ? LaneSpace1FromBaseline : index == 2 ? LaneSpace2FromBaseline : LaneSpace3FromBaseline;
            return (side >= 0 ? 1f : -1f) * (HalfLength - from);
        }

        // 공격 좌표의 구역 위치
        public static Vector2 ZoneAttack(CourtZone zone)
        {
            switch (zone)
            {
                case CourtZone.Rim: return new Vector2(39.5f, 0f);
                case CourtZone.Paint: return new Vector2(34f, 0f);
                case CourtZone.TopOfKey: return new Vector2(17f, 0f);
                case CourtZone.LeftWing: return new Vector2(25f, 16f);
                case CourtZone.RightWing: return new Vector2(25f, -16f);
                case CourtZone.LeftCorner: return new Vector2(43f, 22f);
                case CourtZone.RightCorner: return new Vector2(43f, -22f);
                case CourtZone.LeftElbow: return new Vector2(28f, 7f);
                case CourtZone.RightElbow: return new Vector2(28f, -7f);
                case CourtZone.LeftBaseline: return new Vector2(40f, 12f);
                case CourtZone.RightBaseline: return new Vector2(40f, -12f);
                case CourtZone.Backcourt: return new Vector2(-12f, 0f);
                default: return new Vector2(17f, 0f);
            }
        }

        public const float ThreeMargin = 2f;   // 3점 슛은 선에서 이만큼 바깥, 2점 점프슛은 이만큼 안쪽에서 쏜다

        // 코너 직선 구간이 시작되는 x (골대 쪽). 이보다 골대 쪽이면 3점 선은 y = ±22 직선
        public static float CornerStartX => BasketX - Mathf.Sqrt(ThreeRadius * ThreeRadius - CornerThreeY * CornerThreeY);

        // 공격 좌표의 슛 자리를 3점이면 선 바깥, 2점이면 선 안쪽으로 옮긴다
        public static Vector2 ShotAttack(Vector2 at, bool three)
        {
            var basket = new Vector2(BasketX, 0f);
            float sign = at.y < 0f ? -1f : 1f;
            if (at.x >= CornerStartX)
            {
                float y = three ? Mathf.Max(Mathf.Abs(at.y), CornerThreeY + ThreeMargin) : Mathf.Min(Mathf.Abs(at.y), CornerThreeY - ThreeMargin);
                return new Vector2(at.x, sign * y);
            }
            Vector2 off = at - basket;
            float d = off.magnitude;
            if (three && d < ThreeRadius + ThreeMargin) return basket + (d > 0.01f ? off / d : Vector2.left) * (ThreeRadius + ThreeMargin);
            if (!three && d > ThreeRadius - ThreeMargin) return basket + off / d * (ThreeRadius - ThreeMargin);
            return at;
        }

        public static Vector2 ShotWorld(Vector2 world, bool three, int direction) => ToWorld(ShotAttack(ToWorld(world, direction), three), direction);

        public const float DeepThreeExtra = 4f;   // 딥 쓰리: 평소 3점 자리보다 이만큼 더 바깥에서 쏜다
        private const float DeepThreeMaxY = 24f;

        // 딥 쓰리 자리 (월드). 코너는 줄 밖으로 물러설 곳이 없어 그대로 둔다
        public static Vector2 DeepThreeWorld(Vector2 world, int direction)
        {
            Vector2 at = ToWorld(world, direction);
            if (at.x >= CornerStartX) return world;
            var basket = new Vector2(BasketX, 0f);
            Vector2 off = at - basket;
            float d = off.magnitude;
            float deep = ThreeRadius + ThreeMargin + DeepThreeExtra;
            if (d >= deep || d < 0.01f) return world;
            Vector2 pushed = basket + off / d * deep;
            pushed.y = Mathf.Clamp(pushed.y, -DeepThreeMaxY, DeepThreeMaxY);
            return ToWorld(pushed, direction);
        }

        // 좌표 재생의 3점 슈터: 선수 원(반지름 약 1.65)이 선에 덮이지 않게 선 밖으로 민다. 코너는 사이드라인까지 3피트뿐이라 둘 사이 가운데
        public const float ThreeClearArc = 2.2f;
        public const float ThreeClearCornerY = 23.5f;

        public static Vector2 OutsideThree(Vector2 world, int direction)
        {
            Vector2 at = ToWorld(world, direction);
            float sign = at.y < 0f ? -1f : 1f;
            if (at.x >= CornerStartX)
            {
                if (Mathf.Abs(at.y) >= ThreeClearCornerY) return world;
                return ToWorld(new Vector2(at.x, sign * ThreeClearCornerY), direction);
            }
            var basket = new Vector2(BasketX, 0f);
            Vector2 off = at - basket;
            float d = off.magnitude, clear = ThreeRadius + ThreeClearArc;
            if (d >= clear || d < 0.01f) return world;
            Vector2 pushed = basket + off / d * clear;
            pushed.y = Mathf.Clamp(pushed.y, -ThreeClearCornerY, ThreeClearCornerY);
            return ToWorld(pushed, direction);
        }

        // 3점 선에서 바깥쪽으로 떨어진 거리 (안쪽이면 음수)
        public static float ThreeGap(Vector2 world, int direction)
        {
            Vector2 at = ToWorld(world, direction);
            return at.x >= CornerStartX ? Mathf.Abs(at.y) - CornerThreeY : (at - new Vector2(BasketX, 0f)).magnitude - ThreeRadius;
        }

        // 하프코트 공격 기본 위치 (슬롯 0~4 = PG~C)
        private static readonly Vector2[] OffenseSpots =
        {
            new Vector2(18f, 2f), new Vector2(25f, -16f), new Vector2(26f, 16f), new Vector2(33f, 9f), new Vector2(37f, -5f),
        };

        public const float TransitionShift = 32f;    // 공이 백코트에 있을 때 공격진이 이만큼 뒤에 있다
        public const float DefenderGap = 4f;         // 수비수는 맡은 선수보다 골대 쪽으로 이만큼

        // direction: +1 = 오른쪽 골대 공격, -1 = 왼쪽
        public static Vector2 ToWorld(Vector2 attack, int direction) => direction >= 0 ? attack : -attack;

        public static Vector2 Zone(CourtZone zone, int direction) => ToWorld(ZoneAttack(zone), direction);

        public static Vector2 OffenseSpot(int slot, int direction, bool transition)
        {
            Vector2 p = OffenseSpots[Mathf.Clamp(slot, 0, OffenseSpots.Length - 1)];
            if (transition) p.x -= TransitionShift;
            return ToWorld(p, direction);
        }

        // 수비수 위치: 맡은 공격수와 공격 골대 사이
        public static Vector2 DefenseSpot(Vector2 manWorld, int attackDirection)
        {
            Vector2 basket = Basket(attackDirection);
            Vector2 toBasket = basket - manWorld;
            return toBasket.magnitude <= DefenderGap ? manWorld : manWorld + toBasket.normalized * DefenderGap;
        }

        public static Vector2 Basket(int direction) => new Vector2(direction >= 0 ? BasketX : -BasketX, 0f);
    }
}
