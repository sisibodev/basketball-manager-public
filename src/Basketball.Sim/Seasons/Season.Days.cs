using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Basketball.Sim.Game;
using Basketball.Sim.SpatialSim;

namespace Basketball.Sim.Seasons
{
    // 하루 진행. SimulateDay는 그날 경기를 다 치르고 반영한다.
    // BeginDay/FinishDay는 같은 하루를 둘로 나눈다 (2026-11-10): 한 팀의 경기를 먼저 치러 돌려주고 나머지는 뒤에서 돌리다가, FinishDay에서 기다려 순서대로 반영한다.
    // 경기 준비(경기 번호·컨디션·부상)와 반영 순서가 SimulateDay와 같아 결과도 같다. 그 사이에는 시즌을 바꾸지 않는다 (읽기만)
    public sealed partial class Season
    {
        internal enum DayKind
        {
            Rest,       // 플레이오프 쉬는 날
            Regular,
            Playoff,
            PlayIn,
        }

        // 오늘 열리는 경기 (일정 순서) 와 반영할 곳
        internal sealed class Today
        {
            public DayKind Kind;
            public List<ScheduledGame> Games = new List<ScheduledGame>();
            public List<PlayoffSeries> Series = new List<PlayoffSeries>();
            public List<PlayInGame> PlayIn = new List<PlayInGame>();
        }

        // 경기 준비를 마친 한 경기 (동시에 돌리기 전에 순서대로 만든다)
        internal sealed class PreparedGame
        {
            public GameSetup Setup = null!;
            public List<int> WereOut = null!;
            public bool Record;

            public GameResult Run() => SpatialSimulator.Run(Setup, new SpatialOptions { RecordTrace = Record }).Result;
        }

        private bool _restoring;   // 세이브를 저장 시점까지 다시 진행하는 중
        private bool _quickDay;    // 오늘은 기존 시뮬로 (규칙 판 18, 내 선수가 부상인 날)
        private DayInProgress? _pending;

        internal bool SequentialDays { get; set; }   // 테스트용: 같은 날 경기도 한 경기씩 (동시에 돌린 것과 같은지 본다)

        // 하루를 진행하고 그날 열린 경기 결과를 돌려준다
        public IReadOnlyList<GameResult> SimulateDay()
        {
            Today today = OpenDay();
            List<GameResult> results = today.Kind == DayKind.Rest ? new List<GameResult>() : RecordDay(today, PlayDay(today.Games));
            EndDay();
            return results;
        }

        // 하루를 시작한다: focusTeamId 팀 경기는 지금 치러 Focus로 돌려주고, 나머지는 뒤에서 돌린다 (FinishDay 전까지 시즌은 그날 경기 전 그대로).
        // 동시에 돌릴 수 없는 날(기존 시뮬·감독 지시가 있는 날·그 팀 경기가 없는 날)은 하루를 다 치른 채로 돌려준다 (IsFinished)
        public DayInProgress BeginDay(int focusTeamId)
        {
            Today today = OpenDay();
            int focus = today.Games.FindIndex(g => g.HomeId == focusTeamId || g.AwayId == focusTeamId);
            if (today.Kind == DayKind.Rest || focus < 0 || !CanPlayTogether)
            {
                List<GameResult> done = today.Kind == DayKind.Rest ? new List<GameResult>() : RecordDay(today, PlayDay(today.Games));
                EndDay();
                return new DayInProgress(focus < 0 ? null : done[focus], done);
            }

            List<PreparedGame> prepared = Prepare(today.Games);
            var results = new GameResult[prepared.Count];
            results[focus] = prepared[focus].Run();
            _condition.Stamp(results[focus]);   // 경기 화면이 쓰는 경기 전 컨디션 (반영은 FinishDay에서)
            Task rest = Task.Run(() => Parallel.For(0, prepared.Count, i =>
            {
                if (i != focus) results[i] = prepared[i].Run();
            }));
            _pending = new DayInProgress(results[focus], today, prepared, results, rest);
            return _pending;
        }

