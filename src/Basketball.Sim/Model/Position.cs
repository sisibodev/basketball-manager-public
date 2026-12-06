using System;

namespace Basketball.Sim.Model
{
    // 순서가 코트 슬롯 인덱스(0=PG ... 4=C)와 같다
    public enum Position
    {
        PG,
        SG,
        SF,
        PF,
        C,
    }

    public static class Positions
    {
        public const int Count = 5;

        public static readonly Position[] All = { Position.PG, Position.SG, Position.SF, Position.PF, Position.C };

        public static bool TryParse(string text, out Position position)
        {
            switch (text)
            {
                case "PG": position = Position.PG; return true;
                case "SG": position = Position.SG; return true;
                case "SF": position = Position.SF; return true;
                case "PF": position = Position.PF; return true;
                case "C": position = Position.C; return true;
                default: position = default; return false;
            }
        }

        // 포지션 간 거리. 0 = 같음, 1 = 인접(SG↔SF 등)
        public static int Distance(Position a, Position b) => Math.Abs((int)a - (int)b);
    }
}
