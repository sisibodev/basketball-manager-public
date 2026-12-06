using System;
using System.Collections.Generic;
using Basketball.Sim.Core;

namespace Basketball.Sim.Seasons
{
    public readonly struct ScheduledGame
    {
        public ScheduledGame(int number, int day, int homeId, int awayId)
        {
            Number = number;
            Day = day;
            HomeId = homeId;
            AwayId = awayId;
        }

        public int Number { get; }  // 시즌 내 경기 번호 (날짜순, 0부터)
        public int Day { get; }     // 시즌 시작부터의 날짜 (0부터)
        public int HomeId { get; }  // Team.Id
        public int AwayId { get; }
    }

    // 치른 경기 점수 (홈, 원정)
    public readonly struct GameScore : IEquatable<GameScore>
    {
        public GameScore(int home, int away)
        {
            Home = home;
            Away = away;
        }

        public int Home { get; }
        public int Away { get; }

        public bool Equals(GameScore other) => Home == other.Home && Away == other.Away;
        public override bool Equals(object? obj) => obj is GameScore other && Equals(other);
        public override int GetHashCode() => Home * 397 ^ Away;
    }

    // 정규 시즌 일정. 서클 방식 라운드로빈을 반복해 모든 팀이 같은 경기 수를 치르고,
    // 상대는 고르게 돈다. 라운드 r의 각 경기는 2r일 또는 2r+1일에 열려 휴식일이 0~2일로 섞인다 (백투백 발생).
    // 홀수 팀 리그(1990~95년 27팀, 1995~2004년 29팀)는 가상의 "쉬는 자리"를 하나 더해 짝수로 돌린다:
    // 그 자리와 짝이 된 팀이 그 라운드를 쉰다 (아래 ByeRounds)
    public static class ScheduleGenerator
    {
        private const int ByeSlot = -1;   // 홀수 리그의 가상 팀 (여기와 짝이 되면 그 라운드는 쉰다)

        // breakDays: 정규 시즌 절반 지점(뒤쪽 라운드 앞)에 끼우는 휴식일 수 (겨울 훈련). 무작위 값은 휴식기와 상관없이 같다.
        // 짝수 팀은 라운드 수 = gamesPerTeam이라 휴식기는 gamesPerTeam/2 라운드 앞이고, 홀수 팀은 쉬는 라운드가 끼어 라운드가 더 많다
        public static IReadOnlyList<ScheduledGame> Generate(int teamCount, int gamesPerTeam, Rng rng, int breakDays = 0)
        {
            if (breakDays < 0) throw new ArgumentOutOfRangeException(nameof(breakDays), breakDays, "must be >= 0");
            if (teamCount < 2) throw new ArgumentException($"season needs at least 2 teams, got {teamCount}", nameof(teamCount));
            if (gamesPerTeam < 1) throw new ArgumentOutOfRangeException(nameof(gamesPerTeam), gamesPerTeam, "must be >= 1");
            bool hasBye = teamCount % 2 != 0;
            if (hasBye && gamesPerTeam % 2 != 0)
            {
                // 경기 수 합(팀 수 × 경기 수)이 홀수면 모든 팀이 같은 수를 치를 수 없다
                throw new ArgumentException($"an odd number of teams ({teamCount}) needs an even number of games per team, got {gamesPerTeam}", nameof(gamesPerTeam));
            }

            int[] order = hasBye ? WithByeSlot(ShuffledTeams(teamCount, rng)) : ShuffledTeams(teamCount, rng);
            List<(int a, int b)>[] rounds = hasBye ? ByeRounds(order, teamCount, gamesPerTeam) : FullRounds(order, gamesPerTeam);

            var homeCount = new int[teamCount];
            var lastHost = new int[teamCount, teamCount];
            for (int a = 0; a < teamCount; a++)
                for (int b = 0; b < teamCount; b++)
                    lastHost[a, b] = -1;

            int[,]? meetings = hasBye ? CountMeetings(rounds, teamCount) : null;
            var oddLead = new int[teamCount];
            var games = new List<ScheduledGame>(teamCount * gamesPerTeam / 2);
            for (int round = 0; round < rounds.Length; round++)
            {
                foreach ((int a, int b) in rounds[round])
                {
                    int home = meetings == null
                        ? ChooseHost(a, b, homeCount, lastHost, rng)
                        : ChooseHostWithByes(a, b, homeCount, lastHost, meetings, oddLead, rng);
                    int away = home == a ? b : a;
                    homeCount[home]++;
                    lastHost[a, b] = home;
                    lastHost[b, a] = home;
                    int day = round * 2 + rng.NextInt(2) + (round >= rounds.Length / 2 ? breakDays : 0);
                    games.Add(new ScheduledGame(0, day, home, away));
                }
            }
            return Renumber(games);
        }