        // 뒤에서 돌던 경기를 기다려 하루를 마친다. 그날 열린 경기 결과 (일정 순서)
        public IReadOnlyList<GameResult> FinishDay(DayInProgress day)
        {
            if (day == null) throw new ArgumentNullException(nameof(day));
            if (day.IsFinished) return day.Results;
            if (!ReferenceEquals(day, _pending)) throw new InvalidOperationException("that day does not belong to this season");
            try
            {
                day.Rest!.Wait();
            }
            catch (AggregateException ex) when (ex.InnerException != null)
            {
                System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            }
            ApplyAll(day.Prepared!, day.Played!);
            List<GameResult> results = RecordDay(day.Today!, day.Played!);
            EndDay();
            _pending = null;
            day.Finish(results);
            return results;
        }

        public bool DayPending => _pending != null;

        private void EnsureNoPendingDay()
        {
            if (_pending != null) throw new InvalidOperationException("a day is still being played (FinishDay first)");
        }

        // 하루를 연다: 오늘 경기를 고른다 (정규 시즌은 일정에서 꺼낸다)
        private Today OpenDay()
        {
            if (Phase == SeasonPhase.Completed) throw new InvalidOperationException("season is already completed");
            EnsureNoPendingDay();
            Start();
            // 규칙 판 18: 내 선수가 부상으로 빠진 날은 그날 경기를 모두 기존 시뮬로 (하루를 시작할 때 한 번 정한다)
            _quickDay = Options.UsesQuickWhileHurt && InjuryGamesRemaining(Options.MyPlayerId) > 0;
            var today = new Today();
            if (Phase == SeasonPhase.RegularSeason)
            {
                today.Kind = DayKind.Regular;
                while (_nextScheduled < Schedule.Count && Schedule[_nextScheduled].Day == Day) today.Games.Add(Schedule[_nextScheduled++]);
                return today;
            }
            if (Playoffs == null && PlayIn != null)
            {
                if (Day < _nextPlayoffDay) return today;
                // 플레이인 하루: 열린 단판을 모두 치른다 (팀이 겹치지 않아 동시에 돌린다)
                today.Kind = DayKind.PlayIn;
                today.PlayIn = PlayIn.Pending.ToList();
                today.Games = today.PlayIn.Select(g => new ScheduledGame(-1, Day, g.HomeId, g.AwayId)).ToList();
                return today;
            }
            PlayoffBracket bracket = Playoffs!;
            if (Day < _nextPlayoffDay) return today;
            // 그날 시리즈 경기는 팀이 겹치지 않아 정규 시즌처럼 동시에 돌리고, 시리즈 순서대로 반영한다
            today.Kind = DayKind.Playoff;
            today.Series = bracket.CurrentRound.Where(s => !s.IsOver).ToList();
            today.Games = today.Series.Select(s => new ScheduledGame(-1, Day, s.NextHomeId, s.NextAwayId)).ToList();
            return today;
        }

        // 치른 경기를 순위·기록·대진에 반영한다 (일정 순서)
        private List<GameResult> RecordDay(Today today, IReadOnlyList<GameResult> played)
        {
            var results = new List<GameResult>();
            for (int i = 0; i < today.Games.Count; i++)
            {
                GameResult r = played[i];
                switch (today.Kind)
                {
                    case DayKind.Regular:
                        ScheduledGame g = today.Games[i];
                        Standings.Record(g.HomeId, g.AwayId, r.HomeScore, r.AwayScore);
                        _scores.Add(new GameScore(r.HomeScore, r.AwayScore));
                        RegularSeasonStats.Add(r, Day);
                        break;
                    case DayKind.Playoff:
                        PlayoffSeries s = today.Series[i];
                        s.RecordWin(r.HomeWon ? s.NextHomeId : s.NextAwayId);
                        PlayoffStats.Add(r, Day, s.Round);
                        _playoffGames.Add(new PlayoffGame(Day, s.Round, s.GamesPlayed, r.Home.Team.Id, r.Away.Team.Id, r.HomeScore, r.AwayScore));
                        break;
                    case DayKind.PlayIn:
                        PlayInGame p = today.PlayIn[i];
                        p.Record(r.HomeScore, r.AwayScore);
                        _playoffGames.Add(new PlayoffGame(Day, 0, (int)p.Kind, r.Home.Team.Id, r.Away.Team.Id, r.HomeScore, r.AwayScore));
                        break;
                }
                results.Add(r);
            }
            if (today.Kind == DayKind.Playoff)
            {
                _nextPlayoffDay = Day + SeasonOptions.PlayoffDaysBetweenGames;
                Playoffs!.AdvanceIfRoundComplete();
                if (Playoffs.IsComplete) Phase = SeasonPhase.Completed;
            }
            else if (today.Kind == DayKind.PlayIn)
            {
                PlayIn!.AfterDay();
                if (PlayIn.IsComplete) Playoffs = PlayoffBracket.Create(Standings, League, Options.PlayoffTeamsPerConference, PlayIn);
                _nextPlayoffDay = Day + 1;
            }
            return results;
        }

