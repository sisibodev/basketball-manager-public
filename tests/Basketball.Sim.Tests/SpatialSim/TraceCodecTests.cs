using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Replay;
using Basketball.Sim.SpatialSim;
using Xunit.Abstractions;

namespace Basketball.Sim.Tests.SpatialSim;

// 명경기 보관함에 좌표 기록을 함께 남긴다 (작업 90): 줄여 적고 그대로 되읽는다
public sealed class TraceCodecTests
{
    private static readonly League League = TestLeagues.Generate(2026, teamCount: 4);
    private readonly ITestOutputHelper _out;

    public TraceCodecTests(ITestOutputHelper output) => _out = output;

    private static GameResult Traced(ulong seed) =>
        SpatialSimulator.Run(new GameSetup(League.Teams[0], League.Teams[1], seed), new SpatialOptions { RecordTrace = true }).Result;

    [Fact]
    public void Encode_ThenDecode_GivesBackEveryNumber()
    {
        SpatialTrace trace = Traced(11).Trace!;

        SpatialTrace back = TraceCodec.Decode(TraceCodec.Encode(trace))!;

        Assert.Equal(trace.ToRaw(), back.ToRaw());
        Assert.Equal(trace.FrameCount, back.FrameCount);
        int last = trace.FrameCount - 1;
        Assert.Equal(trace.X(last, 1, 4), back.X(last, 1, 4));
        Assert.Equal(trace.EventCount(last), back.EventCount(last));
    }

    [Fact]
    public void EncodedTrace_IsWellUnderAMegabytePerGame()
    {
        SpatialTrace trace = Traced(12).Trace!;

        string text = TraceCodec.Encode(trace);

        int plain = trace.ToRaw().Sum(MsgPackIntSize) + 5;
        _out.WriteLine($"frames {trace.FrameCount}, ints {trace.ToRaw().Length}, as a MessagePack int array ~{plain / 1024} KB, encoded {text.Length / 1024} KB");
        Assert.True(text.Length < 300 * 1024, $"{text.Length} chars");
        Assert.True(text.Length * 2 < plain, "less than half of the plain numbers");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not base64 at all!")]
    [InlineData("AAAA")]
    public void MissingOrBrokenText_DecodesToNoTrace(string? text)
    {
        Assert.Null(TraceCodec.Decode(text));
    }

    [Fact]
    public void Archive_KeepsTheTrace_WhenAsked()
    {
        GameResult r = Traced(13);

        ArchivedGame archive = GameArchive.Capture(r, withTrace: true);
        GameResult back = GameArchive.Restore(archive);

        Assert.NotEqual("", archive.Trace);
        Assert.Equal(r.Hash, back.Hash);
        Assert.NotNull(back.Trace);
        Assert.Equal(r.Trace!.ToRaw(), back.Trace!.ToRaw());
        Assert.Equal(ReplayTimeline.Build(r).Frames.Count, back.Events.Count);
    }

    [Fact]
    public void Archive_LeavesTheTraceOut_ByDefault_AndForGamesWithoutOne()
    {
        GameResult r = Traced(14);

        Assert.Equal("", GameArchive.Capture(r).Trace);
        Assert.Equal("", GameArchive.Capture(r.WithoutTrace(), withTrace: true).Trace);
        Assert.Null(GameArchive.Restore(GameArchive.Capture(r)).Trace);
    }

    [Fact]
    public void OldArchive_WithoutTheField_RestoresEventOnly()
    {
        ArchivedGame archive = GameArchive.Capture(Traced(15));
        archive.Trace = null!;   // 이 칸이 생기기 전의 세이브

        GameResult back = GameArchive.Restore(archive);

        Assert.Null(back.Trace);
    }

    // MsgPackWriter.WriteInt와 같은 크기 (fixint 1, int8/uint8 2, int16/uint16 3, int32 5)
    private static int MsgPackIntSize(int v)
    {
        if (v >= -32 && v <= 127) return 1;
        if (v >= sbyte.MinValue && v <= byte.MaxValue) return 2;
        if (v >= short.MinValue && v <= ushort.MaxValue) return 3;
        return 5;
    }
}
