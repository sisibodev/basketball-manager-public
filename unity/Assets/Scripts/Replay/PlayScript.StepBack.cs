using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 스텝백 연출: 파고들다 급히 멈춰 뒤로 빠지며 쏜다. 화면에서만 움직임이 달라지고 경기 기록은 그대로다.
    // 드리블·속도가 되는 선수가 자기 드리블로 만든 미드레인지·3점슛에서만 나온다.
    // 패스 받고 쏘는 슛, 속공, 팁인, 블록·파울당하는 슛, 지역 방어를 상대로 한 슛에서는 나오지 않는다
    public sealed partial class PlayScript
    {
        public const int StepBackMinDribble = 70;   // 주전급 상위 약 1/4
        public const int StepBackMinSpeed = 65;     // 주전급 상위 약 40%

        private const int StepBackBasePct = 25;     // 기준에 딱 맞는 선수의 확률
        private const int StepBackMaxPct = 60;
        private const int StepBackPullUpMaxPct = 85;
        private const ulong StepBackSalt = 0x5B000000UL;   // 다른 연출의 난수 흐름을 건드리지 않게 따로 뽑는다

        private const int StepBackSetupDs = 8, StepBackDriveDs = 8, StepBackRetreatDs = 6;
        private const int StepBackRunDs = StepBackDriveDs + StepBackRetreatDs;
        private const float StepBackFeet = 3.5f;          // 슛 자리보다 이만큼 골대 쪽까지 파고든다
        private const float StepBackLaunchBack = 3f;      // 파고들기 시작하는 자리: 슛 자리보다 이만큼 바깥
        private const float StepBackLaunchSide = 3f;      // 그리고 이만큼 코트 가운데 쪽 (비스듬히 파고든다)
        private const float StepBackSidelineRoom = 4f;    // 옆줄에 이만큼 붙은 슛(코너)은 뒤로 빠질 자리가 없다
        private const float StepBackMinRimDistance = 12f; // 골대에 이보다 가까운 슛은 스텝백으로 보이지 않는다
        private const float StepBackCloseOut = 5f;        // 공이 뜰 때 수비가 슈터 앞으로 다시 좁혀 오는 거리
        private const float StepBackDefenderGap = 3f;     // 파고든 자리 앞에 수비가 서는 거리 (평소 공 가진 선수 수비 거리와 같다)
        private const float StepBackArriveBy = 0.85f;     // 토막의 이 진행까지 도착한다

        private int _stepBackShooter;      // 다음 슛이 스텝백인 선수 (0 = 없음)
        private Vector2 _stepBackSpot;     // 그 슛의 착지 자리

        // 스텝백이 나올 확률 (%). 드리블과 속도가 모두 기준을 넘어야 하고, 높을수록 자주 나온다. 풀업 점퍼 스타일은 1.5배
        public static int StepBackChancePct(int dribble, int speed, bool pullUpStyle)
        {
            if (dribble < StepBackMinDribble || speed < StepBackMinSpeed) return 0;
            int pct = Mathf.Min(StepBackMaxPct, StepBackBasePct + dribble - StepBackMinDribble + (speed - StepBackMinSpeed) / 2);
            return pullUpStyle ? Mathf.Min(StepBackPullUpMaxPct, pct * 3 / 2) : pct;
        }

        // 이번 공격의 마무리를 스텝백으로 보여 줄지 정한다 (경기 seed와 슛 시각으로 정해져, 다시 봐도 같다)
        private bool WantsStepBack(Finish fin, IReadOnlyList<int> court, bool breakaway, int shotDs, int room)
        {
            if (fin.Shooter == 0 || fin.Passer != 0 || breakaway || fin.FastBreak || fin.Blocked || fin.Fouled) return false;
            if (fin.Shot != ShotKind.Mid && fin.Shot != ShotKind.Three) return false;
            if (room < StepBackSetupDs + StepBackRunDs || _tipShooter == fin.Shooter || !court.Contains(fin.Shooter)) return false;
            bool marked = _scheme == DefenseScheme.Man || (_scheme == DefenseScheme.BoxAndOne && fin.Shooter == _ace);
            if (!marked) return false;
            Player p = _t.PlayerOf(fin.Shooter);
            bool pullUp = _t.Result.StyledPlayerId == fin.Shooter && _t.Result.StyledOffense == OffenseStyle.PullUp;
            int pct = StepBackChancePct(p.Ratings[RatingId.Dribble], p.Ratings[RatingId.Speed], pullUp);
            return pct > 0 && Rng.Derive(_t.Result.Seed, StepBackSalt + (ulong)shotDs).NextInt(100) < pct;
        }

        // 뒤로 빠질 자리가 있는 슛인가 (코너와 골대 코앞은 빠진다)
        private static bool StepBackFits(Vector2 shotSpot, int dir) =>
            Mathf.Abs(shotSpot.y) <= CourtLayout.HalfWidth - StepBackSidelineRoom
            && Vector2.Distance(shotSpot, CourtLayout.Basket(dir)) >= StepBackMinRimDistance;

        // 바깥에서 자리 잡기 → 파고들기 → 급정지 후 뒤로 → (다음 토막에서) 슛. 수비수는 파고든 자리 앞으로 물러나 그대로 남는다
        private void StepBackRun(int side, int dir, IReadOnlyList<int> court, int holder, Vector2 shotSpot, int t, int end)
        {
            Vector2 toRim = (CourtLayout.Basket(dir) - shotSpot).normalized;
            Vector2 deep = shotSpot + toRim * StepBackFeet;
            var perp = new Vector2(-toRim.y, toRim.x);
            if (perp.y * shotSpot.y > 0f) perp = -perp;
            Vector2 launch = shotSpot - toRim * StepBackLaunchBack + perp * StepBackLaunchSide;

            int defender = DefenderOf(holder);
            var left = new Dictionary<int, Vector2>();
            if (defender != 0) left[defender] = deep + toRim * StepBackDefenderGap;

            int driveAt = end - StepBackRunDs;
            if (driveAt > t) Hold(side, dir, court, holder, launch, t, driveAt, false);
            Hold(side, dir, court, holder, deep, driveAt, driveAt + StepBackDriveDs, false, null, left);
            MarkStepBack();
            Hold(side, dir, court, holder, shotSpot, driveAt + StepBackDriveDs, end, false, null, left);
            MarkStepBack();

            _stepBackShooter = holder;
            _stepBackSpot = shotSpot;
        }

        private void MarkStepBack()
        {
            Beat b = _beats[_beats.Count - 1];
            b.StepBack = true;
            b.ArriveBy = StepBackArriveBy;
        }

        // 슛 토막을 스텝백으로 표시한다: 슛 자리는 대본이 정한 착지 자리, 수비는 늦게 좁혀 온다
        private void ApplyStepBack(Beat shot, int dir)
        {
            bool mine = _stepBackShooter == shot.Holder;
            _stepBackShooter = 0;
            if (!mine) return;
            shot.StepBack = true;
            shot.From = Spot(shot.Holder, _stepBackSpot);
            int defender = DefenderOf(shot.Holder);
            shot.StepBackDefender = defender;
            if (defender != 0) shot.DefSpots[defender] = shot.From + (CourtLayout.Basket(dir) - shot.From).normalized * StepBackCloseOut;
        }
    }
}