        // 같은 날 경기를 동시에 돌릴 수 있나 (위치 기반 시뮬이고, 기존 시뮬로 치르는 날이나 감독 지시가 있는 날이 아니다)
        private bool CanPlayTogether => !SequentialDays && Options.UsesSpatialSim && !_quickDay && _humanCommands == null && !_humanLiveCard.HasValue;

        // 하루치 경기. 위치 기반 시뮬은 한 경기가 기존보다 약 20배 느려 같은 날 경기를 동시에 돌린다 (상태가 없는 옛 세이브는 불러올 때 시즌을 처음부터 다시 진행한다).
        // 같은 날 경기는 팀이 겹치지 않고, 경기 준비는 그 경기 두 팀의 컨디션·부상만 읽으며 경기 뒤 반영도 두 팀만 바꾸므로, 준비 → 동시 진행 → 순서대로 반영해도 한 경기씩 한 것과 같다
        private IReadOnlyList<GameResult> PlayDay(IReadOnlyList<ScheduledGame> games)
        {
            if (!CanPlayTogether || games.Count <= 1) return games.Select(g => Play(g.HomeId, g.AwayId)).ToList();
            List<PreparedGame> prepared = Prepare(games);
            var results = new GameResult[prepared.Count];
            Parallel.For(0, prepared.Count, i => results[i] = prepared[i].Run());
            ApplyAll(prepared, results);
            return results;
        }

        private List<PreparedGame> Prepare(IReadOnlyList<ScheduledGame> games)
        {
            var prepared = new List<PreparedGame>(games.Count);
            foreach (ScheduledGame g in games)
            {
                var (setup, wereOut) = BuildSetup(g.HomeId, g.AwayId, _gameCounter++);
                prepared.Add(new PreparedGame { Setup = setup, WereOut = wereOut, Record = RecordsTrace(g.HomeId, g.AwayId) });
            }
            return prepared;
        }

        private void ApplyAll(List<PreparedGame> prepared, GameResult[] results)
        {
            for (int i = 0; i < results.Length; i++) AfterPlay(results[i], prepared[i].WereOut);
        }

        // 나눠 치르는 하루. Focus = 먼저 치른 경기 (없으면 null)
        public sealed class DayInProgress
        {
            internal DayInProgress(GameResult? focus, IReadOnlyList<GameResult> done)
            {
                Focus = focus;
                Results = done;
                IsFinished = true;
            }

            internal DayInProgress(GameResult focus, Today today, List<PreparedGame> prepared, GameResult[] played, Task rest)
            {
                Focus = focus;
                Today = today;
                Prepared = prepared;
                Played = played;
                Rest = rest;
                Results = Array.Empty<GameResult>();
            }

            public GameResult? Focus { get; }
            public bool IsFinished { get; private set; }
            public IReadOnlyList<GameResult> Results { get; private set; }   // FinishDay 뒤 그날 경기 전부

            // 뒤에서 돌던 경기가 다 끝났나 (FinishDay가 기다리지 않아도 되나)
            public bool OthersDone => IsFinished || Rest!.IsCompleted;

            internal Today? Today { get; }
            internal List<PreparedGame>? Prepared { get; }
            internal GameResult[]? Played { get; }
            internal Task? Rest { get; }

            internal void Finish(IReadOnlyList<GameResult> results)
            {
                Results = results;
                IsFinished = true;
            }
        }
    }
}
