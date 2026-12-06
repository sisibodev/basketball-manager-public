namespace Basketball.Sim.Game
{
    // 여러 경기의 팀당 경기 평균. 튜닝 검증(브리프 5.2)과 CLI 리포트에 쓴다. 집계 전용이라 double을 써도 시뮬 결정론과 무관하다
    public sealed class StatsSummary
    {
        private long _points, _possessions, _fgm, _fga, _tpm, _tpa, _ftm, _fta;
        private long _tov, _orb, _drb, _ast, _stl, _blk, _pf;

        public int Games { get; private set; }
        public int HomeWins { get; private set; }
        public int OvertimeGames { get; private set; }
        private int TeamGames => Games * 2;

        public void Add(GameResult r)
        {
            Games++;
            if (r.HomeWon) HomeWins++;
            if (r.Periods > 4) OvertimeGames++;
            AddBox(r.Home);
            AddBox(r.Away);
        }

        public double Points => PerTeamGame(_points);
        public double Possessions => PerTeamGame(_possessions);
        public double Fga => PerTeamGame(_fga);
        public double Tpa => PerTeamGame(_tpa);
        public double Fta => PerTeamGame(_fta);
        public double Turnovers => PerTeamGame(_tov);
        public double OffRebounds => PerTeamGame(_orb);
        public double DefRebounds => PerTeamGame(_drb);
        public double Assists => PerTeamGame(_ast);
        public double Steals => PerTeamGame(_stl);
        public double Blocks => PerTeamGame(_blk);
        public double Fouls => PerTeamGame(_pf);

        public double FgPct => Pct(_fgm, _fga);
        public double ThreePct => Pct(_tpm, _tpa);
        public double FtPct => Pct(_ftm, _fta);
        public double ThreeRate => Pct(_tpa, _fga);
        public double HomeWinPct => Games == 0 ? 0 : 100.0 * HomeWins / Games;

        private void AddBox(TeamBox b)
        {
            _points += b.Points;
            _possessions += b.Possessions;
            _fgm += b.Fgm;
            _fga += b.Fga;
            _tpm += b.Tpm;
            _tpa += b.Tpa;
            _ftm += b.Ftm;
            _fta += b.Fta;
            _tov += b.Tov;
            _orb += b.Orb;
            _drb += b.Drb;
            _ast += b.Ast;
            _stl += b.Stl;
            _blk += b.Blk;
            _pf += b.Pf;
        }

        private double PerTeamGame(long total) => TeamGames == 0 ? 0 : (double)total / TeamGames;

        private static double Pct(long made, long att) => att == 0 ? 0 : 100.0 * made / att;
    }
}
