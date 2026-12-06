using System;
using System.Collections.Generic;
using Basketball.Sim.Model;

namespace Basketball.Sim.Game
{
    // 선수 한 명의 경기 기록. 시뮬 도중에만 갱신되고 GameResult로 나간 뒤에는 읽기 전용이다
    public sealed class PlayerLine
    {
        internal PlayerLine(Player player)
        {
            Player = player;
        }

        public Player Player { get; }
        public bool Started { get; internal set; }
        public int TimeDs { get; internal set; }
        public int Fgm { get; internal set; }
        public int Fga { get; internal set; }
        public int Tpm { get; internal set; }
        public int Tpa { get; internal set; }
        public int Ftm { get; internal set; }
        public int Fta { get; internal set; }
        public int Orb { get; internal set; }
        public int Drb { get; internal set; }
        public int Ast { get; internal set; }
        public int Stl { get; internal set; }
        public int Blk { get; internal set; }
        public int Tov { get; internal set; }
        public int Pf { get; internal set; }
        public int PlusMinus { get; internal set; }
        public bool Injured { get; internal set; } // 이 경기 중 부상으로 빠졌다
        public bool OutInjured { get; internal set; } // 경기 전부터 부상자 명단에 있어 못 뛰었다

        // 보여 주기 전용 컨디션 (bp, 0 = 기록 없음: 시즌 밖 경기·옛 보관 경기). 시즌이 경기 뒤 반영할 때 채운다.
        // 경기 후 값은 뛴 시간만큼 깎인 직후 (다음 날 회복 전). 시뮬 결과·해시에는 들어가지 않는다
        public int ConditionBeforeBp { get; internal set; }
        public int ConditionAfterBp { get; internal set; }
        public bool HasCondition => ConditionBeforeBp > 0 && ConditionAfterBp > 0;

        public int Points => Fgm * 2 + Tpm + Ftm;
        public int Reb => Orb + Drb;
        public bool Played => TimeDs > 0;

        // 두 자릿수를 찍은 기록 수 (득점·리바운드·어시스트·스틸·블록): 2 더블더블, 3 트리플더블, 4 쿼드러플더블
        public int DoubleDigits => Ten(Points) + Ten(Reb) + Ten(Ast) + Ten(Stl) + Ten(Blk);

        private static int Ten(int value) => value >= 10 ? 1 : 0;
    }

    public sealed class TeamBox
    {
        private readonly List<int> _periodPoints = new List<int>();

        internal TeamBox(Team team, IReadOnlyList<PlayerLine> lines)
        {
            Team = team;
            Lines = lines;
        }

        public Team Team { get; }
        public IReadOnlyList<PlayerLine> Lines { get; }
        public int Possessions { get; internal set; }
        public IReadOnlyList<int> PeriodPoints => _periodPoints;

        // 선발 5명 (슬롯 0 PG ~ 4 C 순서). 재생 화면이 시뮬과 같은 자리에 세운다
        public IReadOnlyList<int> StartingSlots { get; internal set; } = System.Array.Empty<int>();

        public int Points => Sum(l => l.Points);
        // 규칙 판 33: 선수 누구의 기록에도 없는 팀 야투·3점 시도 (빗나간 장거리 버저 헤이브). 팀 합계에만 더한다
        public int TeamFga { get; internal set; }
        public int TeamTpa { get; internal set; }

        public int Fgm => Sum(l => l.Fgm);
        public int Fga => Sum(l => l.Fga) + TeamFga;
        public int Tpm => Sum(l => l.Tpm);
        public int Tpa => Sum(l => l.Tpa) + TeamTpa;
        public int Ftm => Sum(l => l.Ftm);
        public int Fta => Sum(l => l.Fta);
        public int Orb => Sum(l => l.Orb);
        public int Drb => Sum(l => l.Drb);
        public int Ast => Sum(l => l.Ast);
        public int Stl => Sum(l => l.Stl);
        public int Blk => Sum(l => l.Blk);
        public int Tov => Sum(l => l.Tov);
        public int Pf => Sum(l => l.Pf);

        internal void StartPeriod() => _periodPoints.Add(0);

        internal void AddPeriodPoints(int points) => _periodPoints[_periodPoints.Count - 1] += points;

        private int Sum(Func<PlayerLine, int> stat)
        {
            int total = 0;
            foreach (PlayerLine line in Lines)
            {
                total += stat(line);
            }
            return total;
        }
    }
}
