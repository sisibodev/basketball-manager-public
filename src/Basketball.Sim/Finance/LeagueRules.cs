using System;
using System.Collections.Generic;

namespace Basketball.Sim.Finance
{
    public readonly struct MaxSalaryTier
    {
        public MaxSalaryTier(int minYears, int percentBp)
        {
            MinYears = minYears;
            PercentBp = percentBp;
        }

        public int MinYears { get; }
        public int PercentBp { get; }
    }

    // 샐러리캡 규정 (브리프 9-3: 현실에 가깝게). 수치는 data/rules/*.json에서 읽고, 금액은 달러(long), 비율은 bp.
    // 생성 후 Validate()를 거친 값만 쓴다 (로더가 호출한다). 모든 속성은 init 전용이라 만든 뒤에는 바뀌지 않는다
    public sealed class LeagueRules
    {
        public string Season { get; init; } = string.Empty;

        public long SalaryCap { get; init; }
        public long MinimumTeamSalary { get; init; }
        public long TaxLine { get; init; }
        public long FirstApron { get; init; }
        public long SecondApron { get; init; }

        public IReadOnlyList<MaxSalaryTier> MaxSalaryTiers { get; init; } = Array.Empty<MaxSalaryTier>();
        public IReadOnlyList<long> MinimumSalaries { get; init; } = Array.Empty<long>();
        public IReadOnlyList<long> RookieScale { get; init; } = Array.Empty<long>();
        public int RookieYears { get; init; }
        public int RookieGuaranteedYears { get; init; }
        public int RookieRaiseBp { get; init; }

        public long NonTaxpayerMle { get; init; }
        public long TaxpayerMle { get; init; }
        public long RoomException { get; init; }
        public long BiAnnualException { get; init; }

        public int MaxRaiseBirdBp { get; init; }
        public int MaxRaiseOtherBp { get; init; }
        public int MaxYearsBird { get; init; }
        public int MaxYearsOther { get; init; }
        public int BirdRightsSeasons { get; init; }

        // 슈퍼맥스(지정 베테랑 연장): 소속 팀 재계약 + 프로 minYears년 이상 + 최근 주요 수상이면 연차와 상관없이 캡의 이 비율까지
        public const int DefaultDesignatedVeteranPctBp = 3500;
        public const int DefaultDesignatedVeteranMinYears = 8;
        public int DesignatedVeteranPctBp { get; init; } = DefaultDesignatedVeteranPctBp;
        public int DesignatedVeteranMinYears { get; init; } = DefaultDesignatedVeteranMinYears;

        public long TaxBracketSize { get; init; }
        public IReadOnlyList<int> TaxRatesBp { get; init; } = Array.Empty<int>();
        public IReadOnlyList<int> RepeaterTaxRatesBp { get; init; } = Array.Empty<int>();
        public int TaxRateIncrementBp { get; init; }

        public long TradeBuffer { get; init; }
        public long TradeSmallThreshold { get; init; }
        public int TradeSmallMultiplierBp { get; init; }
        public long TradeLargeThreshold { get; init; }
        public long TradeMidAddition { get; init; }
        public int TradeLargeMultiplierBp { get; init; }
        public int FirstApronMatchBp { get; init; }

        public int MinRoster { get; init; }
        public int MaxRoster { get; init; }
        public int OffseasonMaxRoster { get; init; }

        public int DraftRounds { get; init; }
        public int LotteryPicks { get; init; }
        public IReadOnlyList<int> LotteryOddsPerMille { get; init; } = Array.Empty<int>();
        public int SecondRoundYears { get; init; }

        public int FreeAgencyRounds { get; init; }
        public int AskingDecayBp { get; init; }
        public int MinAskingBp { get; init; }

        public const long MinTaxBracketSize = 1_000_000; // 너무 작은 구간은 세금 계산 루프를 폭증시킨다
        public const int MaxRaiseBp = 5000;

        // 값 범위와 값 사이의 관계를 확인한다. 문제가 있으면 LeagueRulesException
        public LeagueRules Validate()
        {
            ValidateThresholds();
            ValidateSalaryTables();
            ValidateContracts();
            ValidateTaxAndTrade();
            Require(MinRoster >= 8 && MinRoster <= MaxRoster && MaxRoster <= Model.Team.MaxRoster,
                $"roster must satisfy 8 <= min <= max <= {Model.Team.MaxRoster}");
            Require(OffseasonMaxRoster >= MaxRoster && OffseasonMaxRoster <= 30, "roster offseasonMax must be between max and 30");
            ValidateDraftAndFreeAgency();
            return this;
        }

