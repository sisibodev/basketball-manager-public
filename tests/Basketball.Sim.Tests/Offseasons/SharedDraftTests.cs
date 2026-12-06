using Basketball.Sim.Core;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Sim.Tests.Offseasons;

// 작업 69: 서버에 올라온 다른 사람의 은퇴 선수가 드래프트에 19세 신인으로 나온다.
// 오프시즌마다 8% · 한 번에 한 명 · 한 리그에 한 번만 · 내가 올린 선수는 안 나온다 · 목록이 비면 아무것도 바뀌지 않는다
public sealed class SharedDraftTests
{
    private const int Seed = 73;
    private const ulong SharedSalt = 19;   // Offseason.SharedDraftSalt

    private static SharedRetiree Shared(string id, string nickname = "파워차", string name = "강도윤") => new SharedRetiree
    {
        Id = id, Nickname = nickname, FirstName = "", LastName = name, Primary = Position.SG, HeightCm = 196,
        Strengths = new[] { RatingId.Three, RatingId.Speed, RatingId.IQ },
        Skills = new[] { (SkillId)0, (SkillId)1, (SkillId)2, (SkillId)3 },
        PeakOvr = 99, Seasons = 19, Mvps = 1, Titles = 2,
    };

    private static SharedRetireePool Pool(params SharedRetiree[] entries) => new SharedRetireePool(entries, Array.Empty<string>());

    private static List<Player> Prospects(League league) => league.Teams[0].Roster.Take(6).ToList();

    // Chance(800)가 맞는 첫 난수 시드
    private static ulong HitSeed()
    {
        for (ulong s = 1; ; s++)
        {
            if (new Rng(s).Chance(SharedDraft.ChanceBp)) return s;
        }
    }

    [Fact]
    public void EmptyPool_ChangesNothing_AndUsesNoPlayerId()
    {
        League league = TestLeagues.Generate(Seed, teamCount: 2);
        List<Player> prospects = Prospects(league);
        int[] before = prospects.Select(p => p.Id).ToArray();
        int nextId = league.NextPlayerId;

        Assert.Null(SharedDraft.TryDraft(league, prospects, SharedRetireePool.Empty, new Rng(HitSeed())));
        Assert.Equal(before, prospects.Select(p => p.Id).ToArray());
        Assert.Equal(nextId, league.NextPlayerId);
        Assert.Empty(league.SharedOrigins);
    }

    [Fact]
    public void Hit_PutsOneRookieFirst_WithTheUploadedName_Age19_Skills_AndTag()
    {
        League league = TestLeagues.Generate(Seed, teamCount: 2);
        List<Player> prospects = Prospects(league);
        int count = prospects.Count;

        Player? rookie = SharedDraft.TryDraft(league, prospects, Pool(Shared("b-1"), Shared("a-1", name: "이서준")), new Rng(HitSeed()));

        Assert.NotNull(rookie);
        Assert.Equal(count, prospects.Count);
        Assert.Same(rookie, prospects[0]);
        Assert.Equal(HallOfFame.RebirthAge, rookie!.Age);
        Assert.Contains(rookie.KoreanName, new[] { "강도윤", "이서준" });
        Assert.Equal(196, rookie.HeightCm);
        Assert.Equal(Position.SG, rookie.Primary);
        Assert.Equal(4, rookie.Skills.Count);
        Assert.True(rookie.Reborn);   // 환생 신인처럼 종합이 낮아도 스킬을 잃지 않는다
        SharedOrigin origin = SharedDraft.OriginOf(league, rookie.Id)!;
        Assert.Equal("파워차의 선수", origin.Tag);
        Assert.Equal(99, origin.PeakOvr);
        Assert.Equal(4, origin.SkillCount);
    }

    [Fact]
    public void SameSeedAndPool_GiveTheSameRookie_WhateverTheServerOrder()
    {
        ulong hit = HitSeed();
        Player Draft(params SharedRetiree[] order)
        {
            League league = TestLeagues.Generate(Seed, teamCount: 2);
            return SharedDraft.TryDraft(league, Prospects(league), Pool(order), new Rng(hit))!;
        }

        Player a = Draft(Shared("x"), Shared("y", name: "이서준"), Shared("z", name: "박지호"));
        Player b = Draft(Shared("z", name: "박지호"), Shared("x"), Shared("y", name: "이서준"));
        Assert.Equal(a.Name, b.Name);
        Assert.Equal(a.Ratings.ToArray(), b.Ratings.ToArray());
        Assert.Equal(a.Potential, b.Potential);
    }

    [Fact]
    public void AMissedRoll_ChangesNothing()
    {
        League league = TestLeagues.Generate(Seed, teamCount: 2);
        ulong miss = 1;
        while (new Rng(miss).Chance(SharedDraft.ChanceBp)) miss++;

        Assert.Null(SharedDraft.TryDraft(league, Prospects(league), Pool(Shared("a")), new Rng(miss)));
        Assert.Empty(league.SharedOrigins);
    }

