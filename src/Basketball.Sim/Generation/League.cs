using System;
using System.Collections.Generic;
using Basketball.Sim.Finance;
using Basketball.Sim.Model;

namespace Basketball.Sim.Generation
{
    public sealed class LeagueOptions
    {
        // teamCount 0 = 팩의 팀 전부 사용. rules가 있으면 선수마다 계약을 생성한다
        public LeagueOptions(int teamCount, LeagueRules? rules = null)
        {
            if (teamCount < 0) throw new ArgumentOutOfRangeException(nameof(teamCount), teamCount, "must be >= 0");
            TeamCount = teamCount;
            Rules = rules;
        }

        public int TeamCount { get; }
        public LeagueRules? Rules { get; }
    }

    // 리그 전체 상태: 팀, 규정, 계약, FA 풀. 여러 시즌에 걸쳐 이어진다
    public sealed class League
    {
        private readonly List<Player> _freeAgents = new List<Player>();
        private int _nextPlayerId;

        private readonly List<Team> _teams;

        public League(IReadOnlyList<Team> teams, LeagueRules? rules = null, ContractBook? contracts = null)
        {
            _teams = new List<Team>(teams ?? throw new ArgumentNullException(nameof(teams)));
            Teams = _teams.AsReadOnly();
            Rules = rules;
            Contracts = contracts ?? new ContractBook();
            FreeAgents = _freeAgents.AsReadOnly();

            int maxId = 0;
            foreach (Team t in teams)
            {
                foreach (Player p in t.Roster) maxId = Math.Max(maxId, p.Id);
            }
            _nextPlayerId = maxId + 1;
        }

        public IReadOnlyList<Team> Teams { get; }

        // 확장팀 (시작 연도 실제 리그의 오프시즌. 1995 토론토·밴쿠버, 2004 샬럿). Id는 지금 팀 수 = 맨 뒤
        internal void AddTeam(Team team)
        {
            if (team == null) throw new ArgumentNullException(nameof(team));
            if (team.Id != _teams.Count) throw new ArgumentException($"new team id must be {_teams.Count}, got {team.Id}", nameof(team));
            _teams.Add(team);
        }

        // 샐러리캡 규정. null이면 계약·트레이드 기능을 쓰지 않는 리그 (경기·시즌 시뮬만)
        public LeagueRules? Rules { get; }
        public ContractBook Contracts { get; }

        // 소속 팀이 없는 선수 (FA·미지명 신인·웨이브된 선수)
        public IReadOnlyList<Player> FreeAgents { get; }

        // 몇 번째 시즌인지 (1부터). 오프시즌을 마칠 때 1씩 늘어난다
        public int SeasonNumber { get; internal set; } = 1;

        // 시즌 1이 시작하는 해 (실제 리그 시작 연도 1990~2026, 그 밖의 리그는 2026). 시즌 n = StartYear + n - 1 시즌
        public int StartYear { get; internal set; } = Records.NbaRecords.FirstSeasonStartYear;

        // 시작 연도 실제 리그의 역대 자료 (실제 신인·연고 이전·확장팀). 저장하지 않고 불러올 때 다시 붙인다. 없으면 null
        public Data.HistoryData? History { get; set; }

        // 시작 연도 실제 리그의 팀 변화 (확장팀·이름 변경). 시즌 시작 알림에 쓰고 세이브에 남는다
        public List<Offseasons.TeamChange> TeamChanges { get; } = new List<Offseasons.TeamChange>();

        // 이번 시즌이 시작하는 해
        public int CurrentYear => StartYear + SeasonNumber - 1;

        // 선수별 커리어 최고 기록과 명예의 전당 (은퇴한 선수)
        public Dictionary<int, Offseasons.CareerPeak> Careers { get; } = new Dictionary<int, Offseasons.CareerPeak>();
        public List<Offseasons.HallEntry> HallOfFame { get; } = new List<Offseasons.HallEntry>();

        // 떠난 선수 이름 장부 (2026-11-20): 은퇴해 리그를 떠난 선수의 Id → 이름. 지난 시즌 기록(이름 없이 Id만)을 보여 줄 때 쓴다.
        // 이 장부가 생기기 전에 은퇴한 선수는 명예의 전당에 없으면 이름을 모른다
        public Dictionary<int, string> FormerNames { get; } = new Dictionary<int, string>();

        // 지금 리그(팀 · FA) → 떠난 선수 장부 → 명예의 전당 순서로 찾은 한글 이름 (모르면 null)
        public string? KoreanNameOf(int playerId)
        {
            Player? now = FindPlayer(playerId);
            if (now != null) return now.KoreanName;
            if (FormerNames.TryGetValue(playerId, out string? name)) return KoreanNames.Of(name);
            return HallOfFame.Find(e => e.PlayerId == playerId)?.KoreanName;
        }

