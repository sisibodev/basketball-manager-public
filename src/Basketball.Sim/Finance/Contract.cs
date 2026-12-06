using System;
using System.Collections.Generic;
using Basketball.Sim.Core;

namespace Basketball.Sim.Finance
{
    public enum ContractKind
    {
        Standard,
        Rookie,  // 1라운드 루키 스케일
        Minimum, // 최소 연봉 계약
    }

    // 마지막 해 옵션
    public enum ContractOption
    {
        None,
        Team,
        Player,
    }

    // 불변 계약. Salaries[0]이 이번 시즌 연봉, 이후 남은 시즌 순서
    public sealed class Contract
    {
        private readonly long[] _salaries;

        public Contract(IReadOnlyList<long> salaries, ContractKind kind, ContractOption finalYearOption = ContractOption.None)
        {
            if (salaries == null || salaries.Count == 0) throw new ArgumentException("contract needs at least one season", nameof(salaries));
            _salaries = new long[salaries.Count];
            for (int i = 0; i < _salaries.Length; i++)
            {
                if (salaries[i] <= 0) throw new ArgumentException("salaries must be positive", nameof(salaries));
                _salaries[i] = salaries[i];
            }
            _view = Array.AsReadOnly(_salaries);
            Kind = kind;
            FinalYearOption = finalYearOption;
        }

        private readonly IReadOnlyList<long> _view;

        // 첫해 연봉에서 매년 raiseBp(첫해 대비)만큼 오르는 계약. 첫해는 그대로 두고 인상분만 천 달러 단위로 반올림한다
        // (최소 연봉처럼 정확한 금액이 첫해 연봉인 경우를 깎지 않기 위해)
        public static Contract WithRaises(long firstYear, int years, int raiseBp, ContractKind kind,
            ContractOption finalYearOption = ContractOption.None)
        {
            if (years < 1) throw new ArgumentOutOfRangeException(nameof(years), years, "must be >= 1");
            var salaries = new long[years];
            for (int i = 0; i < years; i++)
            {
                salaries[i] = firstYear + RoundToThousand(Bp.Apply(firstYear, raiseBp * i));
            }
            return new Contract(salaries, kind, finalYearOption);
        }

        public IReadOnlyList<long> Salaries => _view; // 캐스팅해도 바꿀 수 없는 읽기 전용 뷰
        public ContractKind Kind { get; }
        public ContractOption FinalYearOption { get; }
        public int YearsRemaining => _salaries.Length;
        public long CurrentSalary => _salaries[0];

        public long TotalRemaining
        {
            get
            {
                long sum = 0;
                foreach (long s in _salaries) sum += s;
                return sum;
            }
        }

        // 다음 시즌으로 넘긴 계약. 마지막 해였으면 null (계약 만료)
        public Contract? Advance()
        {
            if (_salaries.Length == 1) return null;
            var rest = new long[_salaries.Length - 1];
            Array.Copy(_salaries, 1, rest, 0, rest.Length);
            return new Contract(rest, Kind, FinalYearOption);
        }

        internal static long RoundToThousand(long dollars) => (dollars + 500) / 1000 * 1000;
    }
}
