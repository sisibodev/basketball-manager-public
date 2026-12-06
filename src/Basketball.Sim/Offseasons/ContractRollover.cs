using System;
using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Finance;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Offseasons
{
    // FA 시장에 나온 선수와 요구 조건
    public sealed class FreeAgentInfo
    {
        public FreeAgentInfo(Player player, int previousTeamId, int birdTeamId, long asking, int askingYears, int previousTenure = 0,
            int morale = Seasons.Morale.Neutral)
        {
            Player = player;
            PreviousTeamId = previousTeamId;
            BirdTeamId = birdTeamId;
            Asking = asking;
            AskingYears = askingYears;
            PreviousTenure = previousTenure;
            Morale = morale;
        }

        public int Morale { get; }          // 지난 시즌이 끝날 때 사기 (원소속 팀 재계약 의향)

        public Player Player { get; }
        public int PreviousTeamId { get; }  // -1 = 없음 (미지명 신인 등)
        public int BirdTeamId { get; }      // 버드 권리로 캡을 넘겨 재계약할 수 있는 팀. -1 = 없음
        public int PreviousTenure { get; }  // 직전 팀에서 뛴 시즌 수 (재계약하면 이어진다)
        public long Asking { get; }         // 최초 요구 첫해 연봉
        public int AskingYears { get; }
    }

    // 선수의 시장 가격: 시장 가치 연봉에 나이 감가, 최소 연봉 이상
    public static class FreeAgentPricing
    {
        private const int DeclineStartAge = 30;
        private const int DeclinePerYearPct = 10;
        private const int MinPct = 40;

        public static long Asking(Player p, LeagueRules r)
        {
            long fair = SalaryScale.FairSalary(p, r);
            if (p.Age > DeclineStartAge)
            {
                int pct = Math.Max(MinPct, 100 - (p.Age - DeclineStartAge) * DeclinePerYearPct);
                fair = fair * pct / 100;
            }
            return Math.Max(CapMath.MinSalary(r, p.YearsPro), Contract.RoundToThousand(fair));
        }

        // byAbility (규칙 판 34): 나이 + 실력. 스타(화면 종합 85+)는 27~29세 4년 · 30~32세 3년 · 33~34세 2년.
        // 35세부터는 누구나 1년 단위 (해마다 은퇴를 고른다). 그 전 판은 나이만 본다
        public static int AskingYears(Player p, bool byAbility = false)
        {
            if (p.Age <= 26) return 4;
            if (p.Age <= 29) return byAbility && p.DisplayOvr >= StarOvr ? 4 : 3;
            if (p.Age <= 32) return byAbility && p.DisplayOvr >= StarOvr ? 3 : 2;
            if (byAbility && p.Age <= 34 && p.DisplayOvr >= StarOvr) return 2;
            return 1;
        }

        private const int StarOvr = 85;

        public static FreeAgentInfo Unattached(Player p, LeagueRules r) =>
            new FreeAgentInfo(p, -1, -1, Asking(p, r), AskingYears(p));
    }

    // 다음 해 옵션이 걸린 계약
    public sealed class OptionDecision
    {
        internal OptionDecision(int teamId, Player player, Contract contract)
        {
            TeamId = teamId;
            Player = player;
            Contract = contract;
        }

        public int TeamId { get; }
        public Player Player { get; }
        public Contract Contract { get; }
        public ContractOption Kind => Contract.FinalYearOption;
        public long OptionSalary => Contract.Salaries[Contract.YearsRemaining - 1];
        public bool? Exercised { get; internal set; } // null = 아직 결정 안 함
    }

    // 시즌이 끝난 뒤 계약 1년 넘기기: 옵션 → 만료 선수 FA 풀로 → 나머지 계약 1년 차감, 소속 연차 +1, 데드 머니 차감
    internal static class ContractRollover
    {
        private const int PlayerOptOutPct = 110;  // 시장 가격이 옵션 연봉의 110%를 넘으면 플레이어 옵션을 거절하고 FA로
        private const int TeamDeclinePct = 125;   // 옵션 연봉이 시장 가격의 125%를 넘으면 AI 팀은 팀 옵션을 거절

        // 다음 시즌이 옵션 해인 계약들 (남은 2년 중 마지막 해에 옵션)
        public static List<OptionDecision> PendingOptions(League league)
        {
            var list = new List<OptionDecision>();
            foreach (Team t in league.Teams)
            {
                foreach (Player p in t.Roster)
                {
                    Contract? c = league.Contracts.Of(p.Id);
                    if (c != null && c.YearsRemaining == 2 && c.FinalYearOption != ContractOption.None)
                    {
                        list.Add(new OptionDecision(t.Id, p, c));
                    }
                }
            }
            return list;
        }

        // 선수(플레이어 옵션)와 AI 팀(팀 옵션)의 기본 판단
        public static bool AutoExercise(OptionDecision d, LeagueRules r)
        {
            long market = FreeAgentPricing.Asking(d.Player, r);
            return d.Kind == ContractOption.Player
                ? market * 100 <= d.OptionSalary * PlayerOptOutPct
                : d.OptionSalary * 100 <= market * TeamDeclinePct;
        }

        // 옵션 결정을 반영하고 계약을 다음 시즌으로 넘긴다. FA가 된 선수 목록을 돌려준다
        // moraleOf: 선수 Id → 시즌 말 사기 (없으면 보통)
        public static List<FreeAgentInfo> Apply(League league, IReadOnlyList<OptionDecision> options, List<string> news,
            Func<int, int>? moraleOf = null, bool abilityYears = false)
        {
            LeagueRules r = league.Rules!;
            var declined = new HashSet<int>();
            foreach (OptionDecision d in options)
            {
                if (d.Exercised == false)
                {
                    declined.Add(d.Player.Id);
                    string who = d.Kind == ContractOption.Player ? "opted out of" : "had a team option declined on";
                    news.Add($"{league.Teams[d.TeamId].Identity.Abbr}: {d.Player.Name} {who} {Money(d.OptionSalary)}");
                }
            }

            // 사기는 로스터 순위를 보므로 선수가 빠지기 전에 모두 구해 둔다
            var morale = new Dictionary<int, int>();
            foreach (Team t in league.Teams)
            {
                foreach (Player p in t.Roster) morale[p.Id] = moraleOf?.Invoke(p.Id) ?? Seasons.Morale.Neutral;
            }

            var freeAgents = new List<FreeAgentInfo>();
            foreach (Team t in league.Teams)
            {
                foreach (Player p in new List<Player>(t.Roster))
                {
                    Contract? c = league.Contracts.Of(p.Id);
                    if (c == null) continue;
                    Contract? next = declined.Contains(p.Id) ? null : c.Advance();
                    if (next == null)
                    {
                        freeAgents.Add(Expire(league, t, p, r, morale[p.Id], abilityYears));
                        continue;
                    }
                    league.Contracts.Set(p.Id, next, league.Contracts.SeasonsWithTeam(p.Id) + 1);
                }
            }
            league.Contracts.AdvanceDeadMoney(TeamIds(league));
            return freeAgents;
        }

        private static FreeAgentInfo Expire(League league, Team team, Player p, LeagueRules r, int morale, bool abilityYears)
        {
            int tenure = league.Contracts.SeasonsWithTeam(p.Id) + 1; // 방금 끝난 시즌 포함
            league.Contracts.Remove(p.Id);
            team.Remove(p.Id);
            league.AddFreeAgent(p);
            int birdTeam = tenure >= r.BirdRightsSeasons ? team.Id : -1;
            return new FreeAgentInfo(p, team.Id, birdTeam, FreeAgentPricing.Asking(p, r), FreeAgentPricing.AskingYears(p, abilityYears), tenure, morale);
        }

        private static IEnumerable<int> TeamIds(League league)
        {
            foreach (Team t in league.Teams) yield return t.Id;
        }

        internal static string Money(long dollars) =>
            string.Format(System.Globalization.CultureInfo.InvariantCulture, "${0:0.0}M", dollars / 1_000_000.0);
    }
}