        // 서버에서 받아 이 리그 드래프트에 나온 다른 사람의 은퇴 선수 (작업 69, 선수 Id → 표시). 세이브에 남고 같은 서버 선수는 한 번만 나온다
        public Dictionary<int, Offseasons.SharedOrigin> SharedOrigins { get; } = new Dictionary<int, Offseasons.SharedOrigin>();

        // 감독 교체 · 기조 변경 기록 (작업 84, 규칙 판 25의 오프시즌 평가. 시즌 · 팀 Id 순). 화면에만 쓰고 세이브에 남는다
        public List<Coaching.CoachChange> CoachChanges { get; } = new List<Coaching.CoachChange>();

        // 지난 환생 뒤 지나간 오프시즌 수 (규칙 판 17 환생 확률용. 환생하면 0)
        public int SeasonsSinceRebirth { get; internal set; }

        // 팩의 구단 전설을 명예의 전당에 올렸다 (실제 리그만. HallOfFame.SeedLegends가 한 번만 올리게 한다)
        public bool LegendsSeeded { get; internal set; }

        // 팀 감독 (규칙 판 22부터, 팀 Id 순). 옛 리그는 비어 있다
        public IReadOnlyList<Coaching.Coach> Coaches => _coaches;
        private List<Coaching.Coach> _coaches = new List<Coaching.Coach>();

        public Coaching.Coach? CoachOf(int teamId) => _coaches.Find(c => c.TeamId == teamId);

        internal void SetCoaches(IReadOnlyList<Coaching.Coach> coaches) => _coaches = new List<Coaching.Coach>(coaches);

        // 팀 방향 (규칙 판 23부터, 팀 Id 순, 오프시즌 시작에 정한다). 옛 리그는 비어 있다
        public IReadOnlyList<Trades.TeamDirection> Directions => _directions;
        private List<Trades.TeamDirection> _directions = new List<Trades.TeamDirection>();

        public Trades.TeamDirection? DirectionOf(int teamId) =>
            _directions.Count == Teams.Count && teamId >= 0 && teamId < _directions.Count ? _directions[teamId] : (Trades.TeamDirection?)null;

        internal void SetDirections(IReadOnlyList<Trades.TeamDirection> directions) => _directions = new List<Trades.TeamDirection>(directions);

        // 끝난 시즌 기록 (순위 화면 지난 시즌 탭). 경기 결과에는 쓰지 않는다
        public List<Seasons.SeasonSummary> SeasonHistory { get; } = new List<Seasons.SeasonSummary>();

        public Team Find(string abbr)
        {
            foreach (Team team in Teams)
            {
                if (team.Identity.Abbr == abbr) return team;
            }
            throw new KeyNotFoundException($"no team with abbr '{abbr}'");
        }

        // 선수가 속한 팀. 없으면 null
        public Team? TeamOf(int playerId)
        {
            foreach (Team team in Teams)
            {
                if (team.Has(playerId)) return team;
            }
            return null;
        }

        // 팀 로스터 또는 FA 풀에서 선수를 찾는다
        public Player? FindPlayer(int playerId)
        {
            foreach (Team team in Teams)
            {
                foreach (Player p in team.Roster)
                {
                    if (p.Id == playerId) return p;
                }
            }
            return _freeAgents.Find(p => p.Id == playerId);
        }

        // 신인·보충 선수용 Id. 리그 안에서 겹치지 않는다
        internal int AllocatePlayerId() => _nextPlayerId++;

        // 저장·불러오기용
        internal int NextPlayerId
        {
            get => _nextPlayerId;
            set => _nextPlayerId = value;
        }

        internal void AddFreeAgent(Player p)
        {
            if (_freeAgents.Exists(x => x.Id == p.Id)) throw new InvalidOperationException($"player {p.Id} is already a free agent");
            _freeAgents.Add(p);
        }

        internal Player RemoveFreeAgent(int playerId)
        {
            int i = _freeAgents.FindIndex(p => p.Id == playerId);
            if (i < 0) throw new InvalidOperationException($"player {playerId} is not a free agent");
            Player p = _freeAgents[i];
            _freeAgents.RemoveAt(i);
            return p;
        }

        // 성장·노화 후 같은 Id의 새 선수 객체로 바꾼다 (팀 로스터 또는 FA 풀)
        internal void ReplacePlayer(Player updated)
        {
            Team? team = TeamOf(updated.Id);
            if (team != null)
            {
                team.Replace(updated);
                return;
            }
            int i = _freeAgents.FindIndex(p => p.Id == updated.Id);
            if (i < 0) throw new InvalidOperationException($"player {updated.Id} is not in this league");
            _freeAgents[i] = updated;
        }
    }
}
