using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Coaching;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;

namespace Basketball.Sim.Seasons
{
    // 세이브의 저장 시점 상태 (SeasonSave.State): 지난 경기를 다시 돌리지 않고 그때 상태로 바로 이어 간다.
    // 순위는 치른 경기 점수로, 플레이인·플레이오프 대진은 치른 경기 결과로 다시 센다 (경기 시뮬은 하지 않는다)
    public sealed partial class Season
    {
        // 세이브의 시즌 옵션 (시즌 시작 때 값). 옛 세이브: 훈련 1개 → 같은 성격의 3칸, 성장 누적치(1점 = 10000) → 경험치
        private static SeasonOptions OptionsOf(SeasonSave save)
        {
            IReadOnlyList<TrainingDrill>? drills = save.MyDrills.Length > 0 ? save.MyDrills
                : save.MyDrill.HasValue ? TrainingDrills.FromLegacy(save.MyDrill.Value) : null;
            Player? me = save.MyExpCarry.Length > 0 || save.MyGrowthCarry.Length == 0 ? null : StartPlayerOf(save.StartLeague, save.MyPlayerId);
            IReadOnlyList<int> carry = me == null ? save.MyExpCarry : GameGrowth.FromLegacyCarry(save.MyGrowthCarry, me);
            return new SeasonOptions(save.GamesPerTeam, save.PlayoffTeamsPerConference, save.Injuries, save.HumanTeamId, save.AiCoaches,
                save.MyPlayerId, save.MyGrowthPct, carry, save.MyBuild,
                save.TeamStyles.Length == 0 ? null : save.TeamStyles, drills, save.RulesVersion, save.MyGear, save.MyOffense, save.MyDefense,
                rebirth: save.Rebirth);
        }

        // 시즌 시작 리그의 그 선수 (없으면 null)
        private static Player? StartPlayerOf(LeagueSave start, int playerId)
        {
            if (playerId < 0) return null;
            PlayerSave? saved = start.Teams.SelectMany(t => t.Roster).Concat(start.FreeAgents).FirstOrDefault(p => p.Id == playerId);
            return saved == null ? null : LeagueSnapshot.Restore(new[] { saved })[0];
        }

        private static Season RestoreState(SeasonSave save, SeasonOptions options, Dictionary<int, int> prior, LeagueRules? rules)
        {
            SeasonStateSave state = save.State!;
            League league = LeagueSnapshot.Restore(state.League, rules);
            if (options.IsPlayerMode && league.FindPlayer(options.MyPlayerId) == null)
            {
                throw new InvalidOperationException($"my player {options.MyPlayerId} is not in the saved league");
            }
            var season = new Season(league, options, save.Seed, state, save.StartLeague, save.TeamStyles) { PriorImpact = prior };
            season._journal.AddRange(save.Actions);
            season.LoadState(state, save.Day, save.Phase);
            return season;
        }

