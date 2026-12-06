using Basketball.Sim.Game;

namespace Basketball.Sim.SpatialSim
{
    // 코트 좌표 계산. 단위는 0.1ft 정수이고, 공격 팀이 노리는 골대가 원점이다 (y는 골대에서 멀어지는 쪽, 하프라인 y=417).
    // 공격권이 바뀌면 좌표계를 뒤집는다 (SpatialWorld.FlipTo). 부동소수를 쓰지 않아 플랫폼이 달라도 결과가 같다
    internal static class Court
    {
        public const int HoopGap = 835;     // 두 골대 사이
        public const int HalfY = 417;       // 하프라인
        public const int BaselineY = -52;   // 공격 쪽 엔드라인
        public const int FarBaselineY = HoopGap + 52;
        public const int SideX = 250;
        public const int ThreeArc = 237;
        public const int CornerThreeX = 220;
        public const int CornerMaxY = 90;   // 이 아래는 코너 3점선(직선)
        public const int RimRange = 60;     // 이 안은 골밑 슛
        public const int PaintHalfWidth = 80;  // 페인트는 폭 16ft
        public const int PaintTopY = 137;      // 자유투 라인
        public const int NoChargeRadius = 40;  // 노 차지 존: 골대 중심 4ft 반원
        private const int PaintExitMargin = 15;

        public static bool InPaint(int x, int y) => x >= -PaintHalfWidth && x <= PaintHalfWidth && y >= BaselineY && y <= PaintTopY;

        // 골대 앞쪽 반원만 해당한다 (골대 뒤는 아니다)
        public static bool InNoChargeZone(int x, int y) => y >= 0 && ToRim(x, y) <= NoChargeRadius;

        public static bool InBounds(int x, int y) => x >= -SideX && x <= SideX && y >= BaselineY && y <= FarBaselineY;

        // 페인트 밖으로 나가는 가장 가까운 자리
        public static void LeavePaintSpot(int x, int y, out int spotX, out int spotY)
        {
            int toSide = PaintHalfWidth - (x < 0 ? -x : x);
            int toTop = PaintTopY - y;
            if (toSide <= toTop)
            {
                int outside = PaintHalfWidth + PaintExitMargin;
                spotX = x < 0 ? -outside : outside;
                spotY = y;
                return;
            }
            spotX = x;
            spotY = PaintTopY + PaintExitMargin;
        }

        // 정수 제곱근 (내림). 2026-11-10까지는 나눗셈 뉴턴법이었다: 그 값과 모든 입력에서 같다 (CourtIsqrtTests·SpatialGoldenTests).
        // 하드웨어 제곱근으로 어림한 뒤 정수로 한 칸 고쳐서, 부동소수 결과가 플랫폼마다 조금 달라도 답은 같다.
        // 2048² 넘는 값은 옛 뉴턴법이 시작값 2048을 그대로 돌려줬으므로 똑같이 2048 (코트 안 거리는 그만큼 크지 않다)
        public const int IsqrtCap = 2048;

        public static int Isqrt(int v)
        {
            if (v <= 0) return 0;
            if (v > IsqrtCap * IsqrtCap) return IsqrtCap;
            int r = (int)System.Math.Sqrt(v);
            if (r * r > v) r--;
            else if ((r + 1) * (r + 1) <= v) r++;
            return r;
        }

        public static int DistSq(int ax, int ay, int bx, int by)
        {
            int dx = ax - bx, dy = ay - by;
            return dx * dx + dy * dy;
        }

        public static int Dist(int ax, int ay, int bx, int by) => Isqrt(DistSq(ax, ay, bx, by));

        public static int ToRim(int x, int y) => Isqrt(x * x + y * y);

        // 점 p에서 선분 a-b까지의 거리 (패스 길목 판단)
        public static int ToSegment(int ax, int ay, int bx, int by, int px, int py) => Isqrt(ToSegmentSq(ax, ay, bx, by, px, py));

        // 그 거리의 제곱 (반지름 안인지만 볼 때: Isqrt(v) < r ⇔ v < r²라 제곱근을 구하지 않아도 답이 같다)
        public static int ToSegmentSq(int ax, int ay, int bx, int by, int px, int py)
        {
            long dx = bx - ax, dy = by - ay;
            long len = dx * dx + dy * dy;
            if (len == 0) return DistSq(ax, ay, px, py);
            long t = (px - ax) * dx + (py - ay) * dy;
            if (t <= 0) return DistSq(ax, ay, px, py);
            if (t >= len) return DistSq(bx, by, px, py);
            return DistSq((int)(ax + dx * t / len), (int)(ay + dy * t / len), px, py);
        }

        public static ShotKind KindAt(int x, int y) => KindAt(x, y, ToRim(x, y));

        public const int RestrictedArea = 40;   // 규칙 판 30: 노 차지 존 반원 (4ft). 이 안만 골밑 슛

        // rim = ToRim(x, y)를 이미 구했으면 그 값으로 (같은 거리를 다시 재지 않는다)
        public static ShotKind KindAt(int x, int y, int rim) => KindAt(x, y, rim, RimRange);

        // rimRange: 골밑 슛 거리 (규칙 판 30부터 RestrictedArea, 그 전 RimRange)
        public static ShotKind KindAt(int x, int y, int rim, int rimRange)
        {
            if (rim <= rimRange) return ShotKind.Rim;
            if (y <= CornerMaxY) return x >= CornerThreeX || x <= -CornerThreeX ? ShotKind.Three : ShotKind.Mid;
            return rim >= ThreeArc ? ShotKind.Three : ShotKind.Mid;
        }

        // 좌표 → 기존 화면이 읽는 대략적 구역
        public static CourtZone ZoneAt(int x, int y) => y > HalfY ? CourtZone.Backcourt : ZoneAt(x, y, ToRim(x, y));

        public static CourtZone ZoneAt(int x, int y, int rim) => ZoneAt(x, y, rim, RimRange);

        public static CourtZone ZoneAt(int x, int y, int rim, int rimRange)
        {
            if (y > HalfY) return CourtZone.Backcourt;
            int d = rim;
            if (d <= rimRange) return CourtZone.Rim;
            bool left = x < 0;
            if (KindAt(x, y, d) == ShotKind.Three)
            {
                if (y <= CornerMaxY) return left ? CourtZone.LeftCorner : CourtZone.RightCorner;
                int ax = x < 0 ? -x : x;
                if (ax * 2 < y) return CourtZone.TopOfKey;
                return left ? CourtZone.LeftWing : CourtZone.RightWing;
            }
            if (d <= 130 && x > -80 && x < 80) return CourtZone.Paint;
            if (y <= 80) return left ? CourtZone.LeftBaseline : CourtZone.RightBaseline;
            return left ? CourtZone.LeftElbow : CourtZone.RightElbow;
        }
    }
}
