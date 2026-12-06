using System.IO;

namespace Basketball.Sim.Saves
{
    // 읽어 들인 세이브의 버전·필수 항목 검사. JSON 라이브러리와 상관없이 .NET(SaveGameFile)과 Unity가 같이 쓴다.
    // JSON의 null 배열·객체는 기본값을 덮어쓰므로 불러온 직후 막는다
    public static class SaveGameValidation
    {
        public static SaveGame Check(SaveGame? save)
        {
            if (save == null) throw new InvalidDataException("save file is empty");
            if (save.Version != SaveGame.CurrentVersion)
            {
                throw new InvalidDataException($"save file version {save.Version} is not supported (expected {SaveGame.CurrentVersion})");
            }
            SeasonSave season = Required(save.Season, "season");
            LeagueSave league = Required(season.StartLeague, "season.startLeague");
            foreach (SeasonActionSave a in Required(season.Actions, "season.actions"))
            {
                Required(a, "season.actions[]");
                Required(a.FirstHalf, "action.firstHalf");
                Required(a.SecondHalf, "action.secondHalf");
                Required(a.Sends, "action.sends");
                Required(a.Receives, "action.receives");
            }
            foreach (TeamSave t in Required(league.Teams, "startLeague.teams"))
            {
                Required(t, "teams[]");
                Players(t.Roster, $"team {t.Id} roster");
            }
            Players(league.FreeAgents, "startLeague.freeAgents");
            foreach (ContractSave c in Required(league.Contracts, "startLeague.contracts")) Required(Required(c, "contracts[]").Salaries, "contract.salaries");
            foreach (DeadMoneySave d in Required(league.DeadMoney, "startLeague.deadMoney"))
            {
                foreach (ContractSave c in Required(Required(d, "deadMoney[]").Contracts, "deadMoney.contracts")) Required(Required(c, "deadMoney.contracts[]").Salaries, "contract.salaries");
            }
            if (season.State != null) CheckState(season.State);
            if (save.Career != null)
            {
                OwnerSave owner = Required(save.Career.Owner, "career.owner");
                foreach (OwnerVerdictSave v in Required(owner.History, "career.owner.history")) Required(v, "owner.history[]");
            }
            return save;
        }

        // 저장 시점 상태: 배열·객체가 null이면 막는다 (값의 앞뒤가 맞는지는 Season.Restore가 본다)
        private static void CheckState(SeasonStateSave s)
        {
            LeagueSave league = Required(s.League, "state.league");
            foreach (TeamSave t in Required(league.Teams, "state.league.teams")) Players(Required(t, "state.teams[]").Roster, $"state team {t.Id} roster");
            Players(league.FreeAgents, "state.league.freeAgents");
            foreach (ContractSave c in Required(league.Contracts, "state.league.contracts")) Required(Required(c, "state.contracts[]").Salaries, "contract.salaries");
            foreach (DeadMoneySave d in Required(league.DeadMoney, "state.league.deadMoney"))
            {
                foreach (ContractSave c in Required(Required(d, "state.deadMoney[]").Contracts, "deadMoney.contracts")) Required(Required(c, "deadMoney.contracts[]").Salaries, "contract.salaries");
            }
            foreach (GameScoreSave g in Required(s.Scores, "state.scores")) Required(g, "state.scores[]");
            foreach (PlayoffGameSave g in Required(s.PlayoffGames, "state.playoffGames")) Required(g, "state.playoffGames[]");
            Lines(s.RegularSeasonStats, "state.regularSeasonStats");
            Lines(s.PlayoffStats, "state.playoffStats");
            foreach (ConditionSave c in Required(s.Condition, "state.condition")) Required(c, "state.condition[]");
            foreach (IdCountSave c in Required(s.Injuries, "state.injuries")) Required(c, "state.injuries[]");
            foreach (TrainingAccSave t in Required(s.TrainingAcc, "state.trainingAcc")) Required(Required(t, "state.trainingAcc[]").Values, "trainingAcc.values");
            foreach (TeamTrainingSave t in Required(s.TrainingPlans, "state.trainingPlans")) Required(t, "state.trainingPlans[]");
            foreach (PlayerTrainingSave t in Required(s.PlayerTraining, "state.playerTraining")) Required(t, "state.playerTraining[]");
            foreach (string t in Required(s.Transactions, "state.transactions")) Required(t, "state.transactions[]");
            foreach (NewsSave n in Required(s.News, "state.news"))
            {
                Required(n, "state.news[]");
                foreach (Seasons.NewsPlayer p in Required(n.ToTeam, "news.toTeam")) Required(p, "news.toTeam[]");
                foreach (Seasons.NewsPlayer p in Required(n.ToOther, "news.toOther")) Required(p, "news.toOther[]");
            }
            Required(s.PlanFirstHalf, "state.planFirstHalf");
            Required(s.PlanSecondHalf, "state.planSecondHalf");
            Required(s.HumanStarters, "state.humanStarters");
            foreach (CoachCommandSave c in Required(s.Commands, "state.commands")) Required(c, "state.commands[]");
            Required(s.MyExp, "state.myExp");
            foreach (RatingGainSave g in Required(s.LastGrowth, "state.lastGrowth")) Required(g, "state.lastGrowth[]");
            foreach (RatingGainSave g in Required(s.SinceLastGame, "state.sinceLastGame")) Required(g, "state.sinceLastGame[]");
            Required(s.MyDrills, "state.myDrills");
            Required(s.MyGear, "state.myGear");
        }

        private static void Lines(StatLineSave[]? lines, string where)
        {
            foreach (StatLineSave l in Required(lines, where))
            {
                Required(l, where + "[]");
                if (l.Player != null) Required(l.Player.Ratings, where + " player ratings");   // null = 시즌 시작 리그의 그 선수
                Required(l.Totals, where + " totals");
            }
        }

        private static void Players(PlayerSave[]? players, string where)
        {
            foreach (PlayerSave p in Required(players, where)) Required(Required(p, where + "[]").Ratings, where + " ratings");
        }

        private static T Required<T>(T? value, string field) where T : class =>
            value ?? throw new InvalidDataException($"save file is missing '{field}'");
    }
}