        private SeasonStateSave CaptureState() => new SeasonStateSave
        {
            League = LeagueSnapshot.Capture(League),
            NextScheduled = _nextScheduled,
            GameCounter = _gameCounter,
            NextPlayoffDay = _nextPlayoffDay,
            Scores = _scores.Select(s => new GameScoreSave { Home = s.Home, Away = s.Away }).ToArray(),
            PlayoffGames = _playoffGames.Select(g => new PlayoffGameSave
            {
                Day = g.Day, Round = g.Round, GameNumber = g.GameNumber, HomeId = g.HomeId, AwayId = g.AwayId, HomeScore = g.HomeScore, AwayScore = g.AwayScore,
            }).ToArray(),
            RegularSeasonStats = RegularSeasonStats.Capture(StartPlayers()),
            PlayoffStats = PlayoffStats.Capture(StartPlayers()),
            Condition = _condition.Capture(),
            Injuries = _injuries.Capture(),
            Pains = _pains.Capture(),
            TrainingAcc = _training.Capture(),
            TrainingPlans = _trainingPlans.OrderBy(kv => kv.Key)
                .Select(kv => new TeamTrainingSave { TeamId = kv.Key, Focus = kv.Value.Focus, Intensity = kv.Value.Intensity }).ToArray(),
            PlayerTraining = _playerTraining.OrderBy(kv => kv.Key).Select(kv => new PlayerTrainingSave { PlayerId = kv.Key, Focus = kv.Value }).ToArray(),
            Transactions = _transactions.ToArray(),
            News = _news.Select(n => new NewsSave
            {
                Day = n.Day, Kind = n.Kind, TeamId = n.TeamId, OtherTeamId = n.OtherTeamId, ToTeam = n.ToTeam.ToArray(), ToOther = n.ToOther.ToArray(),
                Years = n.Years, FirstYear = n.FirstYear, Big = n.Big,
            }).ToArray(),
            AllStarEast = AllStars?.East.Picks.Select(p => p.Player.Id).ToArray() ?? Array.Empty<int>(),
            AllStarWest = AllStars?.West.Picks.Select(p => p.Player.Id).ToArray() ?? Array.Empty<int>(),
            PlanFirstHalf = _humanPlan.CardsFor(1).ToArray(),
            PlanSecondHalf = _humanPlan.CardsFor(3).ToArray(),
            HumanStarters = _humanStarters?.ToArray() ?? Array.Empty<int>(),
            HasLiveCard = _humanLiveCard.HasValue,
            LiveCard = _humanLiveCard?.card ?? default,
            LiveCardPeriod = _humanLiveCard?.period ?? 0,
            LiveCardRemainingDs = _humanLiveCard?.remainingDs ?? 0,
            HasCommands = _humanCommands != null,
            Commands = _humanCommands?.Select(c => new CoachCommandSave
            {
                Kind = c.Kind, Period = c.Period, RemainingDs = c.RemainingDs, Card = c.Card, OutId = c.OutId, InId = c.InId, Auto = c.Auto,
            }).ToArray() ?? Array.Empty<CoachCommandSave>(),
            MyExp = _myGrowth?.Carry ?? Array.Empty<int>(),
            LastGrowth = _lastGrowth.Select(ToSave).ToArray(),
            SinceLastGame = _sinceLastGame.Values.OrderBy(g => g.Id).Select(ToSave).ToArray(),
            MyDrills = _myDrills.ToArray(),
            MyGear = MyGear.ToArray(),
            MyOffense = _myOffense,
            MyDefense = _myDefense,
        };

        // 시즌 시작 리그의 선수 (Id로 찾는다. 시즌 기록 줄은 이 선수와 같으면 Id만 저장한다)
        private Func<int, PlayerSave?> StartPlayers()
        {
            var byId = new Dictionary<int, PlayerSave>();
            foreach (PlayerSave p in _startLeague.Teams.SelectMany(t => t.Roster).Concat(_startLeague.FreeAgents)) byId[p.Id] = p;
            return id => byId.TryGetValue(id, out PlayerSave? p) ? p : null;
        }

        private static RatingGainSave ToSave(RatingGain g) => new RatingGainSave { Id = g.Id, ExpUnits = g.ExpUnits, Points = g.Points };

        private static RatingGain FromSave(RatingGainSave g) => new RatingGain(g.Id, g.ExpUnits, g.Points);

