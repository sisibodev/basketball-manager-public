using System;
using System.Collections.Generic;
using System.Linq;

namespace Basketball.Sim.Finance
{
    // data/rules/*.json의 모양 그대로인 문서. JSON 라이브러리는 쓰지 않는다:
    // .NET 쪽(System.Text.Json)과 Unity 쪽(Newtonsoft)이 각자 이 클래스로 읽고 Map으로 LeagueRules를 만든다.
    // 필수 숫자는 nullable로 받아 빠졌을 때 이름을 넣어 알린다
    public sealed class RulesDocument
    {
        public string? Season { get; set; }
        public long? SalaryCap { get; set; }
        public long? MinimumTeamSalary { get; set; }
        public long? TaxLine { get; set; }
        public long? FirstApron { get; set; }
        public long? SecondApron { get; set; }
        public List<RulesTierDocument?>? MaxSalaryTiers { get; set; }
        public List<long>? MinimumSalaries { get; set; }
        public List<long>? RookieScale { get; set; }
        public RulesRookieDocument? RookieContract { get; set; }
        public RulesExceptionsDocument? Exceptions { get; set; }
        public RulesContractsDocument? Contracts { get; set; }
        public RulesTaxDocument? Tax { get; set; }
        public RulesTradeDocument? Trade { get; set; }
        public RulesRosterDocument? Roster { get; set; }
        public RulesDraftDocument? Draft { get; set; }
        public RulesFreeAgencyDocument? FreeAgency { get; set; }

        // 검증 실패는 LeagueRulesException (파일 이름은 호출자가 붙인다)
        public LeagueRules Map()
        {
            RulesRookieDocument rookie = Section(RookieContract, "rookieContract");
            RulesExceptionsDocument ex = Section(Exceptions, "exceptions");
            RulesContractsDocument c = Section(Contracts, "contracts");
            RulesTaxDocument tax = Section(Tax, "tax");
            RulesTradeDocument trade = Section(Trade, "trade");
            RulesRosterDocument roster = Section(Roster, "roster");
            RulesDraftDocument draft = Section(Draft, "draft");
            RulesFreeAgencyDocument fa = Section(FreeAgency, "freeAgency");

            return new LeagueRules
            {
                Season = Season ?? string.Empty,
                SalaryCap = Req(SalaryCap, "salaryCap"),
                MinimumTeamSalary = Req(MinimumTeamSalary, "minimumTeamSalary"),
                TaxLine = Req(TaxLine, "taxLine"),
                FirstApron = Req(FirstApron, "firstApron"),
                SecondApron = Req(SecondApron, "secondApron"),
                MaxSalaryTiers = Array.AsReadOnly((MaxSalaryTiers ?? new List<RulesTierDocument?>()).Select((t, i) => t == null
                    ? throw new LeagueRulesException($"maxSalaryTiers[{i}] is null")
                    : new MaxSalaryTier(Req(t.MinYears, $"maxSalaryTiers[{i}].minYears"), Req(t.PercentBp, $"maxSalaryTiers[{i}].percentBp"))).ToArray()),
                MinimumSalaries = ReadOnly(MinimumSalaries),
                RookieScale = ReadOnly(RookieScale),
                RookieYears = Req(rookie.Years, "rookieContract.years"),
                RookieGuaranteedYears = Req(rookie.GuaranteedYears, "rookieContract.guaranteedYears"),
                RookieRaiseBp = Req(rookie.RaiseBp, "rookieContract.raiseBp"),
                NonTaxpayerMle = Req(ex.NonTaxpayerMle, "exceptions.nonTaxpayerMle"),
                TaxpayerMle = Req(ex.TaxpayerMle, "exceptions.taxpayerMle"),
                RoomException = Req(ex.RoomException, "exceptions.roomException"),
                BiAnnualException = Req(ex.BiAnnual, "exceptions.biAnnual"),
                MaxRaiseBirdBp = Req(c.MaxRaiseBirdBp, "contracts.maxRaiseBirdBp"),
                MaxRaiseOtherBp = Req(c.MaxRaiseOtherBp, "contracts.maxRaiseOtherBp"),
                MaxYearsBird = Req(c.MaxYearsBird, "contracts.maxYearsBird"),
                MaxYearsOther = Req(c.MaxYearsOther, "contracts.maxYearsOther"),
                BirdRightsSeasons = Req(c.BirdRightsSeasons, "contracts.birdRightsSeasons"),
                DesignatedVeteranPctBp = c.DesignatedVeteranPctBp ?? LeagueRules.DefaultDesignatedVeteranPctBp,   // 이 항목 전의 규정 파일은 기본값
                DesignatedVeteranMinYears = c.DesignatedVeteranMinYears ?? LeagueRules.DefaultDesignatedVeteranMinYears,
                TaxBracketSize = Req(tax.BracketSize, "tax.bracketSize"),
                TaxRatesBp = ReadOnly(tax.RatesBp),
                RepeaterTaxRatesBp = ReadOnly(tax.RepeaterRatesBp),
                TaxRateIncrementBp = Req(tax.IncrementBp, "tax.incrementBp"),
                TradeBuffer = Req(trade.Buffer, "trade.buffer"),
                TradeSmallThreshold = Req(trade.SmallThreshold, "trade.smallThreshold"),
                TradeSmallMultiplierBp = Req(trade.SmallMultiplierBp, "trade.smallMultiplierBp"),
                TradeLargeThreshold = Req(trade.LargeThreshold, "trade.largeThreshold"),
                TradeMidAddition = Req(trade.MidAddition, "trade.midAddition"),
                TradeLargeMultiplierBp = Req(trade.LargeMultiplierBp, "trade.largeMultiplierBp"),
                FirstApronMatchBp = Req(trade.FirstApronMatchBp, "trade.firstApronMatchBp"),
                MinRoster = Req(roster.Min, "roster.min"),
                MaxRoster = Req(roster.Max, "roster.max"),
                OffseasonMaxRoster = Req(roster.OffseasonMax, "roster.offseasonMax"),
                DraftRounds = Req(draft.Rounds, "draft.rounds"),
                LotteryPicks = Req(draft.LotteryPicks, "draft.lotteryPicks"),
                LotteryOddsPerMille = ReadOnly(draft.LotteryOddsPerMille),
                SecondRoundYears = Req(draft.SecondRoundYears, "draft.secondRoundYears"),
                FreeAgencyRounds = Req(fa.Rounds, "freeAgency.rounds"),
                AskingDecayBp = Req(fa.AskingDecayBp, "freeAgency.askingDecayBp"),
                MinAskingBp = Req(fa.MinAskingBp, "freeAgency.minAskingBp"),
            }.Validate();
        }

