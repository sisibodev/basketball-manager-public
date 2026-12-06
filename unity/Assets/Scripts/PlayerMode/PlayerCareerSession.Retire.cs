using System;

namespace Basketball.Unity.PlayerMode
{
    // 작업 79 스스로 은퇴 (2026-11-21 사용자: "35세 이후부터 은퇴 여부를 선택 가능한 창", "FA 상관없이 은퇴").
    // 시즌 마무리를 누르면 35세 이상 내 선수는 유료 훈련 · 계약 오퍼 · 감독 면담 전에 [계속 뛴다] [은퇴한다]를 고른다.
    // 은퇴를 고르면 남은 계약 · FA와 상관없이 정해진 은퇴(RetiresAfterThisSeason)와 같은 길로 간다. 시즌마다 한 번
    public sealed partial class PlayerCareerSession
    {
        public const int VoluntaryRetireAge = 35;

        // 이번 시즌 끝에 은퇴를 물을 수 있나 (정해진 은퇴 시즌은 묻지 않는다)
        public bool RetireChoiceOpen => CanFinishSeason && Me != null && Me.Age >= VoluntaryRetireAge && !RetiresAfterThisSeason;

        // 이번 시즌 고르기를 마쳤나 (계속 뛴다도 마친 것)
        public bool RetireChoiceDone => Data.RetireChoiceYear == Year;

        public bool RetireChoicePending => RetireChoiceOpen && !RetireChoiceDone;

        // 은퇴 창이 열려 있나: 시즌 마무리를 눌러 연 뒤 아직 고르지 않았다 (저장했다 불러와도 다시 뜬다)
        public bool RetireAskOpen => RetireChoicePending && Data.RetireAskYear == Year;

        // 이번 시즌 뒤 스스로 은퇴한다
        public bool RetiresByChoice => CanFinishSeason && RetireChoiceDone && Data.RetireByChoice;

        // 이번 시즌 뒤 은퇴한다 (정해진 은퇴 또는 스스로 은퇴): 훈련 · 계약 · 면담 없이 바로 은퇴
        public bool RetiringThisSeason => RetiresByChoice || RetiresAfterThisSeason;

        public void AskRetirement()
        {
            if (!RetireChoicePending) throw new InvalidOperationException("no retirement choice this season");
            Data.RetireAskYear = Year;
        }

        public void ChooseRetirement(bool retire)
        {
            if (!RetireChoicePending) throw new InvalidOperationException("no retirement choice this season");
            Data.RetireChoiceYear = Year;
            Data.RetireByChoice = retire;
        }

        // 남은 계약 (이번 시즌 뒤 해 수. 계약이 없거나 이번 시즌으로 끝나면 0)
        public int ContractYearsAfterThisSeason
        {
            get
            {
                Basketball.Sim.Finance.Contract c = League.Contracts.Of(MyId);
                return c == null ? 0 : Math.Max(0, c.YearsRemaining - 1);
            }
        }
    }
}