        private void LoadState(SeasonStateSave state, int day, SeasonPhase phase)
        {
            if (state.NextScheduled < 0 || state.NextScheduled > Schedule.Count || state.Scores.Length != state.NextScheduled)
            {
                throw new InvalidOperationException($"saved state has {state.Scores.Length} scores for {state.NextScheduled} played games");
            }
            Day = day;
            Phase = phase;
            _nextScheduled = state.NextScheduled;
            _gameCounter = state.GameCounter;
            _nextPlayoffDay = state.NextPlayoffDay;
            for (int i = 0; i < state.Scores.Length; i++)
            {
                GameScoreSave s = state.Scores[i];
                _scores.Add(new GameScore(s.Home, s.Away));
                Standings.Record(Schedule[i].HomeId, Schedule[i].AwayId, s.Home, s.Away);
            }
            Func<int, PlayerSave?> start = StartPlayers();
            RegularSeasonStats.Load(state.RegularSeasonStats, start);
            PlayoffStats.Load(state.PlayoffStats, start);
            _condition.Load(state.Condition);
            _injuries.Load(state.Injuries);
            _pains.Load(state.Pains);
            _training.Load(state.TrainingAcc);
            foreach (TeamTrainingSave t in state.TrainingPlans) _trainingPlans[t.TeamId] = new TrainingPlan(t.Focus, t.Intensity);
            foreach (PlayerTrainingSave t in state.PlayerTraining) _playerTraining[t.PlayerId] = t.Focus;
            _transactions.AddRange(state.Transactions);
            _news.AddRange(state.News.Select(n => new LeagueNewsItem
            {
                Day = n.Day, Kind = n.Kind, TeamId = n.TeamId, OtherTeamId = n.OtherTeamId, ToTeam = n.ToTeam.ToList(), ToOther = n.ToOther.ToList(),
                Years = n.Years, FirstYear = n.FirstYear, Big = n.Big,
            }));

            _humanPlan = state.PlanFirstHalf.Length == 0 && state.PlanSecondHalf.Length == 0 ? TacticPlan.None : TacticPlan.ByHalf(state.PlanFirstHalf, state.PlanSecondHalf);
            _humanStarters = state.HumanStarters.Length == 0 ? null : state.HumanStarters.ToArray();
            _humanLiveCard = state.HasLiveCard ? (state.LiveCard, state.LiveCardPeriod, state.LiveCardRemainingDs) : ((TacticCardId, int, int)?)null;
            _humanCommands = state.HasCommands ? state.Commands.Select(FromSave).ToArray() : null;
            _lastGrowth = state.LastGrowth.Select(FromSave).ToList();
            foreach (RatingGainSave g in state.SinceLastGame) _sinceLastGame[g.Id] = FromSave(g);

            _playoffGames.AddRange(state.PlayoffGames.Select(g => new PlayoffGame(g.Day, g.Round, g.GameNumber, g.HomeId, g.AwayId, g.HomeScore, g.AwayScore)));
            RebuildPlayoffs();
            AllStarTeam? east = AllStarGame.Rebuild(this, Model.Conference.East, state.AllStarEast ?? Array.Empty<int>());
            AllStarTeam? west = AllStarGame.Rebuild(this, Model.Conference.West, state.AllStarWest ?? Array.Empty<int>());
            if (east != null && west != null) AllStars = new AllStarSelection(east, west);
        }

        // 정규 시즌이 끝난 뒤면 마지막 순위로 플레이인·대진을 다시 짜고, 치른 경기 결과를 날짜 순으로 넣는다 (StartPlayoffs·PlayPlayoffDay와 같은 순서)
        private void RebuildPlayoffs()
        {
            if (Phase < SeasonPhase.Playoffs) return;
            if (PlayInTournament.Applies(Standings, Options.PlayoffTeamsPerConference)) PlayIn = PlayInTournament.Create(Standings);
            else Playoffs = PlayoffBracket.Create(Standings, League, Options.PlayoffTeamsPerConference);

            foreach (IGrouping<int, PlayoffGame> day in _playoffGames.GroupBy(g => g.Day))
            {
                if (Playoffs == null)
                {
                    PlayInTournament playIn = PlayIn!;
                    foreach (PlayoffGame g in day)
                    {
                        PlayInGame game = playIn.Pending.FirstOrDefault(p => p.HomeId == g.HomeId && p.AwayId == g.AwayId)
                            ?? throw new InvalidOperationException($"saved play-in game {g.HomeId} vs {g.AwayId} on day {g.Day} is not in the bracket");
                        game.Record(g.HomeScore, g.AwayScore);
                    }
                    playIn.AfterDay();
                    if (playIn.IsComplete) Playoffs = PlayoffBracket.Create(Standings, League, Options.PlayoffTeamsPerConference, playIn);
                    continue;
                }
                foreach (PlayoffGame g in day)
                {
                    PlayoffSeries series = Playoffs.CurrentRound.FirstOrDefault(s => !s.IsOver && s.NextHomeId == g.HomeId && s.NextAwayId == g.AwayId)
                        ?? throw new InvalidOperationException($"saved playoff game {g.HomeId} vs {g.AwayId} on day {g.Day} is not in the bracket");
                    series.RecordWin(g.HomeScore > g.AwayScore ? g.HomeId : g.AwayId);
                }
                Playoffs.AdvanceIfRoundComplete();
            }
            if (Phase == SeasonPhase.Completed && Playoffs?.IsComplete != true)
            {
                throw new InvalidOperationException("saved state is completed but its playoff games do not finish the bracket");
            }
        }
    }
}
