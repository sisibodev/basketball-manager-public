using Basketball.Sim.Finance;
using Basketball.Sim.IO;

namespace Basketball.Sim.Tests.Finance;

public sealed class LeagueRulesTests
{
    [Fact]
    public void ShippedRules_LoadWithOfficialCapNumbers()
    {
        LeagueRules r = TestLeagues.Rules;

        Assert.Equal("2025-26", r.Season);
        Assert.Equal(154_647_000, r.SalaryCap);
        Assert.Equal(187_895_000, r.TaxLine);
        Assert.Equal(195_945_000, r.FirstApron);
        Assert.Equal(207_824_000, r.SecondApron);
        Assert.Equal(30, r.RookieScale.Count);
        Assert.Equal(11, r.MinimumSalaries.Count);
    }

    private static string Json(string capOverride = "154647000", string extra = "") => $$"""
        {
          "season": "test", "salaryCap": {{capOverride}}, "minimumTeamSalary": 100, "taxLine": 200000000,
          "firstApron": 210000000, "secondApron": 220000000,
          "maxSalaryTiers": [{ "minYears": 0, "percentBp": 2500 }],
          "minimumSalaries": [1000000], "rookieScale": [5000000],
          "rookieContract": { "years": 4, "guaranteedYears": 2, "raiseBp": 500 },
          "exceptions": { "nonTaxpayerMle": 1, "taxpayerMle": 1, "roomException": 1, "biAnnual": 1 },
          "contracts": { "maxRaiseBirdBp": 800, "maxRaiseOtherBp": 500, "maxYearsBird": 5, "maxYearsOther": 4, "birdRightsSeasons": 3 },
          "tax": { "bracketSize": 5000000, "ratesBp": [15000], "repeaterRatesBp": [25000], "incrementBp": 5000 },
          "trade": { "buffer": 250000, "smallThreshold": 7500000, "smallMultiplierBp": 20000, "largeThreshold": 29000000,
                     "midAddition": 7500000, "largeMultiplierBp": 12500, "firstApronMatchBp": 10000 },
          "roster": { "min": 13, "max": 15, "offseasonMax": 21 },
          "draft": { "rounds": 2, "lotteryPicks": 4, "lotteryOddsPerMille": [140, 140, 140, 125, 105], "secondRoundYears": 2 },
          "freeAgency": { "rounds": 10, "askingDecayBp": 500, "minAskingBp": 6000 }{{extra}}
        }
        """;

    [Fact]
    public void ValidMinimalRules_Parse()
    {
        LeagueRules r = LeagueRulesLoader.Parse(Json(), "inline");
        Assert.Equal(154_647_000, r.SalaryCap);
    }

    [Fact]
    public void ThresholdsOutOfOrder_AreRejected()
    {
        // 캡이 세금 라인보다 크다
        var ex = Assert.Throws<LeagueRulesException>(() => LeagueRulesLoader.Parse(Json(capOverride: "250000000"), "bad.json"));
        Assert.Contains("bad.json", ex.Message);
        Assert.Contains("taxLine", ex.Message);
    }

    [Fact]
    public void UnknownKey_IsRejected()
    {
        var ex = Assert.Throws<LeagueRulesException>(() => LeagueRulesLoader.Parse(Json(extra: ", \"salaryCapp\": 1"), "typo.json"));
        Assert.Contains("salaryCapp", ex.Message);
    }

    [Fact]
    public void MissingNumericField_IsRejected()
    {
        string json = Json().Replace("\"incrementBp\": 5000", "\"incrementBp2\": 5000").Replace("\"incrementBp2\": 5000", "");
        var ex = Assert.Throws<LeagueRulesException>(() => LeagueRulesLoader.Parse(json.Replace(", }", " }"), "missing.json"));
        Assert.Contains("missing.json", ex.Message);
    }

    [Fact]
    public void TinyTaxBracket_IsRejected()
    {
        string json = Json().Replace("\"bracketSize\": 5000000", "\"bracketSize\": 1");
        var ex = Assert.Throws<LeagueRulesException>(() => LeagueRulesLoader.Parse(json, "inline"));
        Assert.Contains("bracketSize", ex.Message);
    }

    [Fact]
    public void LoadedTables_CannotBeMutatedByCasting()
    {
        LeagueRules r = TestLeagues.Rules;
        Assert.Throws<NotSupportedException>(() => ((IList<long>)r.MinimumSalaries)[0] = 1);

        var c = Contract.WithRaises(10_000_000, 2, 500, ContractKind.Standard);
        Assert.Throws<NotSupportedException>(() => ((IList<long>)c.Salaries)[0] = 1);
    }

    [Fact]
    public void MissingSection_IsRejected()
    {
        string json = Json().Replace("\"freeAgency\": { \"rounds\": 10, \"askingDecayBp\": 500, \"minAskingBp\": 6000 }", "\"season2\": null");
        Assert.Throws<LeagueRulesException>(() => LeagueRulesLoader.Parse(json, "inline"));
    }
}
