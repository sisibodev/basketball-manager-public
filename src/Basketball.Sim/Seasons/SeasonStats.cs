using System;
using System.Collections.Generic;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 선수 한 명의 시즌 누적 기록 (정규 시즌·플레이오프 각각)
    public sealed partial class PlayerSeasonLine
    {
        internal PlayerSeasonLine(Player player, int teamId)
        {
            Player = player;
            TeamId = teamId;
        }

        public Player Player { get; }
        public int TeamId { get; }
        public int Games { get; private set; }
        public int Starts { get; private set; }
        public int TimeDs { get; private set; }
        public int Points { get; private set; }
        public int Fgm { get; private set; }
        public int Fga { get; private set; }
        public int Tpm { get; private set; }
        public int Tpa { get; private set; }
        public int Ftm { get; private set; }
        public int Fta { get; private set; }
        public int Orb { get; private set; }
        public int Drb { get; private set; }
        public int Ast { get; private set; }
        public int Stl { get; private set; }
        public int Blk { get; private set; }
        public int Tov { get; private set; }
        public int Pf { get; private set; }
        public int PlusMinus { get; private set; }

        public int Reb => Orb + Drb;

        // 세이브용 누계 (이 순서로 저장한다)
        internal int[] Totals() => new[] { Games, Starts, TimeDs, Points, Fgm, Fga, Tpm, Tpa, Ftm, Fta, Orb, Drb, Ast, Stl, Blk, Tov, Pf, PlusMinus };

        private const int TotalCount = 18;

        internal static PlayerSeasonLine FromTotals(Player player, int teamId, IReadOnlyList<int> t)
        {
            if (t.Count != TotalCount) throw new InvalidOperationException($"season line of player {player.Id} has {t.Count} totals, expected {TotalCount}");
            return new PlayerSeasonLine(player, teamId)
            {
                Games = t[0], Starts = t[1], TimeDs = t[2], Points = t[3], Fgm = t[4], Fga = t[5], Tpm = t[6], Tpa = t[7], Ftm = t[8], Fta = t[9],
                Orb = t[10], Drb = t[11], Ast = t[12], Stl = t[13], Blk = t[14], Tov = t[15], Pf = t[16], PlusMinus = t[17],
            };
        }

        internal void Add(PlayerLine l)
        {
            if (!l.Played) return;
            Games++;
            if (l.Started) Starts++;
            TimeDs += l.TimeDs;
            Points += l.Points;
            Fgm += l.Fgm;
            Fga += l.Fga;
            Tpm += l.Tpm;
            Tpa += l.Tpa;
            Ftm += l.Ftm;
            Fta += l.Fta;
            Orb += l.Orb;
            Drb += l.Drb;
            Ast += l.Ast;
            Stl += l.Stl;
            Blk += l.Blk;
            Tov += l.Tov;
            Pf += l.Pf;
            PlusMinus += l.PlusMinus;
        }
    }

    public sealed class SeasonStats
    {
        private readonly Dictionary<int, PlayerSeasonLine> _byPlayer = new Dictionary<int, PlayerSeasonLine>();
        private readonly List<PlayerSeasonLine> _all = new List<PlayerSeasonLine>();

        internal SeasonStats(League league)
        {
            foreach (Team team in league.Teams)
            {
                foreach (Player p in team.Roster)
                {
                    var line = new PlayerSeasonLine(p, team.Id);
                    _byPlayer[p.Id] = line;
                    _all.Add(line);
                }
            }
        }

        // 등록 순서 (시즌 시작 로스터 순서, 이후 새로 뛴 선수 순). 결정론적
        public IReadOnlyList<PlayerSeasonLine> All => _all;

        // 시즌 시작 때 로스터에 없었고 아직 경기에 나오지 않은 선수는 null
        public PlayerSeasonLine? Find(int playerId) => _byPlayer.TryGetValue(playerId, out PlayerSeasonLine? line) ? line : null;

        // 세이브: 등록 순서 그대로, 줄을 만들 때의 선수와 함께. 시즌 시작 리그의 그 선수(startPlayer)와 같으면 선수는 Id만 남긴다
        internal Saves.StatLineSave[] Capture(Func<int, Saves.PlayerSave?> startPlayer)
        {
            var saved = new Saves.StatLineSave[_all.Count];
            for (int i = 0; i < saved.Length; i++)
            {
                PlayerSeasonLine l = _all[i];
                Saves.PlayerSave player = Saves.LeagueSnapshot.Capture(new[] { l.Player })[0];
                bool atStart = Saves.LeagueSnapshot.SamePlayer(player, startPlayer(l.Player.Id));
                saved[i] = new Saves.StatLineSave { PlayerId = l.Player.Id, Player = atStart ? null : player, TeamId = l.TeamId, Totals = l.Totals(), Extras = l.Extras() };
            }
            return saved;
        }

        internal void Load(IReadOnlyList<Saves.StatLineSave> saved, Func<int, Saves.PlayerSave?> startPlayer)
        {
            _byPlayer.Clear();
            _all.Clear();
            foreach (Saves.StatLineSave s in saved)
            {
                Saves.PlayerSave player = s.Player ?? startPlayer(s.PlayerId)
                    ?? throw new InvalidOperationException($"season line of player {s.PlayerId} has no player and the start league does not have one");
                PlayerSeasonLine line = PlayerSeasonLine.FromTotals(Saves.LeagueSnapshot.Restore(new[] { player })[0], s.TeamId, s.Totals);
                line.LoadExtras(s.Extras);
                _byPlayer[line.Player.Id] = line;
                _all.Add(line);
            }
        }

        // day: 일차, round: 플레이오프 라운드 (정규 시즌은 0)
        internal void Add(GameResult result, int day = 0, int round = 0)
        {
            int mvpId = GameSummary.MvpOf(result).Player.Id;
            AddBox(result.Home, result.Away.Team.Id, true, day, round, mvpId);
            AddBox(result.Away, result.Home.Team.Id, false, day, round, mvpId);
        }

        // 시즌 중 새로 들어온 선수는 처음 경기에 나올 때 등록한다. TeamId는 처음 기록한 팀이다
        private void AddBox(TeamBox box, int opponentId, bool home, int day, int round, int mvpId)
        {
            foreach (PlayerLine l in box.Lines)
            {
                if (!_byPlayer.TryGetValue(l.Player.Id, out PlayerSeasonLine? line))
                {
                    line = new PlayerSeasonLine(l.Player, box.Team.Id);
                    _byPlayer[l.Player.Id] = line;
                    _all.Add(line);
                }
                line.Add(l);
                line.AddExtras(l, day, opponentId, home, l.Player.Id == mvpId, round);
            }
        }
    }
}
