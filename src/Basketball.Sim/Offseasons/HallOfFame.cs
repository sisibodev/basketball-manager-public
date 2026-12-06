using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Data;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Offseasons
{
    // 선수의 커리어 최고 기록 (명예의 전당 판단용)
    public sealed class CareerPeak
    {
        public int PlayerId { get; set; }
        public int PeakOvr { get; set; }     // 최고 화면 종합
        public int Mvps { get; set; }
        public int FirstSeason { get; set; }
        public string LastTeam { get; set; } = "";
        // 등번호 명성 (2026-11-15): 선호 등번호(없으면 선수 Id로 정한 번호), 우승·파이널 MVP·그 밖의 수상·올스타(팩 시작값)
        public int? Jersey { get; set; }
        public int Titles { get; set; }
        public int FinalsMvps { get; set; }
        public int Awards { get; set; }
        public int AllStars { get; set; }
        public SkillId[] BestSkills { get; set; } = Array.Empty<SkillId>();   // 전성기 스킬 (가장 많았던 때. 환생할 때 물려준다)
    }

    // 명예의 전당 한 줄: 은퇴한 선수의 이름·주특기·스킬 (환생할 때 그대로 쓴다)
    public sealed class HallEntry
    {
        public int PlayerId { get; set; }
        public string FirstName { get; set; } = "";
        public string LastName { get; set; } = "";
        public string KoreanName => KoreanNames.Of(FirstName.Length == 0 ? LastName : FirstName + " " + LastName);
        public Position Primary { get; set; }
        public Position? Secondary { get; set; }
        public int HeightCm { get; set; }
        public int PeakOvr { get; set; }
        public int Mvps { get; set; }
        public int Seasons { get; set; }
        public int RetiredSeason { get; set; }
        public string LastTeam { get; set; } = "";
        public RatingId[] Strengths { get; set; } = Array.Empty<RatingId>();   // 주특기 (높은 능력치 3개)
        public SkillId[] Skills { get; set; } = Array.Empty<SkillId>();
        public bool Reborn { get; set; }     // 이미 신인으로 돌아왔다 (한 번만)
        public bool Legend { get; set; }     // 팩의 구단 전설 (실제 리그만. PlayerId는 음수, RetiredSeason 0, LastTeam = 구단 한글 이름)
        // 환생 뒤 (2026-11-16): 돌아온 신인의 선수 Id (-1 = 모름: 환생 전이거나 이 칸이 생기기 전 세이브)와
        // 그 신인이 다시 은퇴한 시즌 (0 = 아직 뛴다). 명예의 전당 화면의 "환생 · 지금 있는 팀" 열에 쓴다. 시뮬 결과는 바꾸지 않는다
        public int RebornPlayerId { get; set; } = -1;
        public int ReRetiredSeason { get; set; }
        public bool RebornActive => Reborn && ReRetiredSeason == 0;
        // 올스타 선정 횟수 (2026-11-16, 은퇴할 때 CareerPeak.AllStars를 옮긴다). 이 칸이 생기기 전 세이브 · 구단 전설은 0
        public int AllStars { get; set; }
    }

    // 명예의 전당과 환생 규칙
    public static class HallOfFame
    {
        public const int MinPeakOvr = 92;          // 최고 화면 종합이 이 이상이거나 MVP를 받고 은퇴하면 오른다
        public const int RebirthChanceBp = 1500;   // 오프시즌마다 후보가 있으면 15%
        public const int RebirthAge = 19;
        public const int RebirthPotential = 95;    // 잠재력 최소 (옛 척도)
        private const int RebirthQualityAdjust = 3;   // 상위 신인과 같은 보정

        public static bool Qualifies(int peakOvr, int mvps) => peakOvr >= MinPeakOvr || mvps > 0;

        // 시즌이 끝났을 때: 모든 선수의 최고 종합·소속 팀, MVP 수상을 기록한다
        public static void RecordSeason(League league, Season season)
        {
            foreach (Team team in league.Teams)
            {
                foreach (Player p in team.Roster) Track(league, p).LastTeam = team.Identity.KoreanName;
            }
            foreach (Player p in league.FreeAgents) Track(league, p);
            foreach (var award in SeasonAwards.Regular(season))
            {
                Player? winner = award.Winner?.Player;
                if (winner == null) continue;
                if (award.Kind == AwardKind.Mvp) Track(league, winner).Mvps++;
                else Track(league, winner).Awards++;
            }
            // 올스타 선정 1회 (이번 시즌에 올스타전이 열렸을 때만)
            if (season.AllStars != null)
            {
                foreach (AllStarPick pick in season.AllStars.All) Track(league, league.FindPlayer(pick.Player.Id) ?? pick.Player).AllStars++;
            }
            RecordPlayoffs(league, season);
        }

        // 우승 팀 로스터 전원에게 우승 1회, 파이널 MVP에게 1회 (플레이오프를 마친 시즌만)
        private static void RecordPlayoffs(League league, Season season)
        {
            if (season.ChampionId is not int champion) return;
            Team? team = league.Teams.FirstOrDefault(t => t.Id == champion);
            if (team != null)
            {
                foreach (Player p in team.Roster) Track(league, p).Titles++;
            }
            Player? finalsMvp = SeasonAwards.PlayoffMvp(season)?.Winner?.Player;
            if (finalsMvp != null) Track(league, finalsMvp).FinalsMvps++;
        }

        private static CareerPeak Track(League league, Player p)
        {
            if (!league.Careers.TryGetValue(p.Id, out CareerPeak? c))
            {
                c = new CareerPeak { PlayerId = p.Id, FirstSeason = league.SeasonNumber };
                league.Careers[p.Id] = c;
            }
            c.PeakOvr = Math.Max(c.PeakOvr, p.RulesOvr);
            if (p.Skills.Count > c.BestSkills.Length) c.BestSkills = p.Skills.ToArray();
            return c;
        }

        // 은퇴: 자격이 되면 명예의 전당에 올리고, 커리어 기록은 지운다. 은퇴 소식에 쓸 커리어 요약을 돌려준다
        public static RetiredPlayer Retire(League league, Player p)
        {
            CareerPeak c = Track(league, p);
            league.Careers.Remove(p.Id);
            league.FormerNames[p.Id] = p.Name;
            // 환생 신인이 다시 은퇴: 원래 줄에 그 시즌을 남기고 새 줄은 만들지 않는다 (사용자 2026-11-16: 명예의 전당에 한 줄로)
            HallEntry? first = p.Reborn ? EntryOf(league, p) : null;
            if (first != null) first.ReRetiredSeason = league.SeasonNumber;
            bool hall = Qualifies(c.PeakOvr, c.Mvps);
            var retired = new RetiredPlayer
            {
                PlayerId = p.Id, Name = p.Name, Position = p.Primary, Age = p.Age, LastTeam = c.LastTeam,
                Seasons = league.SeasonNumber - c.FirstSeason + 1, PeakOvr = Ovr.ShownFromRules(c.PeakOvr), FinalOvr = Ovr.ShownFromRules(p.RulesOvr), Mvps = c.Mvps, HallOfFame = hall,
            };
            if (!hall || first != null) return retired;
            league.HallOfFame.Add(new HallEntry
            {
                PlayerId = p.Id,
                FirstName = p.FirstName,
                LastName = p.LastName,
                Primary = p.Primary,
                Secondary = p.Secondary,
                HeightCm = p.HeightCm,
                PeakOvr = c.PeakOvr,
                Mvps = c.Mvps,
                Seasons = league.SeasonNumber - c.FirstSeason + 1,
                RetiredSeason = league.SeasonNumber,
                LastTeam = c.LastTeam,
                Strengths = OffseasonReport.Strengths(p),
                Skills = c.BestSkills,
                AllStars = c.AllStars,
            });
            return retired;
        }

        // 드래프트 전: 후보가 있으면 15% 확률로 한 명이 19세 신인으로 돌아와 신인 명단 맨 앞에 든다 (명단 수는 그대로). 없으면 null.
        // pity (규칙 판 17): 확률이 지난 환생 뒤 오프시즌 수(이번 포함) × 3%. 후보가 없어도 오프시즌은 센다
        public static Player? TryRebirth(League league, List<Player> prospects, Rng rng, bool pity = false)
        {
            int chanceBp = RebirthChanceBp;
            if (pity)
            {
                league.SeasonsSinceRebirth++;
                chanceBp = PityChanceBp(league.SeasonsSinceRebirth);
            }
            // 구단 전설은 규칙 판 17(pity)부터만 후보다: 옛 규칙 시즌의 결과는 그대로
            List<HallEntry> candidates = league.HallOfFame.Where(e => !e.Reborn && (pity || !e.Legend)).ToList();
            if (candidates.Count == 0 || prospects.Count == 0 || !rng.Chance(chanceBp)) return null;
            HallEntry entry = candidates[rng.NextInt(candidates.Count)];
            Player reborn = Rookie(entry, rng, league.AllocatePlayerId());
            entry.Reborn = true;
            entry.RebornPlayerId = reborn.Id;
            if (pity) league.SeasonsSinceRebirth = 0;
            prospects.RemoveAt(prospects.Count - 1);
            prospects.Insert(0, reborn);
            return reborn;
        }

        // 팩의 구단 전설을 명예의 전당에 전설로 올린다 (한 번만. 전설이 없는 팩·이미 올린 리그는 그대로). 올렸으면 true.
        // PlayerId는 -1, -2, … (선수 Id는 0 이상이라 겹치지 않는다). 난수를 쓰지 않아 경기·시즌 결과는 바뀌지 않고, 다음 오프시즌 환생 후보만 늘어난다
        public static bool SeedLegends(League league, DataPack pack)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (pack == null) throw new ArgumentNullException(nameof(pack));
            if (league.LegendsSeeded || pack.Legends.Count == 0) return false;
            for (int i = 0; i < pack.Legends.Count; i++)
            {
                LegendSpec l = pack.Legends[i];
                league.HallOfFame.Add(new HallEntry
                {
                    PlayerId = LegendId(i),
                    FirstName = l.FirstName,
                    LastName = l.LastName,
                    Primary = l.Primary,
                    Secondary = l.Secondary,
                    HeightCm = l.HeightCm,
                    PeakOvr = RulesPeakFromShown(l.ShownPeak),
                    Mvps = l.Mvps,
                    Seasons = l.Seasons,
                    RetiredSeason = 0,
                    LastTeam = TeamName(league, pack, l.TeamAbbr),
                    Strengths = l.Strengths.ToArray(),
                    Skills = l.Skills.ToArray(),
                    Legend = true,
                });
            }
            league.LegendsSeeded = true;
            return true;
        }

        public static int LegendId(int index) => -(index + 1);

        // 화면 종합 → 그 화면 값이 되는 가장 낮은 규칙 척도 값 (HallEntry.PeakOvr는 규칙 척도)
        public static int RulesPeakFromShown(int shown)
        {
            for (int r = 0; r <= RatingIds.Max; r++)
            {
                if (Ovr.ShownFromRules(r) >= shown) return r;
            }
            return RatingIds.Max;
        }

        private static string TeamName(League league, DataPack pack, string abbr)
        {
            Team? team = league.Teams.FirstOrDefault(t => t.Identity.Abbr == abbr);
            if (team != null) return team.Identity.KoreanName;
            return pack.Teams.FirstOrDefault(t => t.Abbr == abbr)?.KoreanName ?? abbr;
        }

        public const int RebirthPityStepBp = 300;   // 규칙 판 17: 지난 환생 뒤 오프시즌마다 3%씩 (100%까지)

        // ── 규칙 판 26: 황금 세대 (한 번에 여러 명) ──

        public const int GoldenBaseBp = 1500;      // 환생 뒤 첫 오프시즌 15%
        public const int GoldenStepBp = 300;       // 환생 없이 지날 때마다 3%씩 더
        private static readonly int[] GoldenCountUpTo = { 40, 70, 90, 100 };   // 2명 40%, 3명 30%, 4명 20%, 5명 10% (누적 %)
        private const int GoldenMinCount = 2;

        // 지난 환생 뒤 offseasons번째(이번 포함) 오프시즌의 황금 세대 확률
        public static int GoldenChanceBp(int offseasons) =>
            (int)Math.Min(Bp.Scale, GoldenBaseBp + (long)Math.Max(0, offseasons - 1) * GoldenStepBp);

        // roll (0~99) → 함께 돌아오는 수
        public static int GoldenCount(int roll)
        {
            for (int i = 0; i < GoldenCountUpTo.Length; i++)
            {
                if (roll < GoldenCountUpTo[i]) return GoldenMinCount + i;
            }
            return GoldenMinCount + GoldenCountUpTo.Length - 1;
        }

        // 드래프트 전: 확률이 맞으면 후보 2~5명이 함께 19세 신인으로 돌아와 신인 명단 맨 앞에 든다 (명단 수는 그대로, 끝의 신인이 빠진다).
        // 후보·명단이 모자라면 있는 만큼. 환생하면 카운터를 0으로, 아니면 1 늘린다 (후보가 없어도 센다). 돌아온 신인들을 돌려준다
        public static List<Player> TryGoldenGeneration(League league, List<Player> prospects, Rng rng)
        {
            league.SeasonsSinceRebirth++;
            var reborn = new List<Player>();
            List<HallEntry> candidates = league.HallOfFame.Where(e => !e.Reborn).ToList();
            if (candidates.Count == 0 || prospects.Count == 0 || !rng.Chance(GoldenChanceBp(league.SeasonsSinceRebirth))) return reborn;

            int count = Math.Min(GoldenCount(rng.NextInt(100)), Math.Min(candidates.Count, prospects.Count));
            for (int i = 0; i < count; i++)
            {
                int pick = rng.NextInt(candidates.Count);
                HallEntry entry = candidates[pick];
                candidates.RemoveAt(pick);
                Player rookie = Rookie(entry, rng, league.AllocatePlayerId());
                reborn.Add(rookie);
                entry.Reborn = true;
                entry.RebornPlayerId = rookie.Id;
            }
            league.SeasonsSinceRebirth = 0;
            prospects.RemoveRange(prospects.Count - reborn.Count, reborn.Count);
            prospects.InsertRange(0, reborn);
            return reborn;
        }

        // 환생 신인이 돌아온 명예의 전당 줄 (환생 신인이 아니면 null). 신인 Id로 찾고,
        // Id를 적기 전 세이브는 아직 다시 은퇴하지 않은 같은 이름의 환생 줄 중 마지막 것
        public static HallEntry? EntryOf(League league, Player rookie)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (rookie == null || !rookie.Reborn) return null;
            return league.HallOfFame.LastOrDefault(e => e.Reborn && e.RebornPlayerId == rookie.Id)
                ?? league.HallOfFame.LastOrDefault(e => e.Reborn && e.RebornPlayerId < 0 && e.ReRetiredSeason == 0
                    && e.FirstName == rookie.FirstName && e.LastName == rookie.LastName);
        }

        // 그 줄에서 돌아와 지금 리그(팀 또는 FA)에 있는 신인 (환생 전 · 다시 은퇴 · 못 찾으면 null)
        public static Player? RebornPlayer(League league, HallEntry entry)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            if (entry == null || !entry.RebornActive) return null;
            if (entry.RebornPlayerId >= 0) return league.FindPlayer(entry.RebornPlayerId);
            return league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents)
                .FirstOrDefault(p => p.Reborn && p.FirstName == entry.FirstName && p.LastName == entry.LastName);
        }

        // 지난 환생 뒤 offseasons번째(이번 포함) 오프시즌의 환생 확률
        public static int PityChanceBp(int offseasons) => (int)Math.Min(Bp.Scale, (long)Math.Max(0, offseasons) * RebirthPityStepBp);

        // 환생 신인: 이름·포지션·키·주특기·스킬은 그대로, 나이 19세, 상위 신인 수준의 실력, 리그 최고 수준의 잠재력
        public static Player Rookie(HallEntry entry, Rng rng, int id)
        {
            Player raw = PlayerFactory.Create(rng, id, entry.FirstName, entry.LastName, entry.Primary, entry.Secondary, PlayerTier.Starter,
                RebirthAge, entry.HeightCm, entry.Strengths, Array.Empty<RatingId>(), RebirthQualityAdjust);
            int potential = raw.Ovr;
            while (potential < RatingIds.Max && Ovr.RulesScale(potential) < RebirthPotential) potential++;
            return raw.Developed(RebirthAge, raw.Ratings, potential).WithSkills(entry.Skills, reborn: true);
        }
    }
}
