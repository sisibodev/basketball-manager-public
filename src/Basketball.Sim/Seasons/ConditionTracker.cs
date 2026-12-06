using System.Collections.Generic;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;

namespace Basketball.Sim.Seasons
{
    // 시즌 동안의 선수별 누적 컨디션 (bp). 경기에 뛴 시간만큼 깎이고 하루가 지날 때마다 회복한다.
    // 결손이 클수록 빨리 회복하므로 출전 시간에 따라 일정 수준에서 균형을 이루고, 백투백이 겹치면 더 내려간다
    internal sealed class ConditionTracker
    {
        // 이틀에 한 경기 기준 정상 상태: 36분 주전 ≈ 88%, 38분+ 스타 ≈ 80%, 25분 이하 ≈ 99%
        public const int LossPerMinuteBp = 45;          // 스태미나 60 기준, 36분이면 -16%
        public const int BaseRecoveryPerDayBp = 450;
        public const int DeficitRecoveryPerDayBp = 1500; // 하루에 결손의 15%를 추가로 회복
        public const int StaminaRecoveryPerPointBp = 6;  // 스태미나 60에서 1점마다 회복량 ±6bp

        private readonly Dictionary<int, int> _condition = new Dictionary<int, int>();
        private readonly Dictionary<int, int> _stamina = new Dictionary<int, int>();
        private readonly List<int> _order = new List<int>(); // 결정론적 순회용 (등록 순서)

        public ConditionTracker(League league)
        {
            foreach (Team team in league.Teams)
            {
                foreach (Player p in team.Roster) Register(p);
            }
        }

        // 시즌 중 새로 들어온 선수(트레이드·FA·드래프트)는 처음 경기에 나올 때 100%로 등록된다
        private void Register(Player p)
        {
            if (_condition.ContainsKey(p.Id)) return;
            _condition[p.Id] = Condition.Full;
            _stamina[p.Id] = p.Ratings[RatingId.Stamina];
            _order.Add(p.Id);
        }

        public IReadOnlyDictionary<int, int> View => _condition;

        // 세이브: 등록 순서 그대로
        public Saves.ConditionSave[] Capture()
        {
            var saved = new Saves.ConditionSave[_order.Count];
            for (int i = 0; i < saved.Length; i++)
            {
                int id = _order[i];
                saved[i] = new Saves.ConditionSave { PlayerId = id, Condition = _condition[id], Stamina = _stamina[id] };
            }
            return saved;
        }

        public void Load(IReadOnlyList<Saves.ConditionSave> saved)
        {
            _condition.Clear();
            _stamina.Clear();
            _order.Clear();
            foreach (Saves.ConditionSave c in saved)
            {
                _condition[c.PlayerId] = c.Condition;
                _stamina[c.PlayerId] = c.Stamina;
                _order.Add(c.PlayerId);
            }
        }

        public int Of(int playerId) => _condition.TryGetValue(playerId, out int c) ? c : Condition.Full;

        public void ApplyGame(GameResult result)
        {
            ApplyBox(result.Home);
            ApplyBox(result.Away);
        }

        // 하루를 나눠 치를 때 (Season.BeginDay): 먼저 치른 경기 화면에 쓸 경기 전·후 컨디션만 적는다. 추적 값은 바꾸지 않는다 (ApplyGame이 나중에 같은 값을 적는다)
        public void Stamp(GameResult result)
        {
            StampBox(result.Home);
            StampBox(result.Away);
        }

        private void StampBox(TeamBox box)
        {
            foreach (PlayerLine line in box.Lines)
            {
                int id = line.Player.Id;
                int before = Of(id);
                int stamina = _stamina.TryGetValue(id, out int s) ? s : line.Player.Ratings[RatingId.Stamina];
                line.ConditionBeforeBp = before;
                line.ConditionAfterBp = line.TimeDs > 0 ? Condition.Clamp(before - Loss(line.TimeDs, stamina)) : before;
            }
        }

        public void RecoverDay()
        {
            foreach (int id in _order)
            {
                int c = _condition[id];
                int deficit = Condition.Full - c;
                int recovery = BaseRecoveryPerDayBp
                    + (int)Bp.Apply(deficit, DeficitRecoveryPerDayBp)
                    + (_stamina[id] - 60) * StaminaRecoveryPerPointBp;
                if (recovery < 0) recovery = 0;
                _condition[id] = Condition.Clamp(c + recovery);
            }
        }

        // 훈련 강도 등으로 팀 전체 컨디션을 올리거나 내린다
        public void AdjustTeam(Team team, int deltaBp)
        {
            foreach (Player p in team.Roster)
            {
                Register(p);
                _condition[p.Id] = Condition.Clamp(_condition[p.Id] + deltaBp);
            }
        }

        internal static int Loss(int timeDs, int stamina) =>
            (int)((long)timeDs * LossPerMinuteBp * (140 - stamina) / 80 / 600);

        // 경기 전 값은 경기 준비(GameSetup)가 읽은 값과 같다: 준비와 반영 사이에 그 두 팀 컨디션을 바꾸는 일이 없다
        private void ApplyBox(TeamBox box)
        {
            foreach (PlayerLine line in box.Lines)
            {
                Register(line.Player);
                int id = line.Player.Id;
                int before = Of(id);
                if (line.TimeDs > 0) _condition[id] = Condition.Clamp(before - Loss(line.TimeDs, _stamina[id]));
                // 화면용 기록: 경기 전 값과 깎인 직후 값 (회복은 다음 날)
                line.ConditionBeforeBp = before;
                line.ConditionAfterBp = Of(id);
            }
        }
    }
}
