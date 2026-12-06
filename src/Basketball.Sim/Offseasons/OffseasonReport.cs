using System;
using System.Linq;
using Basketball.Sim.Model;

namespace Basketball.Sim.Offseasons
{
    // 드래프트 지명 한 건 (오프시즌이 끝나면 성장·노화 뒤 모습으로 갱신한다). 육성 모드 세이브에도 그대로 남긴다
    public sealed class DraftResult
    {
        public int Round { get; set; }
        public int Pick { get; set; }               // 전체 순번 (1부터)
        public int TeamId { get; set; }
        public int PlayerId { get; set; }
        public string Name { get; set; } = "";
        public Position Position { get; set; }
        public int Age { get; set; }
        public int HeightCm { get; set; }
        public int Ovr { get; set; }                // 표시 종합
        public int Potential { get; set; }          // 표시 잠재력
        public RatingId[] Strengths { get; set; } = Array.Empty<RatingId>();   // 주특기 (높은 능력치 3개)
        public bool Reborn { get; set; }            // 명예의 전당에서 돌아온 환생 신인
        public int RebornRetiredSeason { get; set; }   // 환생 신인이면 그 선수가 은퇴한 시즌 (아니면 0)

        internal static DraftResult Of(DraftPick pick, Player p, HallEntry? rebornFrom) => new DraftResult
        {
            Round = pick.Round,
            Pick = pick.Number,
            TeamId = pick.TeamId,
            PlayerId = p.Id,
            Name = p.Name,
            Reborn = rebornFrom != null,
            RebornRetiredSeason = rebornFrom?.RetiredSeason ?? 0,
        }.With(p);

        // 지금 모습(나이·키·종합·잠재력·주특기)으로 새로 만든다
        internal DraftResult With(Player p) => new DraftResult
        {
            Round = Round, Pick = Pick, TeamId = TeamId, PlayerId = PlayerId, Name = Name, Reborn = Reborn, RebornRetiredSeason = RebornRetiredSeason,
            Position = p.Primary, Age = p.Age, HeightCm = p.HeightCm, Ovr = p.DisplayOvr, Potential = p.DisplayPotential, Strengths = OffseasonReport.Strengths(p),
        };
    }

    // 이번 오프시즌에 은퇴한 선수 한 명
    public sealed class RetiredPlayer
    {
        public int PlayerId { get; set; }
        public string Name { get; set; } = "";
        public Position Position { get; set; }
        public int Age { get; set; }
        public string LastTeam { get; set; } = "";   // 마지막 소속 팀 이름 (모르면 빈 칸)
        public int Seasons { get; set; }             // 이 리그에서 뛴 시즌
        public int PeakOvr { get; set; }             // 전성기 표시 종합
        public int FinalOvr { get; set; }            // 은퇴할 때 표시 종합 (0 = 이 값이 생기기 전 세이브, 화면에 "-")
        public int Mvps { get; set; }
        public bool HallOfFame { get; set; }         // 명예의 전당에 올랐다
    }

    internal static class OffseasonReport
    {
        // 주특기: 멘탈을 뺀 능력치 중 높은 3개 (같으면 Id 순)
        internal static RatingId[] Strengths(Player p) => Enum.GetValues(typeof(RatingId)).Cast<RatingId>().Where(id => id != RatingId.Mental)
            .OrderByDescending(id => p.Ratings[id]).ThenBy(id => id).Take(3).ToArray();
    }
}
