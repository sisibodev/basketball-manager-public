using System.Collections.Generic;
using Basketball.Sim.Seasons;

namespace Basketball.Unity.PlayerMode
{
    // 규칙 변경 선택 창의 "무엇이 바뀌었나" 칸 (확정 시안 페이즈 54 B안, 2026-11-17): 규칙 판마다 사람이 써 둔 짧은 줄.
    // 패치노트와 따로 둔다. 판을 올릴 때 여기에 한 묶음을 더 적는다 (적지 않은 판은 "경기 계산이 바뀌었다" 한 줄)
    public static class RulesChangeNotes
    {
        public readonly struct Change
        {
            public Change(string name, string text)
            {
                Name = name;
                Text = text;
            }

            public string Name { get; }
            public string Text { get; }
        }

        private const string Minus = "−";

        private static readonly Dictionary<int, Change[]> Notes = new Dictionary<int, Change[]>
        {
            [SeasonRules.HeaveStats] = new[]
            {
                new Change("기록", "쿼터 끝 먼 거리 슛 실패는 선수 기록이 아니라 팀 시도로 셉니다"),
            },
            [SeasonRules.AbilityRetirement] = new[]
            {
                new Change("은퇴", "나이만이 아니라 능력치를 보고 은퇴합니다"),
                new Change("노화", "나이가 들 때 능력치가 더 천천히 떨어집니다"),
            },
            [SeasonRules.HomeAwayForm] = new[]
            {
                new Change("홈 · 원정 강세", $"홈 승률이 원정 승률보다 .250 이상 높으면 홈 강세, 원정 승률이 홈 승률 이상이면 원정 강세입니다. 강한 곳 경기에서 컨디션 +3%, 약한 곳에서 {Minus}3%"),
                new Change("통증", $"결장하지 않는 가벼운 부상이 생깁니다. 3경기 동안 능력치 {Minus}5%로 뜁니다"),
                new Change("은퇴", "종합 75 이상인 선수는 은퇴할 확률이 낮아집니다"),
            },
            [SeasonRules.FreeThrowLane] = new[]
            {
                new Change("자유투 대형", "NBA 규칙대로 섭니다: 골밑 칸은 수비 리바운드가 좋은 수비, 그다음 칸은 공격 리바운드가 좋은 선수, 나머지는 3점선 밖"),
                new Change("리바운드", "3점선 밖이나 자유투 라인에 있던 선수는 공이 림에 닿은 뒤에야 들어와 자유투 리바운드를 거의 못 잡습니다"),
                new Change("움직임", "리바운드를 잡는 선수가 순간이동하듯 빨라 보이던 것을 고쳤습니다"),
                new Change("사이드스텝", "수비가 비스듬히 붙으면 옆으로 한 걸음 빠져 점퍼를 쏩니다"),
                new Change("핸드오프", "밖에서 공을 쥔 빅맨이 스쳐 가는 가드에게 손으로 건네고 바로 그 수비에 스크린을 겁니다"),
                new Change("유로스텝·스핀·드롭스텝", "길목의 수비를 지그재그로 피하는 레이업, 정면 수비를 도는 스핀, 포스트에서 돌아 들어가는 슛이 화면에 보입니다"),
                new Change("턴어라운드", "포스트·엘보에서 등지고 받은 선수가 돌며 쏘는 점퍼가 화면에 보입니다"),
                new Change("리드 패스", "달리는 동료의 앞 빈 공간으로 찔러 주고, 동료가 달려 들어가 받습니다"),
            },
            [SeasonRules.FaRequest] = new[]
            {
                new Change("감독 면담", "시즌이 끝나 팀에 남는 중심 선수(종합 + 이 팀에서 뛴 시즌)면 오프시즌 전에 감독에게 FA 영입을 요청합니다"),
                new Change("영입 요청", "FA 선수 한 명을 지명하거나 포지션 · 유형(또는 능력치)을 정합니다. 구단은 예산 안에서 먼저 제안하고, 놓치면 비슷한 선수를 찾습니다"),
                new Change("경기 계산", "그대로입니다"),
            },
            [SeasonRules.LineupFit] = new[]
            {
                new Change("선발 자리", "선발 다섯의 포지션을 한꺼번에 나눕니다. 어긋나는 선수가 가장 적게, 같으면 키 큰 선수가 센터 쪽 자리에 섭니다"),
                new Change("영입 요청", "요청한 선수에게는 감독 예산을 넘어도 예외 조항(MLE)까지 써서 제안합니다"),
            },
            [SeasonRules.FaBoost] = new[]
            {
                new Change("연봉 양보", "감독 면담에서 다음 시즌 내 연봉을 10 · 20 · 30% 깎아 구단이 쓸 돈을 늘립니다. 영입에 실패하면 돌려받습니다"),
                new Change("우승 도전 할인", "우승 후보 팀이고 내 선수가 리그 정상급이면, 30세 이상 요청 선수는 요구 연봉의 65%까지 받아들입니다"),
            },
            [SeasonRules.DraftRookies] = new[]
            {
                new Change("신인상", "실제 리그 첫 시즌은 그해 드래프트에서 뽑힌 선수와 내 선수만 신인상을 다툽니다"),
                new Change("노화", "38세부터 해마다 능력치 하락이 조금 커집니다 (37세까지는 그대로)"),
            },
            [SeasonRules.FreeThrowTouch] = new[]
            {
                new Change("자유투", "자유투 능력치 70 위쪽은 성공률이 더 빨리 오릅니다. 99면 거의 99% (지금은 95% 안팎)"),
            },
            [SeasonRules.SteeperOldAge] = new[]
            {
                new Change("노화", "37세부터 해마다 능력치 하락이 더 커집니다. 39세부터는 한 해에 크게 떨어집니다 (36세까지는 그대로)"),
            },
            [SeasonRules.NpcGrowth] = new[]
            {
                new Change("NPC 성장", "다른 선수들이 24~27세에 조금 더 오래 성장합니다. 전성기 MVP 경쟁자가 늘어납니다 (내 선수는 그대로)"),
            },
        };

        public const string GenericText = "경기 계산이 바뀌었습니다";
        private static readonly Change[] Generic = { new Change("경기 계산", GenericText) };

        // 한 판의 바뀐 점 (적어 두지 않은 판은 한 줄)
        public static IReadOnlyList<Change> Of(int version) => Notes.TryGetValue(version, out Change[] lines) ? lines : Generic;

        // (from, to] 사이 판을 최신부터
        public static IReadOnlyList<int> Versions(int from, int to)
        {
            var list = new List<int>();
            for (int v = to; v > from; v--) list.Add(v);
            return list;
        }
    }
}
