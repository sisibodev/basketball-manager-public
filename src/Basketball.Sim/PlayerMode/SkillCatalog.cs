using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.PlayerMode
{
    public sealed class SkillInfo
    {
        internal SkillInfo(SkillId id, TrainingLine line, string name, string effect, RatingId rating)
        {
            Id = id;
            Line = line;
            Name = name;
            Effect = effect;
            Rating = rating;
        }

        public SkillId Id { get; }
        public TrainingLine Line { get; }
        public string Name { get; }
        public string Effect { get; }
        public RatingId Rating { get; }   // 리그 선수에게 나눠 줄 때 보는 능력치
    }

    // 스킬 목록, 내 선수 규칙(시작 3개, 4~8번째는 돈), 리그 선수 배정(화면 종합에 따라 1~5개)
    public static class SkillCatalog
    {
        public const int StartCount = 3;
        public const int MaxCount = 8;
        public static IReadOnlyList<long> Prices { get; } = new long[] { 5_000_000, 10_000_000, 20_000_000, 35_000_000, 60_000_000 };

        private const int ScoreNoise = 15;      // 능력치가 같아도 선수마다 스킬이 갈리게 하는 폭
        private const int ClutchScoreBonus = 12;   // 클러치·IQ는 다른 능력치보다 낮게 나와, 그대로 비교하면 멘탈 스킬을 받는 선수가 없다

        private static SkillInfo S(SkillId id, TrainingLine line, string name, string effect, RatingId rating) => new SkillInfo(id, line, name, effect, rating);

        public static IReadOnlyList<SkillInfo> All { get; } = new[]
        {
            S(SkillId.InsideFinisher, TrainingLine.TwoPoint, "골밑 피니셔", "골밑 슛 성공률이 올라갑니다", RatingId.Inside),
            S(SkillId.MidRangeMaster, TrainingLine.TwoPoint, "미드레인지 장인", "미드레인지 성공률이 올라갑니다", RatingId.MidRange),
            S(SkillId.PostMove, TrainingLine.TwoPoint, "포스트 무브", "골밑 슛 때 상대 수비가 약해집니다", RatingId.Strength),
            S(SkillId.AndOneMaker, TrainingLine.TwoPoint, "앤드원 메이커", "슛 파울을 당해도 슛이 잘 들어갑니다", RatingId.Strength),
            S(SkillId.DrawFoul, TrainingLine.TwoPoint, "반칙 유도", "슛 파울을 더 자주 얻어 냅니다", RatingId.Inside),
            S(SkillId.Floater, TrainingLine.TwoPoint, "플로터", "골밑 슛이 블록당하는 일이 줄어듭니다", RatingId.Dribble),

            S(SkillId.FireThree, TrainingLine.ThreePoint, "불꽃 3점", "3점 성공률이 올라갑니다", RatingId.Three),
            S(SkillId.CatchAndShoot, TrainingLine.ThreePoint, "캐치앤슛", "패스 받은 3점 성공률이 대폭 올라갑니다", RatingId.Three),
            S(SkillId.DeepThree, TrainingLine.ThreePoint, "딥 쓰리", "3점을 더 자주, 더 먼 거리에서 쏩니다", RatingId.Three),
            S(SkillId.CornerSniper, TrainingLine.ThreePoint, "코너 저격수", "코너 3점 성공률이 대폭 올라갑니다", RatingId.Three),
            S(SkillId.HotHand, TrainingLine.ThreePoint, "핫핸드", "연속으로 넣으면 다음 슛 성공률이 대폭 올라갑니다", RatingId.Clutch),
            S(SkillId.FreeThrowMaster, TrainingLine.ThreePoint, "자유투 장인", "자유투 성공률이 대폭 올라갑니다", RatingId.FreeThrow),

            S(SkillId.BallHandler, TrainingLine.Playmaking, "볼 핸들러", "내 턴오버가 줄어듭니다", RatingId.Dribble),
            S(SkillId.PickAndRollMaestro, TrainingLine.Playmaking, "픽앤롤 마에스트로", "빅맨에게 준 패스의 골밑 슛 성공률이 올라갑니다", RatingId.Pass),
            S(SkillId.NoLookPasser, TrainingLine.Playmaking, "노룩 패서", "내 패스를 받은 슛 성공률이 소폭 올라갑니다", RatingId.Pass),
            S(SkillId.AlleyOopPasser, TrainingLine.Playmaking, "앨리웁 패서", "내 패스의 앨리웁이 대폭 늘어납니다", RatingId.Pass),
            S(SkillId.Isolation, TrainingLine.Playmaking, "아이솔레이션", "패스 없이 쏜 내 슛 성공률이 소폭 올라갑니다", RatingId.Dribble),
            S(SkillId.FirstStep, TrainingLine.Playmaking, "퍼스트 스텝", "골밑으로 파고드는 일이 늘어납니다", RatingId.Speed),

            S(SkillId.Lockdown, TrainingLine.PerimeterDefense, "락다운", "내가 막는 선수의 외곽 슛 성공률이 줄어듭니다", RatingId.PerimeterD),
            S(SkillId.StealMaster, TrainingLine.PerimeterDefense, "스틸 장인", "스틸이 늘어납니다", RatingId.Steal),
            S(SkillId.PassingLane, TrainingLine.PerimeterDefense, "패스 길목", "코트에 있으면 상대 턴오버가 소폭 늘어납니다", RatingId.Steal),
            S(SkillId.DrawCharge, TrainingLine.PerimeterDefense, "차징 유도", "공격자 파울을 대폭 더 끌어냅니다", RatingId.IQ),
            S(SkillId.SwitchDefense, TrainingLine.PerimeterDefense, "스위치 수비", "코트에 있으면 상대 미드레인지 성공률이 소폭 줄어듭니다", RatingId.PerimeterD),

            S(SkillId.BlockGod, TrainingLine.InteriorDefense, "블락의 신", "블록이 늘어납니다", RatingId.Block),
            S(SkillId.RimProtector, TrainingLine.InteriorDefense, "림 프로텍터", "코트에 있으면 상대 골밑 슛 성공률이 소폭 줄어듭니다", RatingId.InsideD),
            S(SkillId.OffArmCounter, TrainingLine.InteriorDefense, "오프암 대응", "상대 오프암 점퍼를 막아 내고 블록이 소폭 늘어납니다", RatingId.Block),
            S(SkillId.PostDefense, TrainingLine.InteriorDefense, "포스트 수비", "내가 막는 골밑 슛 성공률이 줄어듭니다", RatingId.InsideD),
            S(SkillId.FoulDiscipline, TrainingLine.InteriorDefense, "파울 관리", "내 파울이 줄어듭니다", RatingId.IQ),

            S(SkillId.ReboundMachine, TrainingLine.Rebounding, "리바운드 머신", "리바운드가 늘어납니다", RatingId.DefReb),
            S(SkillId.BoxOut, TrainingLine.Rebounding, "박스아웃", "수비 리바운드가 늘어납니다", RatingId.DefReb),
            S(SkillId.OffensiveRebound, TrainingLine.Rebounding, "공격 리바운드", "공격 리바운드가 늘어납니다", RatingId.OffReb),
            S(SkillId.Putback, TrainingLine.Rebounding, "풋백", "공격 리바운드를 바로 넣는 일이 늘어납니다", RatingId.OffReb),

            S(SkillId.StaminaKing, TrainingLine.Physical, "체력왕", "체력 소모가 소폭 줄어듭니다", RatingId.Stamina),
            S(SkillId.BreakRunner, TrainingLine.Physical, "속공 질주", "원맨 속공을 더 자주 끝냅니다", RatingId.Speed),
            S(SkillId.AlleyOopFinisher, TrainingLine.Physical, "앨리웁 피니셔", "내가 받는 앨리웁이 대폭 늘어납니다", RatingId.Jump),
            S(SkillId.IronBody, TrainingLine.Physical, "강철 체력", "부상 확률이 대폭 줄어듭니다", RatingId.Stamina),
            S(SkillId.OffArmJumper, TrainingLine.Physical, "오프암 점퍼", "내 점프슛이 블록당하는 일이 대폭 줄어듭니다", RatingId.Jump),

            S(SkillId.ClutchShooter, TrainingLine.Mental, "클러치 슈터", "막판 슛 성공률이 올라갑니다", RatingId.Clutch),
            S(SkillId.IceVeins, TrainingLine.Mental, "강심장", "막판 자유투 성공률이 대폭 올라갑니다", RatingId.Clutch),
            S(SkillId.Leadership, TrainingLine.Mental, "리더십", "같이 뛰는 동료의 슛 성공률이 소폭 올라갑니다", RatingId.IQ),
            S(SkillId.Composure, TrainingLine.Mental, "침착함", "막판 턴오버가 대폭 줄어듭니다", RatingId.IQ),
            S(SkillId.Competitor, TrainingLine.Mental, "승부욕", "크게 지고 있으면 슛 성공률이 소폭 올라갑니다", RatingId.Clutch),
        };

        private static readonly Dictionary<SkillId, SkillInfo> ById = All.ToDictionary(s => s.Id);

        public static SkillInfo Get(SkillId id) => ById[id];

        public static IReadOnlyList<SkillInfo> Of(TrainingLine line) => All.Where(s => s.Line == line).ToList();

        // 내 선수의 다음 칸 값: 시작 칸은 무료, 8칸이 차면 null
        public static long? PriceOfNext(int owned) =>
            owned < StartCount ? 0L : owned >= MaxCount ? (long?)null : Prices[owned - StartCount];

        // 리그 선수 스킬 수 (옛 척도 Player.RulesOvr 기준): 90+ 5개, 85+ 4개, 80+ 3개, 75+ 2개, 그 아래 1개
        public static int CountFor(int rulesOvr) =>
            rulesOvr >= 90 ? 5 : rulesOvr >= 85 ? 4 : rulesOvr >= 80 ? 3 : rulesOvr >= 75 ? 2 : 1;

        // 리그 선수 스킬 정하기: 난수 없이 능력치와 선수 Id로만 정한다 (옛 세이브를 불러와도 늘 같다).
        // 지금 스킬은 가능한 유지하고 수가 늘면 더한다. 환생 선수는 수가 줄어도 스킬을 잃지 않는다
        public static IReadOnlyList<SkillId> Updated(Player p)
        {
            int target = CountFor(p.RulesOvr);
            if (p.Reborn) target = Math.Max(target, p.Skills.Count);
            if (p.Skills.Count == target) return p.Skills;
            List<SkillId> kept = p.Skills.Take(target).ToList();
            foreach (SkillInfo s in All.OrderByDescending(s => Score(p, s)).ThenBy(s => s.Id))
            {
                if (kept.Count >= target) break;
                if (!kept.Contains(s.Id)) kept.Add(s.Id);
            }
            return kept;
        }

        // 시즌을 만들 때 부른다. 내 선수는 직접 고르므로 건드리지 않는다
        public static void Refresh(League league, int myPlayerId)
        {
            foreach (Player p in league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).ToList())
            {
                if (p.Id == myPlayerId) continue;
                IReadOnlyList<SkillId> skills = Updated(p);
                if (!ReferenceEquals(skills, p.Skills)) league.ReplacePlayer(p.WithSkills(skills));
            }
        }

        private static int Score(Player p, SkillInfo s)
        {
            uint hash = unchecked((uint)(p.Id + 1) * 2654435761u ^ ((uint)s.Id + 1) * 40503u);
            int bonus = s.Rating == RatingId.Clutch || s.Rating == RatingId.IQ ? ClutchScoreBonus : 0;
            return p.Ratings[s.Rating] + bonus + (int)((hash >> 7) % ScoreNoise);
        }
    }
}
