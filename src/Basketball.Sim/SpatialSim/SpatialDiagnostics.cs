using Basketball.Sim.Game;

namespace Basketball.Sim.SpatialSim
{
    internal enum HandlerAction
    {
        Hold,
        Shoot,
        Pass,
        Drive,
        StepBack,   // 한 걸음 뒤로 빠져 슛 공간을 만든다
    }

    // 판단 품질 측정값. 결과 판정에는 쓰지 않고 난수도 쓰지 않는다.
    // "활짝 빈 틱": 프런트코트의 슛 거리에서 공 가진 선수와 가장 가까운 수비가 8ft 이상 떨어진 0.5초
    public sealed class SpatialDiagnostics
    {
        public const int ContestBuckets = 4; // 0: 2ft 미만, 1: 2~4ft, 2: 4~8ft, 3: 8ft 이상

        private readonly long[,] _attempts = new long[4, ContestBuckets];
        private readonly long[,] _makes = new long[4, ContestBuckets];
        private bool _inOpen;
        private bool _goodCounted;

        public long OpenTicks { get; private set; }
        public long OpenShotTicks { get; private set; }
        public long OpenPassTicks { get; private set; }
        public long OpenDriveTicks { get; private set; }
        public long OpenHoldTicks { get; private set; }

        // 활짝 빈 순간 하나(연속된 틱)를 한 번으로 친다
        public long OpenEpisodes { get; private set; }
        public long OpenEpisodesShot { get; private set; }
        public long OpenEpisodesPassed { get; private set; }
        public long OpenEpisodesDrove { get; private set; }
        public long OpenEpisodesOther { get; private set; }

        // 그중 쏘는 게 맞는 슛이었던 경우 (실제 기대 득점 1.0점 이상)
        public long GoodOpenEpisodes { get; private set; }
        public long GoodOpenShots { get; private set; }

        public long Passes { get; private set; }
        public long LeadPasses { get; private set; }
        public long Drives { get; private set; }
        public long Screens { get; private set; }
        public long Cuts { get; private set; }
        public long HelpRotations { get; private set; }
        public long FastBreakShots { get; private set; }
        public long VCuts { get; private set; }
        public long Backdoors { get; private set; }
        public long Relocates { get; private set; }
        public long OffBallScreens { get; private set; }
        public long Probes { get; private set; }
        public long Jabs { get; private set; }
        public long ThreeSeconds { get; private set; }
        public long PaintExits { get; private set; }
        public long Charges { get; private set; }
        public long Switches { get; private set; }      // 스크린에 바꿔 막은 횟수 (규칙 판 16)
        public long CrossMatches { get; private set; }  // 속공을 막고 가까운 선수부터 잡아 매치업이 바뀐 공격 (규칙 판 16)
        public long NoChargeFouls { get; private set; }
        public long BlocksOut { get; private set; }
        public long BlocksLoose { get; private set; }
        public long Backcourts { get; private set; }
        public long BackOffs { get; private set; }
        public long ThreeSecondsJammed { get; private set; }
        public long PaintJams { get; private set; }
        public long Feints { get; private set; }
        public long FeintBites { get; private set; }

        // 속공: 공을 잡은 순간 수적 우위(앞선 동료 + 1 > 돌아온 수비)였나, 그때 뛰었나
        public long Pushes { get; private set; }
        public long PushChancesAhead { get; private set; }
        public long PushesAhead { get; private set; }
        public long PushChancesBehind { get; private set; }
        public long PushesBehind { get; private set; }
        public long PushCallOffs { get; private set; }
        public long SoloChances { get; private set; }   // 스틸한 선수와 골대 사이에 수비가 없었다
        public long BreakRuns { get; private set; }     // 앞선 선수가 골대로 뛰어든다
        public long BreakPasses { get; private set; }   // 속공 중 앞선 동료에게 준 패스

