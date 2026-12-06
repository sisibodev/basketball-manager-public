using Basketball.Sim.Game;

namespace Basketball.Sim.Core
{
    // FNV-1a 64비트. 같은 시드 = 같은 결과를 한 숫자로 비교하기 위한 해시 (TeamDefence.Sim.Core.SimHash와 같은 용도)
    public static class SimHash
    {
        private const ulong Offset = 14695981039346656037UL;
        private const ulong Prime = 1099511628211UL;

        public static ulong Of(GameResult result)
        {
            ulong h = Offset;
            h = Mix(h, (long)result.Seed);
            h = Mix(h, result.Periods);
            h = MixBox(h, result.Home);
            h = MixBox(h, result.Away);
            foreach (GameEvent e in result.Events)
            {
                h = Mix(h, e.TimeDs);
                h = Mix(h, e.Period);
                h = Mix(h, (int)e.Type);
                h = Mix(h, e.Team);
                h = Mix(h, e.PlayerId);
                h = Mix(h, e.OtherId);
                h = Mix(h, (int)e.Zone);
                h = Mix(h, (int)e.ZoneTo);
                h = Mix(h, (int)e.Shot);
                h = Mix(h, e.Made ? 1 : 0);
                h = Mix(h, e.Offensive ? 1 : 0);
                h = Mix(h, e.Card.HasValue ? (int)e.Card.Value + 1 : 0);
                h = Mix(h, e.IsLive ? 1 : 0);
                h = Mix(h, (int)e.Style);
                if (e.TeamShot) h = Mix(h, 1);   // 판 33 전 경기의 해시는 그대로
            }
            foreach (InjuryReport injury in result.Injuries)
            {
                h = Mix(h, injury.PlayerId);
                h = Mix(h, injury.GamesOut);
            }
            return h;
        }

        private static ulong MixBox(ulong h, TeamBox box)
        {
            h = Mix(h, box.Possessions);
            foreach (int p in box.PeriodPoints) h = Mix(h, p);
            if (box.TeamFga != 0 || box.TeamTpa != 0)
            {
                h = Mix(h, box.TeamFga);   // 판 33 전 경기의 해시는 그대로
                h = Mix(h, box.TeamTpa);
            }
            foreach (PlayerLine l in box.Lines)
            {
                h = Mix(h, l.Player.Id);
                h = Mix(h, l.TimeDs);
                h = Mix(h, l.Fgm);
                h = Mix(h, l.Fga);
                h = Mix(h, l.Tpm);
                h = Mix(h, l.Tpa);
                h = Mix(h, l.Ftm);
                h = Mix(h, l.Fta);
                h = Mix(h, l.Orb);
                h = Mix(h, l.Drb);
                h = Mix(h, l.Ast);
                h = Mix(h, l.Stl);
                h = Mix(h, l.Blk);
                h = Mix(h, l.Tov);
                h = Mix(h, l.Pf);
                h = Mix(h, l.PlusMinus);
            }
            return h;
        }

        private static ulong Mix(ulong h, long value)
        {
            ulong v = (ulong)value;
            for (int i = 0; i < 8; i++)
            {
                h ^= (v >> (i * 8)) & 0xFF;
                h *= Prime;
            }
            return h;
        }
    }
}
