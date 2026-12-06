namespace Basketball.Sim.SpatialSim
{
    // 규칙 판 16: 패스를 고르는 판단. 긴 패스는 공이 오래 떠 있어 길목의 수비가 다가설 수 있다고 보고 길목을 넓게 살피고, 길이만큼 꺼린다.
    // 실제 가로채기는 이것과 상관없이 길목에 선 수비와의 거리로만 정한다 (SpatialPossession.TryIntercept)
    internal static class SpatialPassRisk
    {
        // 짧은 패스(PassRiskFreeDist까지)는 그대로, 그 뒤 길이만큼 (0.1ft)
        private static int Over(int length) => length > SpatialTuning.PassRiskFreeDist ? length - SpatialTuning.PassRiskFreeDist : 0;

        // 패스 길목을 살피는 폭에 더하는 만큼 (0.1ft)
        public static int ExtraRadius(int length)
        {
            int extra = Over(length) / SpatialTuning.PassRiskRadiusDivisor;
            return extra > SpatialTuning.PassRiskRadiusMax ? SpatialTuning.PassRiskRadiusMax : extra;
        }

        // 패스를 고를 때 길이만큼 깎는 점수 (기대 득점 × 1000)
        public static int ChoiceCost(int length) => Over(length) * SpatialTuning.PassRiskChoicePerFoot / 10;
    }
}