        // 더블팀
        public long Traps { get; private set; }
        public long TrapTicksTotal { get; private set; }
        public long TrapTurnovers { get; private set; }
        public long TrapRotations { get; private set; }   // 트랩 때 비운 선수 쪽으로 옮겨 간 수비가 있었다
        public long HandlerTicks { get; private set; }  // 공 가진 선수가 판단한 틱
        public long DoubledTicks { get; private set; }  // 그중 5ft 안에 수비가 둘 이상
        public long DoubledPasses { get; private set; }

        // 골밑 마무리
        public long OpenRimChances { get; private set; }   // 골밑에서 앞에 수비 없이 공을 쥔 틱
        public long OpenRimPassOuts { get; private set; }  // 그때 밖으로 패스한 횟수
        public long ChaseBlocks { get; private set; }

        // 수비 3초·인바운드·노 차지 슈팅
        public long DefensiveThreeSeconds { get; private set; }
        public long DefPaintExits { get; private set; }
        public long NoChargeShooting { get; private set; }
        public long StepBacks { get; private set; }
        public long StepBackShots { get; private set; }
        public long Fadeaways { get; private set; }
        public long Hesitations { get; private set; }
        public long Shakes { get; private set; }
        // 규칙 판 36 기술 동작
        public long SideSteps { get; private set; }
        public long SideStepShots { get; private set; }
        public long HandoffCalls { get; private set; }
        public long Handoffs { get; private set; }
        public long EuroSteps { get; private set; }
        public long DropSteps { get; private set; }
        public long Spins { get; private set; }
        public long Turnarounds { get; private set; }   // 판 36 턴어라운드 점퍼 (연출 표시)
        public long BackdoorShots { get; private set; }

        // 세트 플레이: 플레이별 공격 수, 슛 수, 그중 스타의 슛
        private readonly long[] _plays = new long[SetPlayAi.PlayCount];
        private readonly long[] _playShots = new long[SetPlayAi.PlayCount];
        private readonly long[] _playStarShots = new long[SetPlayAi.PlayCount];
        public long Plays(SetPlay play) => _plays[(int)play];
        public long PlayShots(SetPlay play) => _playShots[(int)play];
        public long PlayStarShots(SetPlay play) => _playStarShots[(int)play];
        internal void CountPlay(int play) => _plays[play]++;

        internal void CountPlayShot(int play, bool star)
        {
            _playShots[play]++;
            if (star) _playStarShots[play]++;
        }

        public long Attempts(ShotKind kind, int bucket) => _attempts[(int)kind, bucket];
        public long Makes(ShotKind kind, int bucket) => _makes[(int)kind, bucket];

