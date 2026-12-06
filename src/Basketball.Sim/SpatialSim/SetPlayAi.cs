using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    public enum SetPlay
    {
        Motion,      // 자유롭게 움직인다 (지금까지의 방식)
        PickAndRoll, // 빅맨이 스크린을 걸고 나머지는 벌려 선다
        Isolation,   // 에이스에게 한쪽을 비워 준다
        PostUp,      // 빅맨이 포스트에 자리 잡고 나머지는 밖으로 벌린다
    }

    // 세트 플레이: 공격 시작 뒤 몇 초 동안 역할과 자리를 정해 주는 가벼운 대본. 끝나면 다시 상황 판단(OffBallAi)으로 돌아간다.
    // 어떤 플레이를 고를지는 팀 성향(픽앤롤·에이스·골밑)이 정한다
    internal static class SetPlayAi
    {
        public const int PlayCount = 4;

        // 스타가 아닌 선수들의 자리 (공격 팀 좌표, x는 Mirror로 뒤집는다). 순서대로 나눠 준다
        private static readonly int[,] IsolationSpots = { { -228, 20 }, { -190, 195 }, { 228, 20 }, { -60, 265 } };
        private static readonly int[,] PostUpSpots = { { 0, 265 }, { -190, 195 }, { -228, 20 }, { 190, 195 } };
        private static readonly int[,] PickAndRollSpots = { { -228, 20 }, { 228, 20 }, { -190, 195 } };
        private const int PostX = 88, PostY = 70;   // 페인트 선 바로 밖 (안이면 3초 때문에 쫓겨난다)

        // 공격 시작: 플레이와 스타를 정한다 (속공이면 대본 없이 뛴다)
        public static void Choose(SpatialWorld w)
        {
            Rng rng = w.G.Rng;
            SpatialStyle style = w.OffStyle;
            long[] weights = w.G.Weights;
            weights[0] = SpatialTuning.PlayMotionWeight;
            weights[1] = Clamp(SpatialTuning.PlayPickAndRollWeight + style.ScreenBp / SpatialTuning.PlayStyleDivisor);
            weights[2] = Clamp(SpatialTuning.PlayIsolationWeight + style.AceUsageBp / SpatialTuning.PlayStyleDivisor);
            weights[3] = Clamp(SpatialTuning.PlayPostUpWeight + style.RimTaste * 100 / SpatialTuning.PlayStyleDivisor);   // 기대 득점 가산 40 → 가중치 +4 (다른 둘과 같은 눈금)
            SetPlay play = w.Push ? SetPlay.Motion : (SetPlay)rng.PickWeighted(weights, PlayCount);

            w.Play = play;
            w.PlayTicks = play == SetPlay.Motion ? 0 : SpatialTuning.PlayTicks;
            w.Star = play == SetPlay.Isolation ? Ace(w) : play == SetPlay.PostUp ? BestInside(w) : w.Primary;
            if (play == SetPlay.Isolation || play == SetPlay.PostUp) w.Primary = w.Star;
            if (play == SetPlay.PickAndRoll)
            {
                // 스타·공 가진 선수가 아닌 빅맨이 스크린을 건다. 둘 다 안 되면 대본 없이 간다
                int first = w.Star == 4 ? 3 : 4, second = 7 - first;
                if (w.PositionRoles)
                {
                    // 판 32: 슬롯이 아니라 포지션으로 (센터 → 파워포워드 순서)
                    OffenseAi.Bigs(w, out int big, out int other);
                    first = w.Star == big ? other : big;
                    second = first == big ? other : big;
                }
                w.Screener = first != w.Handler ? first : second != w.Handler && second != w.Star ? second : -1;
                if (w.Screener < 0)
                {
                    play = SetPlay.Motion;
                    w.Play = play;
                    w.PlayTicks = 0;
                }
            }
            if (play == SetPlay.Isolation || play == SetPlay.PostUp) w.Screener = -1;
            w.Diag.CountPlay((int)play);
        }

        private static long Clamp(long v) => v < 1 ? 1 : v;

        private static int Ace(SpatialWorld w)
        {
            PlayerState[] court = w.Off.Court;
            int ace = 0;
            for (int i = 1; i < court.Length; i++)
            {
                if (court[i].RosterRank < court[ace].RosterRank) ace = i;
            }
            return ace;
        }

        private static int BestInside(SpatialWorld w)
        {
            PlayerState[] court = w.Off.Court;
            int best = 0;
            for (int i = 1; i < court.Length; i++)
            {
                if (court[i][RatingId.Inside] > court[best][RatingId.Inside]) best = i;
            }
            return best;
        }

        // 대본이 정한 이번 틱의 자리. 없으면 false (상황 판단으로)
        public static bool Spot(SpatialWorld w, int slot, out int x, out int y)
        {
            x = y = 0;
            if (w.PlayTicks <= 0 || slot == w.Handler) return false;
            int m = w.Mirror;
            switch (w.Play)
            {
                case SetPlay.PostUp:
                    if (slot == w.Star)
                    {
                        x = PostX * m;
                        y = PostY;
                        return true;
                    }
                    return Assign(w, slot, PostUpSpots, out x, out y);
                case SetPlay.Isolation:
                    if (slot == w.Star) return false;   // 스타는 공을 받아 알아서 한다
                    return Assign(w, slot, IsolationSpots, out x, out y);
                case SetPlay.PickAndRoll:
                    if (slot == w.Screener || slot == w.Star) return false;   // 스크리너는 스크린 대본대로, 스타는 공을 받으러
                    return Assign(w, slot, PickAndRollSpots, out x, out y);
                default:
                    return false;
            }
        }

        // 스타·스크리너·공 가진 선수를 뺀 나머지에게 자리를 순서대로 나눠 준다
        private static bool Assign(SpatialWorld w, int slot, int[,] spots, out int x, out int y)
        {
            int index = 0;
            for (int i = 0; i < slot; i++)
            {
                if (i != w.Handler && i != w.Star && !(w.Play == SetPlay.PickAndRoll && i == w.Screener)) index++;
            }
            if (index >= spots.GetLength(0))
            {
                x = y = 0;
                return false;
            }
            x = spots[index, 0] * w.Mirror;
            y = spots[index, 1];
            return true;
        }

        // 스타에게 주는 패스 가산: 아이솔레이션은 어디서나, 포스트업은 포스트에 자리 잡았을 때
        public static int EntryBonus(SpatialWorld w, int slot, int x, int y)
        {
            if (w.PlayTicks <= 0 || slot != w.Star) return 0;
            if (w.Play == SetPlay.Isolation) return SpatialTuning.PlayEntryBonus;
            if (w.Play == SetPlay.PostUp && Court.ToRim(x, y) <= SpatialTuning.PostEntryRimDist) return SpatialTuning.PlayEntryBonus;
            return 0;
        }
    }
}
