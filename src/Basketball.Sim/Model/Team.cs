using System;
using System.Collections.Generic;

namespace Basketball.Sim.Model
{
    public enum Conference
    {
        East,
        West,
    }

    // 구단 정체성 (이름·약칭). 데이터 팩에서 읽어 온다
    public sealed class TeamIdentity
    {
        public TeamIdentity(string abbr, string city, string nickname, Conference conference, string? cityKo = null, string? nicknameKo = null,
            string? primaryColor = null, string? secondaryColor = null)
        {
            if (string.IsNullOrWhiteSpace(abbr)) throw new ArgumentException("abbr is required", nameof(abbr));
            if (string.IsNullOrWhiteSpace(nickname)) throw new ArgumentException("nickname is required", nameof(nickname));

            Abbr = abbr;
            City = city ?? string.Empty;
            Nickname = nickname;
            Conference = conference;
            CityKo = cityKo ?? string.Empty;
            NicknameKo = nicknameKo ?? string.Empty;
            PrimaryColor = primaryColor ?? string.Empty;
            SecondaryColor = secondaryColor ?? string.Empty;
        }

        public string Abbr { get; }

        // 구단 (연고 이전·이름 변경을 거쳐도 같다. 지금 실제 리그 약어, 예: 시애틀 SEA → OKC). 없으면 Abbr
        public string Franchise { get => _franchise ?? Abbr; init => _franchise = value; }
        private readonly string? _franchise;

        public string City { get; }
        public string Nickname { get; }
        public Conference Conference { get; }
        public string FullName => City.Length == 0 ? Nickname : City + " " + Nickname;

        // 한글 이름 (Unity 화면용, 팩의 cityKo·nicknameKo). 없으면 영어 FullName
        public string CityKo { get; }
        public string NicknameKo { get; }
        public string KoreanName => NicknameKo.Length == 0 ? FullName : CityKo.Length == 0 ? NicknameKo : CityKo + " " + NicknameKo;

        // 팀 색 (Unity 유니폼 원, "#RRGGBB"). 팩에 없으면 빈 문자열이고 화면은 테마 색을 쓴다
        public string PrimaryColor { get; }
        public string SecondaryColor { get; }
        public bool HasColors => PrimaryColor.Length > 0 && SecondaryColor.Length > 0;

        public static bool IsHexColor(string? s)
        {
            if (s == null || s.Length != 7 || s[0] != '#') return false;
            for (int i = 1; i < 7; i++)
            {
                if (!Uri.IsHexDigit(s[i])) return false;
            }
            return true;
        }
    }

    public sealed class Team
    {
        // 엔진이 다룰 수 있는 최대 로스터 (경기 시뮬 버퍼 크기). 실제 인원 제한은 LeagueRules.MinRoster/MaxRoster가 정한다
        public const int MaxRoster = 15;

        private readonly List<Player> _roster;

        public Team(int id, TeamIdentity identity, IReadOnlyList<Player> roster)
        {
            if (roster == null) throw new ArgumentNullException(nameof(roster));
            if (roster.Count < Positions.Count)
            {
                throw new ArgumentException($"roster needs at least {Positions.Count} players", nameof(roster));
            }

            Id = id;
            Identity = identity ?? throw new ArgumentNullException(nameof(identity));
            _roster = new List<Player>(roster);
            Roster = _roster.AsReadOnly();
        }

        public int Id { get; }
        public TeamIdentity Identity { get; private set; }

        // 연고 이전·이름 변경 (시작 연도 실제 리그의 오프시즌. 예: 다른 도시로 옮기며 구단 이름이 바뀐다). 로스터는 그대로
        internal void Rebrand(TeamIdentity identity) => Identity = identity ?? throw new ArgumentNullException(nameof(identity));

        // 읽기 전용 뷰. 로스터 변경은 트레이드·FA 같은 거래 코드만 Add/Remove로 한다
        public IReadOnlyList<Player> Roster { get; }

        public bool Has(int playerId) => _roster.Exists(p => p.Id == playerId);

        internal void Add(Player player)
        {
            if (Has(player.Id)) throw new InvalidOperationException($"player {player.Id} is already on {Identity.Abbr}");
            _roster.Add(player);
        }

        // 같은 Id 선수를 새 객체로 교체 (성장·노화). 로스터 순서는 유지한다
        internal void Replace(Player updated)
        {
            int index = _roster.FindIndex(p => p.Id == updated.Id);
            if (index < 0) throw new InvalidOperationException($"player {updated.Id} is not on {Identity.Abbr}");
            _roster[index] = updated;
        }

        internal Player Remove(int playerId)
        {
            int index = _roster.FindIndex(p => p.Id == playerId);
            if (index < 0) throw new InvalidOperationException($"player {playerId} is not on {Identity.Abbr}");
            Player removed = _roster[index];
            _roster.RemoveAt(index);
            return removed;
        }
    }
}
