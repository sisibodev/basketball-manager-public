using System;
using System.Collections.Generic;
using Basketball.Sim.PlayerMode;

namespace Basketball.Unity.PlayerMode
{
    // 부상 재활 (2026-11-19 사용자: 돈 쓸 곳은 부상 재활만). 내 선수가 두 경기 이상 결장 중이면 돈을 내고 남은 결장 경기를 줄인다.
    // 부상 한 번에 한 번만, 적어도 한 경기는 남는다. 값은 지금 시즌 내 연봉에 비례하고 바닥값이 있다
    public sealed partial class PlayerCareerSession
    {
        public sealed class RehabTier
        {
            public RehabTier(string name, int cutPct, int salaryPct, long floor)
            {
                Name = name;
                CutPct = cutPct;
                SalaryPct = salaryPct;
                Floor = floor;
            }

            public string Name { get; }
            public int CutPct { get; }      // 남은 결장 경기에서 줄이는 비율
            public int SalaryPct { get; }   // 값: 연봉의 이 비율
            public long Floor { get; }      // 값의 바닥
        }

        public static IReadOnlyList<RehabTier> RehabTiers { get; } = new[]
        {
            new RehabTier("재활 치료", 30, 10, 2_000_000),
            new RehabTier("집중 재활", 50, 25, 5_000_000),
        };

        public int MyInjuryGames => Me == null ? 0 : Season.InjuryGamesRemaining(MyId);

        // 이번 부상에 이미 재활을 받았다
        public bool RehabTaken => Data.RehabYear == Year && Data.RehabLeftAfter > 0 && MyInjuryGames > 0;

        // 추천에 띄우는 때: 은퇴 전, 두 경기 이상 결장 중 (받았으면 받는 중 표시)
        public bool RehabOpen => !Retired && (MyInjuryGames >= 2 || RehabTaken);

        public long RehabPrice(RehabTier tier) => SalaryPrice.Of(MySalary, tier.SalaryPct, tier.Floor);

        // 줄어드는 경기 수 (적어도 한 경기, 그래도 한 경기는 남긴다)
        public int RehabCut(RehabTier tier)
        {
            int n = MyInjuryGames;
            if (n < 2) return 0;
            return Math.Min(n - 1, Math.Max(1, n * tier.CutPct / 100));
        }

        public bool CanBuyRehab(RehabTier tier) => tier != null && !Retired && !RehabTaken && MyInjuryGames >= 2 && Data.Money >= RehabPrice(tier);

        public bool BuyRehab(RehabTier tier)
        {
            if (!CanBuyRehab(tier)) return false;
            int cut = RehabCut(tier);
            Data.Money -= RehabPrice(tier);
            Season.ShortenInjury(MyId, cut);
            Data.RehabYear = Year;
            Data.RehabLeftAfter = MyInjuryGames;
            return true;
        }
    }
}