        // 짝수 팀: 라운드마다 모든 팀이 한 번씩, gamesPerTeam 라운드
        private static List<(int a, int b)>[] FullRounds(int[] order, int gamesPerTeam)
        {
            int n = order.Length;
            var rounds = new List<(int a, int b)>[gamesPerTeam];
            for (int round = 0; round < gamesPerTeam; round++)
            {
                int[] slots = CircleRound(order, round % (n - 1));
                rounds[round] = new List<(int a, int b)>(n / 2);
                for (int i = 0; i < n / 2; i++) rounds[round].Add((slots[i], slots[n - 1 - i]));
            }
            return rounds;
        }

        // 홀수 팀 (쉬는 자리 방식). 쉬는 자리를 0번(고정 자리)에 두면 라운드마다 쉬는 팀이 한 칸씩 돌아
        // teamCount 라운드(한 바퀴)에 모든 팀이 한 번씩 쉬고 teamCount-1 경기를 치른다.
        // gamesPerTeam이 teamCount-1의 배수가 아니면(예: 27팀 82경기 = 26×3+4) 바퀴를 다 채운 뒤 몇 라운드를 더 돌려야 하는데,
        // 그 마지막 조각에서 쉰 팀은 딱 맞고 안 쉰 팀은 한 경기씩 많다. 그래서:
        //   1) 모든 팀이 gamesPerTeam 이상이 될 때까지 라운드를 돌린다 (쉬는 횟수는 팀끼리 많아야 1 차이라 넘치는 팀은 정확히 1경기)
        //   2) 넘치는 팀끼리의 경기를 하나씩 빼 짝을 맞춘다 (넘치는 팀 수는 짝수: 팀 수 × 경기 수가 짝수이므로).
        //      뺄 경기는 그 두 팀이 가장 많이 만난 짝(보통 마지막 조각에서 한 번 더 만난 짝)의 가장 늦은 경기를 고른다 → 상대별 맞대결 수 차이가 커지지 않는다
        // 홈·원정은 뺀 뒤 남은 경기로 짝수 팀과 똑같이 정한다 (같은 상대와 번갈아, 첫 대결은 홈이 적은 쪽).
        // 빼는 경기 고르기는 무작위를 쓰지 않으므로 무작위 값 순서는 셔플 → 경기마다 (홈, 날짜)로 짝수 팀과 같은 규칙이다
        private static List<(int a, int b)>[] ByeRounds(int[] order, int teamCount, int gamesPerTeam)
        {
            int n = order.Length;   // teamCount + 1 (쉬는 자리 포함)
            var played = new int[teamCount];
            var rounds = new List<List<(int a, int b)>>();
            while (Min(played) < gamesPerTeam)
            {
                int[] slots = CircleRound(order, rounds.Count % (n - 1));
                var pairs = new List<(int a, int b)>(n / 2);
                for (int i = 0; i < n / 2; i++)
                {
                    int a = slots[i];
                    int b = slots[n - 1 - i];
                    if (a == ByeSlot || b == ByeSlot) continue;
                    pairs.Add((a, b));
                    played[a]++;
                    played[b]++;
                }
                rounds.Add(pairs);
            }

            var surplus = new int[teamCount];
            for (int t = 0; t < teamCount; t++) surplus[t] = played[t] - gamesPerTeam;
            HashSet<(int round, int index)> dropped = ChooseDrops(rounds, surplus);

            var result = new List<(int a, int b)>[rounds.Count];
            for (int r = 0; r < rounds.Count; r++)
            {
                result[r] = new List<(int a, int b)>(rounds[r].Count);
                for (int i = 0; i < rounds[r].Count; i++)
                {
                    if (!dropped.Contains((r, i))) result[r].Add(rounds[r][i]);
                }
            }
            return result;
        }

        // 넘치는 팀마다 넘친 수만큼 경기를 뺀다 (양쪽 팀 모두 넘치는 경기만). 같은 입력이면 항상 같은 경기를 고른다
        private static HashSet<(int round, int index)> ChooseDrops(List<List<(int a, int b)>> rounds, int[] surplus)
        {
            int teamCount = surplus.Length;
            var meetings = new int[teamCount, teamCount];
            var candidates = new List<(int round, int index, int a, int b)>();
            for (int r = 0; r < rounds.Count; r++)
            {
                for (int i = 0; i < rounds[r].Count; i++)
                {
                    (int a, int b) = rounds[r][i];
                    meetings[a, b]++;
                    meetings[b, a]++;
                    if (surplus[a] > 0 && surplus[b] > 0) candidates.Add((r, i, a, b));
                }
            }
            // 많이 만난 짝 먼저, 같으면 늦은 라운드 먼저
            candidates.Sort((x, y) =>
            {
                int byMeetings = meetings[y.a, y.b].CompareTo(meetings[x.a, x.b]);
                if (byMeetings != 0) return byMeetings;
                return x.round != y.round ? y.round.CompareTo(x.round) : x.index.CompareTo(y.index);
            });

            var left = (int[])surplus.Clone();
            var dropped = new HashSet<(int round, int index)>();
            if (!TryDrop(candidates, left, dropped))
            {
                throw new InvalidOperationException("could not balance the odd-team schedule");
            }
            return dropped;
        }

