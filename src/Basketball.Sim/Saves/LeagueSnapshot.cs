using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Records;

namespace Basketball.Sim.Saves
{
    // 리그 상태 ↔ 저장 모델. 규정(LeagueRules)은 파일에 넣지 않고 불러올 때 호출자가 넘긴다 (SaveGame.RulesId로 찾는다)
    public static class LeagueSnapshot
    {
        public static LeagueSave Capture(League league)
        {
            if (league == null) throw new ArgumentNullException(nameof(league));
            var teams = new TeamSave[league.Teams.Count];
            for (int i = 0; i < teams.Length; i++) teams[i] = Capture(league.Teams[i]);

            var contracts = new List<ContractSave>();
            foreach (int id in league.Contracts.PlayerIds())
            {
                contracts.Add(Capture(league.Contracts.Of(id)!, id, league.Contracts.SeasonsWithTeam(id)));
            }

            var dead = new List<DeadMoneySave>();
            foreach (Team t in league.Teams)
            {
                IReadOnlyList<Contract> list = league.Contracts.DeadMoneyOf(t.Id);
                if (list.Count == 0) continue;
                var saved = new ContractSave[list.Count];
                for (int i = 0; i < saved.Length; i++) saved[i] = Capture(list[i], 0, 0);
                dead.Add(new DeadMoneySave { TeamId = t.Id, Contracts = saved });
            }

            return new LeagueSave
            {
                SeasonNumber = league.SeasonNumber,
                StartYear = league.StartYear,
                TeamChanges = league.TeamChanges.Select(c => new TeamChange { SeasonNumber = c.SeasonNumber, Kind = c.Kind, TeamId = c.TeamId, OldName = c.OldName, NewName = c.NewName }).ToArray(),
                NextPlayerId = league.NextPlayerId,
                Teams = teams,
                FreeAgents = Capture(league.FreeAgents),
                Contracts = contracts.ToArray(),
                DeadMoney = dead.ToArray(),
                Careers = league.Careers.Values.OrderBy(c => c.PlayerId).Select(Copy).ToArray(),
                HallOfFame = league.HallOfFame.Select(Copy).ToArray(),
                SeasonHistory = league.SeasonHistory.ToArray(),
                SeasonsSinceRebirth = league.SeasonsSinceRebirth,
                LegendsSeeded = league.LegendsSeeded,
                Coaches = league.Coaches.Select(c => new CoachSave { TeamId = c.TeamId, FirstName = c.FirstName, LastName = c.LastName, Style = c.Style, Tenure = c.Tenure, LowSeasons = c.LowSeasons, MissedPlayoffs = c.MissedPlayoffs }).ToArray(),
                Directions = league.Directions.ToArray(),
                FormerNames = league.FormerNames.OrderBy(kv => kv.Key).Select(kv => new FormerNameSave { Id = kv.Key, Name = kv.Value }).ToArray(),
                SharedOrigins = league.SharedOrigins.Values.OrderBy(o => o.PlayerId).Select(Copy).ToArray(),
                CoachChanges = league.CoachChanges.Select(c => c.Copy()).ToArray(),
            };
        }

        public static League Restore(LeagueSave save, LeagueRules? rules)
        {
            if (save == null) throw new ArgumentNullException(nameof(save));
            var teams = new Team[save.Teams.Length];
            for (int i = 0; i < teams.Length; i++)
            {
                TeamSave t = save.Teams[i];
                teams[i] = new Team(t.Id, new TeamIdentity(t.Abbr, t.City, t.Nickname, t.Conference, t.CityKo, t.NicknameKo, t.PrimaryColor, t.SecondaryColor)
                {
                    Franchise = string.IsNullOrEmpty(t.Franchise) ? t.Abbr : t.Franchise,
                }, Restore(t.Roster));
            }

            var book = new ContractBook();
            foreach (ContractSave c in save.Contracts) book.Set(c.PlayerId, Restore(c), c.SeasonsWithTeam);
            foreach (DeadMoneySave d in save.DeadMoney)
            {
                foreach (ContractSave c in d.Contracts) book.AddDeadMoney(d.TeamId, Restore(c));
            }

            var league = new League(teams, rules, book) { SeasonNumber = save.SeasonNumber, StartYear = save.StartYear > 0 ? save.StartYear : NbaRecords.FirstSeasonStartYear, SeasonsSinceRebirth = save.SeasonsSinceRebirth, LegendsSeeded = save.LegendsSeeded };
            foreach (Player p in Restore(save.FreeAgents)) league.AddFreeAgent(p);
            league.NextPlayerId = save.NextPlayerId;
            foreach (CareerPeak c in save.Careers) league.Careers[c.PlayerId] = Copy(c);
            if (save.TeamChanges != null) league.TeamChanges.AddRange(save.TeamChanges);
            foreach (HallEntry e in save.HallOfFame) league.HallOfFame.Add(Copy(e));
            if (save.SeasonHistory != null) league.SeasonHistory.AddRange(save.SeasonHistory);
            if (save.Coaches != null && save.Coaches.Length > 0)
            {
                league.SetCoaches(save.Coaches.Select(c => new Coaching.Coach(c.TeamId, c.FirstName, c.LastName, c.Style, c.Tenure, c.LowSeasons, c.MissedPlayoffs)).ToList());
            }
            if (save.Directions != null && save.Directions.Length == teams.Length) league.SetDirections(save.Directions);
            foreach (FormerNameSave f in save.FormerNames ?? Array.Empty<FormerNameSave>()) league.FormerNames[f.Id] = f.Name;
            foreach (SharedOrigin o in save.SharedOrigins ?? Array.Empty<SharedOrigin>()) league.SharedOrigins[o.PlayerId] = Copy(o);
            foreach (Coaching.CoachChange c in save.CoachChanges ?? Array.Empty<Coaching.CoachChange>()) league.CoachChanges.Add(c.Copy());
            return league;
        }