    [Fact]
    public void ASharedPlayer_ComesOnlyOncePerLeague_EvenThroughASave()
    {
        League league = TestLeagues.Generate(Seed, teamCount: 2);
        Assert.NotNull(SharedDraft.TryDraft(league, Prospects(league), Pool(Shared("only")), new Rng(HitSeed())));

        League restored = LeagueSnapshot.Restore(LeagueSnapshot.Capture(league), null);
        Assert.Single(restored.SharedOrigins);
        Assert.Equal("only", restored.SharedOrigins.Values.Single().SharedId);
        Assert.Empty(SharedDraft.Candidates(restored, Pool(Shared("only"))));
        for (ulong s = 1; s < 200; s++) Assert.Null(SharedDraft.TryDraft(restored, Prospects(restored), Pool(Shared("only")), new Rng(s)));
    }

    [Fact]
    public void MyOwnUploads_NeverComeBack()
    {
        League league = TestLeagues.Generate(Seed, teamCount: 2);
        var pool = new SharedRetireePool(new[] { Shared("mine"), Shared("theirs", nickname: "농구왕") }, new[] { "mine" });
        Assert.Equal(new[] { "theirs" }, SharedDraft.Candidates(league, pool).Select(r => r.Id));

        var onlyMine = new SharedRetireePool(new[] { Shared("mine") }, new[] { "mine" });
        for (ulong s = 1; s < 300; s++) Assert.Null(SharedDraft.TryDraft(league, Prospects(league), onlyMine, new Rng(s)));
        Assert.Empty(league.SharedOrigins);
    }

    [Fact]
    public void BrokenLines_AreSkipped()
    {
        League league = TestLeagues.Generate(Seed, teamCount: 2);
        SharedRetiree tooTall = Shared("n2");
        tooTall.HeightCm = 400;
        Assert.Empty(SharedDraft.Candidates(league, Pool(Shared("n1", name: " "), tooTall, Shared("n3", nickname: ""))));
    }

    [Fact]
    public void Chance_IsAbout8Percent()
    {
        int hits = 0;
        for (ulong s = 1; s <= 4000; s++)
        {
            if (new Rng(s).Chance(SharedDraft.ChanceBp)) hits++;
        }
        Assert.InRange(hits, 4000 * 6 / 100, 4000 * 10 / 100);
    }

    // 오프시즌 전체: 빈 목록은 목록을 안 준 것과 결과가 같고, 맞는 시드면 한 명이 드래프트에 나와 지명 결과에 든다
    private static Offseason RunOffseason(ulong offSeed, SharedRetireePool? pool)
    {
        League league = TestLeagues.GenerateWithContracts(Seed);
        Season s = Season.Create(league, new SeasonOptions(gamesPerTeam: 2, playoffTeamsPerConference: 2, rulesVersion: SeasonRules.GoldenGenerations, rebirth: false), Seed);
        s.SimulateToEnd();
        Offseason off = Offseason.Begin(s, TestLeagues.Fictional, humanTeamId: -1, seed: offSeed);
        if (pool != null) off.SharedPool = pool;
        off.RunToEnd();
        return off;
    }

    private static ulong OffseasonHitSeed()
    {
        for (ulong s = 1; ; s++)
        {
            if (Rng.Derive(s, SharedSalt).Chance(SharedDraft.ChanceBp)) return s;
        }
    }

    [Fact]
    public void FullOffseason_EmptyPool_IsTheSameAsNoPool()
    {
        ulong seed = OffseasonHitSeed();
        Offseason none = RunOffseason(seed, null);
        Offseason empty = RunOffseason(seed, SharedRetireePool.Empty);
        Offseason onlyMine = RunOffseason(seed, new SharedRetireePool(new[] { Shared("mine") }, new[] { "mine" }));

        static string Key(Offseason o) => string.Join("|", o.DraftResults.Select(d => $"{d.Pick}:{d.PlayerId}:{d.Name}:{d.Ovr}"));
        Assert.Equal(Key(none), Key(empty));
        Assert.Equal(Key(none), Key(onlyMine));
        Assert.Null(empty.SharedRookie);
        Assert.Equal(none.League.NextPlayerId, empty.League.NextPlayerId);
    }

    [Fact]
    public void FullOffseason_Hit_DraftsTheSharedRookie()
    {
        Offseason off = RunOffseason(OffseasonHitSeed(), Pool(Shared("srv-1")));

        Assert.NotNull(off.SharedRookie);
        Assert.Equal("강도윤", off.SharedRookie!.KoreanName);
        Assert.Contains(off.DraftResults, d => d.PlayerId == off.SharedRookie.Id && !d.Reborn);
        Assert.NotNull(SharedDraft.OriginOf(off.League, off.SharedRookie.Id));
    }
}
