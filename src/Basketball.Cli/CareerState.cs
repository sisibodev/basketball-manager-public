using Basketball.Sim.Data;
using Basketball.Sim.Game;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;

namespace Basketball.Cli;

// 시즌이 바뀌어도 이어지는 커리어 상태 (세이브에 들어가는 것)
internal sealed class CareerState
{
    public CareerState(string packId, string rulesId, DataPack pack, int humanTeamId, ulong seed, OwnerReview owner)
    {
        PackId = packId;
        RulesId = rulesId;
        Pack = pack;
        HumanTeamId = humanTeamId;
        Seed = seed;
        Owner = owner;
    }

    public string PackId { get; }
    public string RulesId { get; }
    public DataPack Pack { get; }
    public int HumanTeamId { get; }
    public ulong Seed { get; }
    public OwnerReview Owner { get; }
    public int Year { get; set; } = 1;
    public TacticPlan Plan { get; set; } = TacticPlan.None;
    public TrainingPlan Training { get; set; } = TrainingPlan.Default;

    public int TotalSeasons { get; set; }

    public SaveGame ToSave(Season season) => new SaveGame
    {
        Version = SaveGame.CurrentVersion,
        PackId = PackId,
        RulesId = RulesId,
        Season = season.CreateSave(),
        Career = new CareerSave
        {
            HumanTeamId = HumanTeamId,
            Year = Year,
            TotalSeasons = TotalSeasons,
            Seed = Seed,
            Owner = Owner.ToSave(),
        },
    };
}
