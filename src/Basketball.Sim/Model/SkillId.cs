namespace Basketball.Sim.Model
{
    // 선수 스킬 42종 (8계통). 세이브에 숫자로 남으므로 순서를 바꾸지 않는다. 이름·효과 문구는 PlayerMode.SkillCatalog
    public enum SkillId
    {
        // 2점 공격
        InsideFinisher,
        MidRangeMaster,
        PostMove,
        AndOneMaker,
        DrawFoul,
        Floater,

        // 3점 슛
        FireThree,
        CatchAndShoot,
        DeepThree,
        CornerSniper,
        HotHand,
        FreeThrowMaster,

        // 플레이메이킹
        BallHandler,
        PickAndRollMaestro,
        NoLookPasser,
        AlleyOopPasser,
        Isolation,
        FirstStep,

        // 외곽 수비
        Lockdown,
        StealMaster,
        PassingLane,
        DrawCharge,
        SwitchDefense,

        // 골밑 수비
        BlockGod,
        RimProtector,
        OffArmCounter,
        PostDefense,
        FoulDiscipline,

        // 리바운드
        ReboundMachine,
        BoxOut,
        OffensiveRebound,
        Putback,

        // 피지컬
        StaminaKing,
        BreakRunner,
        AlleyOopFinisher,
        IronBody,
        OffArmJumper,

        // 멘탈
        ClutchShooter,
        IceVeins,
        Leadership,
        Composure,
        Competitor,
    }
}