        // 아직 넘치는 가장 작은 번호 팀부터 짝을 찾는 되추적 (팀이 서른 안팎이라 사실상 바로 끝난다)
        private static bool TryDrop(List<(int round, int index, int a, int b)> candidates, int[] left, HashSet<(int round, int index)> dropped)
        {
            int team = Array.FindIndex(left, s => s > 0);
            if (team < 0) return true;
            foreach (var c in candidates)
            {
                if (c.a != team && c.b != team) continue;
                int other = c.a == team ? c.b : c.a;
                if (left[other] <= 0 || dropped.Contains((c.round, c.index))) continue;
                dropped.Add((c.round, c.index));
                left[team]--;
                left[other]--;
                if (TryDrop(candidates, left, dropped)) return true;
                left[team]++;
                left[other]++;
                dropped.Remove((c.round, c.index));
            }
            return false;
        }

        private static int Min(int[] values)
        {
            int min = int.MaxValue;
            foreach (int v in values) min = Math.Min(min, v);
            return min;
        }

        // 쉬는 자리를 고정 자리(0번)에 두고 실제 팀은 그 뒤로
        private static int[] WithByeSlot(int[] teams)
        {
            var order = new int[teams.Length + 1];
            order[0] = ByeSlot;
            Array.Copy(teams, 0, order, 1, teams.Length);
            return order;
        }

        // 같은 상대와는 홈·원정을 번갈아 하고, 첫 대결이면 홈 경기가 적은 쪽이 홈
        private static int ChooseHost(int a, int b, int[] homeCount, int[,] lastHost, Rng rng)
        {
            int last = lastHost[a, b];
            if (last >= 0) return last == a ? b : a;
            if (homeCount[a] != homeCount[b]) return homeCount[a] < homeCount[b] ? a : b;
            return rng.Chance(Bp.Scale / 2) ? a : b;
        }

        // 홀수 팀: 번갈아 하면 만남 수가 짝수인 짝은 홈·원정이 같고, 홀수인 짝만 첫 홈 팀이 한 번 더 홈이다.
        // 그래서 시즌 전체 홈 수는 "홀수 짝에서 먼저 홈을 잡은 수"로 정해진다. 짝수 팀은 바퀴 수와 마지막 조각이
        // 맞물려 홈 수 기준만으로 고르게 되지만, 쉬는 라운드가 끼면 어긋나므로 홀수 짝의 첫 홈은 그 우위(oddLead)가 적은 쪽에 준다
        private static int ChooseHostWithByes(int a, int b, int[] homeCount, int[,] lastHost, int[,] meetings, int[] oddLead, Rng rng)
        {
            if (lastHost[a, b] >= 0 || meetings[a, b] % 2 == 0) return ChooseHost(a, b, homeCount, lastHost, rng);
            int host = oddLead[a] != oddLead[b] ? (oddLead[a] < oddLead[b] ? a : b) : ChooseHost(a, b, homeCount, lastHost, rng);
            oddLead[host]++;
            oddLead[host == a ? b : a]--;
            return host;
        }

        private static int[,] CountMeetings(List<(int a, int b)>[] rounds, int teamCount)
        {
            var meetings = new int[teamCount, teamCount];
            foreach (List<(int a, int b)> round in rounds)
            {
                foreach ((int a, int b) in round)
                {
                    meetings[a, b]++;
                    meetings[b, a]++;
                }
            }
            return meetings;
        }

        // 0번 자리를 고정하고 나머지를 회전시키는 서클 방식
        private static int[] CircleRound(int[] order, int k)
        {
            int n = order.Length;
            var slots = new int[n];
            slots[0] = order[0];
            for (int i = 1; i < n; i++)
            {
                slots[i] = order[1 + (i - 1 + k) % (n - 1)];
            }
            return slots;
        }

        private static int[] ShuffledTeams(int n, Rng rng)
        {
            var order = new int[n];
            for (int i = 0; i < n; i++) order[i] = i;
            for (int i = n - 1; i > 0; i--)
            {
                int j = rng.NextInt(i + 1);
                (order[i], order[j]) = (order[j], order[i]);
            }
            return order;
        }

        // 날짜 → 원래 생성 순서로 안정 정렬한 뒤 경기 번호를 매긴다
        private static IReadOnlyList<ScheduledGame> Renumber(List<ScheduledGame> games)
        {
            var indexed = new List<(ScheduledGame g, int i)>(games.Count);
            for (int i = 0; i < games.Count; i++) indexed.Add((games[i], i));
            indexed.Sort((x, y) => x.g.Day != y.g.Day ? x.g.Day.CompareTo(y.g.Day) : x.i.CompareTo(y.i));

            var result = new ScheduledGame[indexed.Count];
            for (int n = 0; n < indexed.Count; n++)
            {
                ScheduledGame g = indexed[n].g;
                result[n] = new ScheduledGame(n, g.Day, g.HomeId, g.AwayId);
            }
            return result;
        }
    }
}