        public void Add(SpatialDiagnostics o)
        {
            OpenTicks += o.OpenTicks;
            OpenShotTicks += o.OpenShotTicks;
            OpenPassTicks += o.OpenPassTicks;
            OpenDriveTicks += o.OpenDriveTicks;
            OpenHoldTicks += o.OpenHoldTicks;
            OpenEpisodes += o.OpenEpisodes;
            OpenEpisodesShot += o.OpenEpisodesShot;
            OpenEpisodesPassed += o.OpenEpisodesPassed;
            OpenEpisodesDrove += o.OpenEpisodesDrove;
            OpenEpisodesOther += o.OpenEpisodesOther;
            GoodOpenEpisodes += o.GoodOpenEpisodes;
            GoodOpenShots += o.GoodOpenShots;
            Passes += o.Passes;
            LeadPasses += o.LeadPasses;
            Drives += o.Drives;
            Screens += o.Screens;
            Cuts += o.Cuts;
            HelpRotations += o.HelpRotations;
            FastBreakShots += o.FastBreakShots;
            VCuts += o.VCuts;
            Backdoors += o.Backdoors;
            Relocates += o.Relocates;
            OffBallScreens += o.OffBallScreens;
            Probes += o.Probes;
            Jabs += o.Jabs;
            ThreeSeconds += o.ThreeSeconds;
            PaintExits += o.PaintExits;
            Charges += o.Charges;
            Switches += o.Switches;
            CrossMatches += o.CrossMatches;
            NoChargeFouls += o.NoChargeFouls;
            BlocksOut += o.BlocksOut;
            BlocksLoose += o.BlocksLoose;
            Backcourts += o.Backcourts;
            BackOffs += o.BackOffs;
            ThreeSecondsJammed += o.ThreeSecondsJammed;
            PaintJams += o.PaintJams;
            Feints += o.Feints;
            FeintBites += o.FeintBites;
            Pushes += o.Pushes;
            PushChancesAhead += o.PushChancesAhead;
            PushesAhead += o.PushesAhead;
            PushChancesBehind += o.PushChancesBehind;
            PushesBehind += o.PushesBehind;
            PushCallOffs += o.PushCallOffs;
            SoloChances += o.SoloChances;
            BreakRuns += o.BreakRuns;
            BreakPasses += o.BreakPasses;
            Traps += o.Traps;
            TrapTicksTotal += o.TrapTicksTotal;
            TrapTurnovers += o.TrapTurnovers;
            TrapRotations += o.TrapRotations;
            HandlerTicks += o.HandlerTicks;
            DoubledTicks += o.DoubledTicks;
            DoubledPasses += o.DoubledPasses;
            OpenRimChances += o.OpenRimChances;
            OpenRimPassOuts += o.OpenRimPassOuts;
            ChaseBlocks += o.ChaseBlocks;
            DefensiveThreeSeconds += o.DefensiveThreeSeconds;
            DefPaintExits += o.DefPaintExits;
            NoChargeShooting += o.NoChargeShooting;
            StepBacks += o.StepBacks;
            StepBackShots += o.StepBackShots;
            Fadeaways += o.Fadeaways;
            Hesitations += o.Hesitations;
            Shakes += o.Shakes;
            SideSteps += o.SideSteps;
            SideStepShots += o.SideStepShots;
            HandoffCalls += o.HandoffCalls;
            Handoffs += o.Handoffs;
            EuroSteps += o.EuroSteps;
            DropSteps += o.DropSteps;
            Spins += o.Spins;
            Turnarounds += o.Turnarounds;
            BackdoorShots += o.BackdoorShots;
            for (int p = 0; p < SetPlayAi.PlayCount; p++)
            {
                _plays[p] += o._plays[p];
                _playShots[p] += o._playShots[p];
                _playStarShots[p] += o._playStarShots[p];
            }
            for (int k = 0; k < 4; k++)
            {
                for (int b = 0; b < ContestBuckets; b++)
                {
                    _attempts[k, b] += o._attempts[k, b];
                    _makes[k, b] += o._makes[k, b];
                }
            }
        }

        internal void CountPass(bool lead)
        {
            Passes++;
            if (lead) LeadPasses++;
        }

        internal void CountDrive() => Drives++;
        internal void CountScreen() => Screens++;
        internal void CountCut() => Cuts++;
        internal void CountHelp() => HelpRotations++;
        internal void CountFastBreakShot() => FastBreakShots++;
        internal void CountVCut() => VCuts++;
        internal void CountBackdoor() => Backdoors++;
        internal void CountRelocate() => Relocates++;
        internal void CountOffBallScreen() => OffBallScreens++;
        internal void CountProbe() => Probes++;
        internal void CountJab() => Jabs++;
        internal void CountThreeSeconds() => ThreeSeconds++;
        internal void CountPaintExit() => PaintExits++;
        internal void CountCharge() => Charges++;
        internal void CountSwitch() => Switches++;
        internal void CountCrossMatch() => CrossMatches++;
        internal void CountNoChargeFoul() => NoChargeFouls++;
        internal void CountBlockOut() => BlocksOut++;
        internal void CountBlockLoose() => BlocksLoose++;
        internal void CountBackcourt() => Backcourts++;
        internal void CountBackOff() => BackOffs++;
        internal void CountThreeSecondsJammed() => ThreeSecondsJammed++;
        internal void CountPaintJam() => PaintJams++;
        internal void CountFeint() => Feints++;
        internal void CountFeintBite() => FeintBites++;
        internal void CountPushCallOff() => PushCallOffs++;
        internal void CountSoloChance() => SoloChances++;
        internal void CountBreakRun() => BreakRuns++;
        internal void CountBreakPass() => BreakPasses++;
        internal void CountTrap() => Traps++;
        internal void CountTrapTick() => TrapTicksTotal++;
        internal void CountTrapTurnover() => TrapTurnovers++;
        internal void CountTrapRotation() => TrapRotations++;
        internal void CountDoubledPass() => DoubledPasses++;
        internal void CountChaseBlock() => ChaseBlocks++;
        internal void CountDefensiveThreeSeconds() => DefensiveThreeSeconds++;
        internal void CountDefPaintExit() => DefPaintExits++;
        internal void CountNoChargeShooting() => NoChargeShooting++;
        internal void CountStepBack() => StepBacks++;
        internal void CountStepBackShot() => StepBackShots++;
        internal void CountFadeaway() => Fadeaways++;
        internal void CountHesitation() => Hesitations++;
        internal void CountShake() => Shakes++;
        internal void CountSideStep() => SideSteps++;
        internal void CountSideStepShot() => SideStepShots++;
        internal void CountHandoffCall() => HandoffCalls++;
        internal void CountHandoff() => Handoffs++;
        internal void CountEuroStep() => EuroSteps++;
        internal void CountDropStep() => DropSteps++;
        internal void CountSpin() => Spins++;
        internal void CountTurnaround() => Turnarounds++;
        internal void CountBackdoorShot() => BackdoorShots++;