        // 시즌 시작 저장본이 그 뒤 리그 변경(환생 표시 등)에 따라 바뀌지 않게 복사한다
        private static CareerPeak Copy(CareerPeak c) => new CareerPeak { PlayerId = c.PlayerId, PeakOvr = c.PeakOvr, Mvps = c.Mvps, FirstSeason = c.FirstSeason, LastTeam = c.LastTeam, BestSkills = c.BestSkills,
            Jersey = c.Jersey, Titles = c.Titles, FinalsMvps = c.FinalsMvps, Awards = c.Awards, AllStars = c.AllStars };

        private static SharedOrigin Copy(SharedOrigin o) => new SharedOrigin
        {
            PlayerId = o.PlayerId, SharedId = o.SharedId, Nickname = o.Nickname, PeakOvr = o.PeakOvr, SkillCount = o.SkillCount,
        };

        private static HallEntry Copy(HallEntry e) => new HallEntry
        {
            PlayerId = e.PlayerId, FirstName = e.FirstName, LastName = e.LastName, Primary = e.Primary, Secondary = e.Secondary, HeightCm = e.HeightCm,
            PeakOvr = e.PeakOvr, Mvps = e.Mvps, Seasons = e.Seasons, RetiredSeason = e.RetiredSeason, LastTeam = e.LastTeam,
            Strengths = e.Strengths, Skills = e.Skills, Reborn = e.Reborn, Legend = e.Legend,
            RebornPlayerId = e.RebornPlayerId, ReRetiredSeason = e.ReRetiredSeason, AllStars = e.AllStars,
        };

        private static TeamSave Capture(Team t) => new TeamSave
        {
            Id = t.Id,
            Abbr = t.Identity.Abbr,
            Franchise = t.Identity.Franchise,
            City = t.Identity.City,
            Nickname = t.Identity.Nickname,
            CityKo = t.Identity.CityKo,
            NicknameKo = t.Identity.NicknameKo,
            PrimaryColor = t.Identity.PrimaryColor,
            SecondaryColor = t.Identity.SecondaryColor,
            Conference = t.Identity.Conference,
            Roster = Capture(t.Roster),
        };

        internal static PlayerSave[] Capture(IReadOnlyList<Player> players)
        {
            var saved = new PlayerSave[players.Count];
            for (int i = 0; i < saved.Length; i++)
            {
                Player p = players[i];
                saved[i] = new PlayerSave
                {
                    Id = p.Id,
                    FirstName = p.FirstName,
                    LastName = p.LastName,
                    Age = p.Age,
                    HeightCm = p.HeightCm,
                    WeightKg = p.WeightKg,
                    Primary = p.Primary,
                    Secondary = p.Secondary,
                    Ratings = p.Ratings.ToArray(),
                    Potential = p.Potential,
                    Skills = p.Skills.ToArray(),
                    Reborn = p.Reborn,
                };
            }
            return saved;
        }

        // 저장된 두 선수가 모든 값이 같은가 (b가 null이면 false)
        internal static bool SamePlayer(PlayerSave a, PlayerSave? b) =>
            b != null && a.Id == b.Id && a.FirstName == b.FirstName && a.LastName == b.LastName && a.Age == b.Age
            && a.HeightCm == b.HeightCm && a.WeightKg == b.WeightKg && a.Primary == b.Primary && a.Secondary == b.Secondary
            && a.Ratings.SequenceEqual(b.Ratings) && a.Potential == b.Potential
            && (a.Skills ?? Array.Empty<SkillId>()).SequenceEqual(b.Skills ?? Array.Empty<SkillId>()) && a.Reborn == b.Reborn;

        internal static List<Player> Restore(PlayerSave[] players)
        {
            var list = new List<Player>(players.Length);
            foreach (PlayerSave p in players)
            {
                list.Add(new Player(p.Id, p.FirstName, p.LastName, p.Age, p.HeightCm, p.WeightKg,
                    p.Primary, p.Secondary, new Ratings(p.Ratings), p.Potential, p.Skills, p.Reborn));
            }
            return list;
        }

        private static ContractSave Capture(Contract c, int playerId, int seasonsWithTeam)
        {
            var salaries = new long[c.Salaries.Count];
            for (int i = 0; i < salaries.Length; i++) salaries[i] = c.Salaries[i];
            return new ContractSave
            {
                PlayerId = playerId,
                SeasonsWithTeam = seasonsWithTeam,
                Salaries = salaries,
                Kind = c.Kind,
                FinalYearOption = c.FinalYearOption,
            };
        }

        private static Contract Restore(ContractSave c) => new Contract(c.Salaries, c.Kind, c.FinalYearOption);
    }
}