        private static T Section<T>(T? value, string name) where T : class =>
            value ?? throw new LeagueRulesException($"'{name}' section is required");

        private static T Req<T>(T? value, string name) where T : struct =>
            value ?? throw new LeagueRulesException($"'{name}' is required");

        private static IReadOnlyList<T> ReadOnly<T>(List<T>? list) => Array.AsReadOnly((list ?? new List<T>()).ToArray());
    }

    public sealed class RulesTierDocument
    {
        public int? MinYears { get; set; }
        public int? PercentBp { get; set; }
    }

    public sealed class RulesRookieDocument
    {
        public int? Years { get; set; }
        public int? GuaranteedYears { get; set; }
        public int? RaiseBp { get; set; }
    }

    public sealed class RulesExceptionsDocument
    {
        public long? NonTaxpayerMle { get; set; }
        public long? TaxpayerMle { get; set; }
        public long? RoomException { get; set; }
        public long? BiAnnual { get; set; }
    }

    public sealed class RulesContractsDocument
    {
        public int? MaxRaiseBirdBp { get; set; }
        public int? MaxRaiseOtherBp { get; set; }
        public int? MaxYearsBird { get; set; }
        public int? MaxYearsOther { get; set; }
        public int? BirdRightsSeasons { get; set; }
        public int? DesignatedVeteranPctBp { get; set; }     // 없으면 3500 (35%)
        public int? DesignatedVeteranMinYears { get; set; }  // 없으면 8년
    }

    public sealed class RulesTaxDocument
    {
        public long? BracketSize { get; set; }
        public List<int>? RatesBp { get; set; }
        public List<int>? RepeaterRatesBp { get; set; }
        public int? IncrementBp { get; set; }
    }

    public sealed class RulesTradeDocument
    {
        public long? Buffer { get; set; }
        public long? SmallThreshold { get; set; }
        public int? SmallMultiplierBp { get; set; }
        public long? LargeThreshold { get; set; }
        public long? MidAddition { get; set; }
        public int? LargeMultiplierBp { get; set; }
        public int? FirstApronMatchBp { get; set; }
    }

    public sealed class RulesRosterDocument
    {
        public int? Min { get; set; }
        public int? Max { get; set; }
        public int? OffseasonMax { get; set; }
    }

    public sealed class RulesDraftDocument
    {
        public int? Rounds { get; set; }
        public int? LotteryPicks { get; set; }
        public List<int>? LotteryOddsPerMille { get; set; }
        public int? SecondRoundYears { get; set; }
    }

    public sealed class RulesFreeAgencyDocument
    {
        public int? Rounds { get; set; }
        public int? AskingDecayBp { get; set; }
        public int? MinAskingBp { get; set; }
    }
}