        internal void CountOpenRim(bool passedOut)
        {
            OpenRimChances++;
            if (passedOut) OpenRimPassOuts++;
        }

        internal void CountHandlerTick(bool doubled)
        {
            HandlerTicks++;
            if (doubled) DoubledTicks++;
        }

        internal void CountPushChance(int numbers, bool pushed)
        {
            if (pushed) Pushes++;
            if (numbers > 0)
            {
                PushChancesAhead++;
                if (pushed) PushesAhead++;
            }
            else if (numbers < 0)
            {
                PushChancesBehind++;
                if (pushed) PushesBehind++;
            }
        }

        internal static int BucketOf(int contestDist) => contestDist < 20 ? 0 : contestDist < 40 ? 1 : contestDist < 80 ? 2 : 3;

        internal void CountShot(ShotKind kind, int contestDist, bool made)
        {
            int b = BucketOf(contestDist);
            _attempts[(int)kind, b]++;
            if (made) _makes[(int)kind, b]++;
        }

        // 이번 틱의 판단 기록. 슛·패스·돌파를 고르면 그 빈 순간은 끝난다.
        // goodShot: 그 자리의 실제 기대 득점이 공격당 평균 이상이라 쏘는 게 맞는 슛이다
        internal void OnDecision(bool open, bool goodShot, HandlerAction action)
        {
            if (!open)
            {
                CloseOpen();
                return;
            }
            OpenTicks++;
            if (!_inOpen)
            {
                _inOpen = true;
                _goodCounted = false;
                OpenEpisodes++;
            }
            if (goodShot && !_goodCounted)
            {
                _goodCounted = true;
                GoodOpenEpisodes++;
            }
            switch (action)
            {
                case HandlerAction.Shoot:
                    OpenShotTicks++;
                    OpenEpisodesShot++;
                    if (goodShot) GoodOpenShots++; // 쏜 순간에도 쏠 만한 자리였을 때만 센다
                    _inOpen = false;
                    break;
                case HandlerAction.Pass:
                    OpenPassTicks++;
                    OpenEpisodesPassed++;
                    _inOpen = false;
                    break;
                case HandlerAction.Drive:
                    OpenDriveTicks++;
                    OpenEpisodesDrove++;
                    _inOpen = false;
                    break;
                default:
                    OpenHoldTicks++;
                    break;
            }
        }

        // 빈 순간이 판단 없이 끝났다 (수비가 붙음, 공을 잃음, 쿼터 종료)
        internal void CloseOpen()
        {
            if (!_inOpen) return;
            _inOpen = false;
            OpenEpisodesOther++;
        }
    }
}