        private void ValidateDraftAndFreeAgency()
        {
            Require(DraftRounds >= 1 && DraftRounds <= 3, "draft rounds must be 1-3");
            Require(LotteryPicks >= 0 && LotteryOddsPerMille.Count >= LotteryPicks, "draft lotteryOddsPerMille must cover lotteryPicks");
            foreach (int odds in LotteryOddsPerMille) Require(odds > 0, "draft lotteryOddsPerMille must be positive");
            Require(SecondRoundYears >= 1 && SecondRoundYears <= MaxYearsOther, "draft secondRoundYears must be 1..maxYearsOther");
            Require(FreeAgencyRounds >= 1 && FreeAgencyRounds <= 30, "freeAgency rounds must be 1-30");
            Require(AskingDecayBp >= 0 && AskingDecayBp <= 5000, "freeAgency askingDecayBp must be 0-5000");
            Require(MinAskingBp >= 1000 && MinAskingBp <= 10000, "freeAgency minAskingBp must be 1000-10000");
        }

        private void ValidateThresholds()
        {
            Require(SalaryCap > 0, "salaryCap must be positive");
            Require(MinimumTeamSalary > 0 && MinimumTeamSalary <= SalaryCap, "minimumTeamSalary must be in (0, salaryCap]");
            Require(SalaryCap < TaxLine && TaxLine < FirstApron && FirstApron < SecondApron,
                "must satisfy salaryCap < taxLine < firstApron < secondApron");
            Require(NonTaxpayerMle >= 0 && TaxpayerMle >= 0 && RoomException >= 0 && BiAnnualException >= 0,
                "exceptions must not be negative");
        }

        private void ValidateSalaryTables()
        {
            Require(MaxSalaryTiers.Count > 0 && MaxSalaryTiers[0].MinYears == 0, "maxSalaryTiers must start at minYears 0");
            for (int i = 0; i < MaxSalaryTiers.Count; i++)
            {
                Require(MaxSalaryTiers[i].PercentBp > 0 && MaxSalaryTiers[i].PercentBp <= 10000, "maxSalaryTiers percentBp must be 1-10000");
                if (i > 0) Require(MaxSalaryTiers[i].MinYears > MaxSalaryTiers[i - 1].MinYears, "maxSalaryTiers must be sorted by minYears");
            }
            Require(MinimumSalaries.Count > 0, "minimumSalaries must not be empty");
            for (int i = 0; i < MinimumSalaries.Count; i++)
            {
                Require(MinimumSalaries[i] > 0, "minimumSalaries must be positive");
                if (i > 0) Require(MinimumSalaries[i] >= MinimumSalaries[i - 1], "minimumSalaries must not decrease with years");
            }
            Require(RookieScale.Count > 0, "rookieScale must not be empty");
            foreach (long s in RookieScale) Require(s > 0, "rookieScale values must be positive");
        }

        private void ValidateContracts()
        {
            Require(RookieGuaranteedYears >= 1 && RookieYears >= RookieGuaranteedYears && RookieYears <= MaxYearsBird,
                "rookieContract must satisfy 1 <= guaranteedYears <= years <= maxYearsBird");
            Require(MaxYearsOther >= 1 && MaxYearsBird >= MaxYearsOther, "contracts must satisfy 1 <= maxYearsOther <= maxYearsBird");
            Require(InRange(RookieRaiseBp, 0, MaxRaiseBp) && InRange(MaxRaiseOtherBp, 0, MaxRaiseBp) && InRange(MaxRaiseBirdBp, 0, MaxRaiseBp),
                $"raises must be 0-{MaxRaiseBp} bp");
            Require(BirdRightsSeasons >= 1, "birdRightsSeasons must be >= 1");
            Require(InRange(DesignatedVeteranPctBp, 1, 10000), "contracts designatedVeteranPctBp must be 1-10000");
            Require(DesignatedVeteranMinYears >= 0, "contracts designatedVeteranMinYears must not be negative");
        }

        private void ValidateTaxAndTrade()
        {
            Require(TaxBracketSize >= MinTaxBracketSize, $"tax bracketSize must be at least {MinTaxBracketSize}");
            Require(TaxRatesBp.Count > 0 && RepeaterTaxRatesBp.Count > 0, "tax rates must not be empty");
            foreach (int rate in TaxRatesBp) Require(rate > 0, "tax ratesBp must be positive");
            foreach (int rate in RepeaterTaxRatesBp) Require(rate > 0, "tax repeaterRatesBp must be positive");
            Require(TaxRateIncrementBp >= 0, "tax incrementBp must not be negative");

            Require(TradeBuffer >= 0 && TradeMidAddition >= 0, "trade buffer and midAddition must not be negative");
            Require(TradeSmallThreshold > 0 && TradeSmallThreshold < TradeLargeThreshold, "trade must satisfy 0 < smallThreshold < largeThreshold");
            Require(TradeSmallMultiplierBp >= 10000 && TradeLargeMultiplierBp >= 10000, "trade multipliers must be >= 10000 bp (100%)");
            Require(InRange(FirstApronMatchBp, 1, 20000), "trade firstApronMatchBp must be 1-20000");
        }

        private static bool InRange(int v, int min, int max) => v >= min && v <= max;

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new LeagueRulesException(message);
        }
    }

    public sealed class LeagueRulesException : Exception
    {
        public LeagueRulesException(string message)
            : base(message)
        {
        }
    }
}
