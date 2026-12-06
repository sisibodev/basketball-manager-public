using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Seasons;

namespace Basketball.Unity.PlayerMode
{
    // 커리어 하이 경기 기록장: 부문별 지금 하이 경기(자세한 기록 + 다시 볼 경기)와 "새로 쓴 기록" 이력.
    // 저장 용량을 아끼려고 경기 보관은 부문별 지금 하이 경기만 (같은 경기는 한 번만), 이력은 최근 MaxLog개만 남긴다
    public static class CareerHighBook
    {
        public const int Kinds = 6;
        public const int MaxLog = 60;

        // 방금 경기에서 커리어 하이를 새로 쓴 부문들 (kind, 종전 기록, 새 기록)
        public static void Note(PlayerCareerSession p, GameResult r, PlayerLine line, IReadOnlyList<(int kind, int previous, int value)> set)
        {
            if (p == null || r == null || line == null || set == null || set.Count == 0) return;
            PlayerSaveData d = p.Data;
            d.CareerHighDetails = Sized(d.CareerHighDetails);
            d.CareerHighKept ??= new List<KeptGame>();
            d.CareerHighLog ??= new List<CareerHighEntry>();

            KeptGame kept = KeptGames.Describe(p, r);
            foreach ((int kind, int previous, int value) in set)
            {
                if (kind < 0 || kind >= Kinds) continue;
                d.CareerHighDetails[kind] = Entry(p, r, line, kind, previous, value, kept.Id);
                d.CareerHighLog.Add(Entry(p, r, line, kind, previous, value, ""));   // 이력은 경기 보관을 가리키지 않는다
            }
            if (d.CareerHighKept.All(g => g == null || g.Id != kept.Id)) d.CareerHighKept.Add(kept);
            Prune(d);
        }

        // 부문별 지금 하이 경기 (없으면 null: 예전 세이브 · 아직 기록 없음)
        public static CareerHighEntry DetailOf(PlayerSaveData d, int kind) =>
            d?.CareerHighDetails != null && kind >= 0 && kind < d.CareerHighDetails.Length ? d.CareerHighDetails[kind] : null;

        // 그 하이 경기의 보관 (없으면 null)
        public static KeptGame KeptOf(PlayerSaveData d, CareerHighEntry e)
        {
            if (d?.CareerHighKept == null || e == null || string.IsNullOrEmpty(e.GameId)) return null;
            return d.CareerHighKept.FirstOrDefault(g => g != null && g.Id == e.GameId && g.Game != null);
        }

        // "새로 쓴 기록": 최근 것이 앞
        public static IReadOnlyList<CareerHighEntry> Recent(PlayerSaveData d) =>
            d?.CareerHighLog == null ? (IReadOnlyList<CareerHighEntry>)Array.Empty<CareerHighEntry>() : d.CareerHighLog.Where(e => e != null).Reverse().ToList();

        private static CareerHighEntry Entry(PlayerCareerSession p, GameResult r, PlayerLine line, int kind, int previous, int value, string gameId)
        {
            bool home = r.Home.Lines.Contains(line);
            TeamBox rival = home ? r.Away : r.Home;
            int mine = home ? r.HomeScore : r.AwayScore, theirs = home ? r.AwayScore : r.HomeScore;
            return new CareerHighEntry
            {
                Kind = kind, Value = value, Previous = previous, Year = p.Year, Day = p.Season.Day,
                Stage = p.Season.Phase == SeasonPhase.RegularSeason ? "정규 시즌" : "플레이오프",
                Home = home, Won = mine > theirs, MyScore = mine, TheirScore = theirs,
                OpponentAbbr = rival.Team.Identity.Abbr ?? "", OpponentName = rival.Team.Identity.KoreanName ?? "",
                Box = BoxOf(line), GameId = gameId,
            };
        }

        private static int[] BoxOf(PlayerLine l) =>
            new[] { l.Points, l.Reb, l.Ast, l.Stl, l.Blk, l.Fgm, l.Fga, l.Tpm, l.Tpa, l.Ftm, l.Fta, l.PlusMinus };

        // 칸 수를 맞춘다 (예전 세이브는 빈 배열). 이미 있는 칸은 그대로 옮긴다
        private static CareerHighEntry[] Sized(CareerHighEntry[] old)
        {
            if (old != null && old.Length == Kinds) return old;
            var sized = new CareerHighEntry[Kinds];
            if (old != null) Array.Copy(old, sized, Math.Min(old.Length, Kinds));
            return sized;
        }

        // 지금 하이가 가리키지 않는 보관 경기는 지우고, 이력은 최근 MaxLog개만
        private static void Prune(PlayerSaveData d)
        {
            var used = new HashSet<string>(d.CareerHighDetails.Where(e => e != null && !string.IsNullOrEmpty(e.GameId)).Select(e => e.GameId));
            d.CareerHighKept.RemoveAll(g => g == null || !used.Contains(g.Id));
            int extra = d.CareerHighLog.Count - MaxLog;
            if (extra > 0) d.CareerHighLog.RemoveRange(0, extra);
        }
    }
}
