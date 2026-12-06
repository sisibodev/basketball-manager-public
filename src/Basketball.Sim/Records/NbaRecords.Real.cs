namespace Basketball.Sim.Records
{
    // 공개판 대체 파일: 실제 기록 보유자 이름은 비공개 저장소에만 있다 (tools/export-public.ps1이 쓴다). 값은 같고 보유자는 "역대 기록"
    public static partial class NbaRecords
    {
        private static readonly LeagueRecord[] Baselines =
        {
            R("career-pts", 43440),
            R("career-reb", 23924),
            R("career-ast", 15806),
            R("career-stl", 3265),
            R("career-blk", 3830),
            R("career-3pm", 4248),
            R("career-ftm", 9787),
            R("career-gp", 1622),
            R("season-pts", 4029),
            R("season-ppg", 5036),
            R("season-reb", 2149),
            R("season-rpg", 2720),
            R("season-ast", 1164),
            R("season-apg", 1454),
            R("season-stl", 301),
            R("season-blk", 456),
            R("season-3pm", 402),
            R("game-pts", 100),
            R("game-reb", 55),
            R("game-ast", 30),
            R("game-stl", 11),
            R("game-blk", 17),
            R("game-3pm", 14),
            R("game-ftm", 36),
        };

        private static LeagueRecord R(string id, int value) =>
            new LeagueRecord { Id = id, Value = value, Holder = "역대 기록", Team = "", When = "", Detail = "" };
    }
}