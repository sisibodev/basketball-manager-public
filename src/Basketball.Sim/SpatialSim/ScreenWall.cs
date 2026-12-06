namespace Basketball.Sim.SpatialSim
{
    // "스크린!" 글자를 띄울 만한 스크린인가 (연출 기록용 판정만. 수비를 묶는 효과·난수·판단에는 쓰지 않는다)
    internal static class ScreenWall
    {
        public const int BehindSlack = 10;   // 수비수보다 이만큼(1ft)까지 뒤에 서도 길목으로 본다 (몸이 겹친 자리)

        // 스크리너가 수비수와 그 수비수가 쫓아갈 곳 사이 길목에 섰나: 수비수 → 목표 방향으로 수비수보다 뒤(반대쪽)에 있거나
        // 목표를 지나쳐 있으면 수비 길을 막지 못한다
        public static bool Blocks(int screenerX, int screenerY, int defX, int defY, int targetX, int targetY)
        {
            long vx = targetX - defX, vy = targetY - defY;
            long sx = screenerX - defX, sy = screenerY - defY;
            long lenSq = vx * vx + vy * vy;
            if (lenSq == 0) return false;
            long dot = sx * vx + sy * vy;
            long len = Court.Isqrt((int)System.Math.Min(lenSq, int.MaxValue));
            return dot >= -BehindSlack * len && dot <= lenSq;
        }
    }
}
