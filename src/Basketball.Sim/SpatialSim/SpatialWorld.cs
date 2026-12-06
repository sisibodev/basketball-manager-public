using Basketball.Sim.Game;
using Basketball.Sim.Model;

namespace Basketball.Sim.SpatialSim
{
    internal enum PossessionStart
    {
        Inbound, // 데드볼: 인바운드 뒤 공을 몰고 넘어온다
        Live,    // 수비 리바운드·스틸: 공을 잡은 자리에서 바로 시작
    }

    internal enum InboundKind
    {
        Formation, // 쿼터 시작: 선 자리에서
        Endline,   // 득점 뒤: 자기 엔드라인에서
        Sideline,  // 데드볼 턴오버: 위반 지점에서 가까운 사이드라인에서
        SidelineKeep, // 보너스 전 수비 파울: 같은 팀이 그 자리에서 가까운 사이드라인에서 (좌표를 뒤집지 않는다)
    }

    // 코트 위 10명의 좌표와 이번 공격의 상태. 시계·체력·박스스코어는 기존 GameState가 맡는다
    internal sealed class SpatialWorld
    {
        public SpatialWorld(GameState g, SpatialDiagnostics diag, SpatialTrace? trace)
        {
            G = g;
            Diag = diag;
            Trace = trace;
        }

        public GameState G { get; }
        public SpatialDiagnostics Diag { get; }
        public SpatialTrace? Trace { get; }

        public readonly int[][] X = { new int[5], new int[5] };
        public readonly int[][] Y = { new int[5], new int[5] };
        public readonly int[][] Stun = { new int[5], new int[5] };
        public readonly int[] Cut = new int[5];
        public readonly OffBallMove[] Move = new OffBallMove[5];
        public readonly int[] MoveTicks = new int[5];
        public readonly int[] MoveX = new int[5];
        public readonly int[] MoveY = new int[5];
        public readonly int[] MoveMate = new int[5];
        public bool DrivingNow;  // 이번 틱에 공 가진 선수가 돌파 중이다
        public int HandlerMove;  // 이번 틱의 돌파 동작 (SpatialTrace.Move*): 재생이 크로스오버를 그리는 데 쓴다
        public int ScreenerId;   // 이번 틱에 스크린을 걸어 수비를 막은 공격 선수 (연출용 기록만, 난수·판단에는 안 쓴다)
        public int SwitchId;     // 이번 틱에 스크린에 바꿔 막아 공 가진 선수를 새로 맡은 수비 (연출용 기록만)
        public int BackdoorId;   // 백도어 컷으로 받아 2초 안에 쏜 선수 (연출용 기록만)
        public bool SkillMoves;  // 규칙 판 36: 사이드스텝·핸드오프·유로스텝·드롭스텝·스핀 무브
        public bool SideStepNow; // 판 36: 이번 스텝은 옆으로 빠지는 사이드스텝이다 (StepBackX/Y가 옆 자리)
        public bool SideStepShot; // 판 36: 방금 옆으로 빠졌다 (슛이 사이드스텝으로 기록된다)
        public int HandoffTo = -1; // 판 36: 핸드오프를 받으러 오는 동료 슬롯 (-1 = 없음)
        public int HandoffTicks;   // 그 동료를 기다리는 남은 틱
        public readonly int[] BackdoorUntilDs = new int[5];   // 판 36 연출: 백도어 컷이 이어지는 시각 (그 안에 받으면 백도어 캐치)
        public int BackdoorCatchId;   // 연출: 백도어 컷으로 공을 받은 선수 (그 뒤 2초 안에 쏘면 BackdoorId)
        public int BackdoorCatchDs;
        public int StepBackTicks; // 스텝백: 뒤로 빠지는 틱이 남았다
        public bool StepBackShot; // 방금 뒤로 빠졌다: 이번 판단의 슛에 가산
        public int StepBackX;    // 뒤로 빠질 자리
        public int StepBackY;
        public int StepInX;      // 먼저 치고 들어갈 자리
        public int StepInY;
        public int LastCatchX;   // 마지막 패스를 받은 자리 (앨리웁 판정)
        public int LastCatchY;
        public int TouchTicks;   // 이번에 공을 잡고 지난 틱
        public int ProbeTicks;   // 공 가진 선수의 드리블 탐색이 남은 틱
        public int ProbeX;
        public int ProbeY;
        public readonly int[] PaintTicks = new int[5]; // 공격 선수가 페인트에 연속으로 있었던 틱 (공이 프런트코트에 있을 때만 잰다)
        public readonly int[] DefPaintTicks = new int[5]; // 수비 선수가 맡은 선수 없이 페인트에 연속으로 있었던 틱 (수비 3초)
        public InboundKind NextInbound = InboundKind.Formation; // 다음 인바운드를 어디서 하나
        public SpatialBalance Bal = SpatialBalance.Initial;   // 규칙 판에 따른 조정 값 (판 12부터 V12)
        public bool LastShotsAndDeepThrees;  // 규칙 판 13: 쿼터 막판 마지막 슛 계산, 딥 쓰리 자리·표기
        public const int LastShotUnset = int.MinValue, LastShotNormal = -1;
        public int LastShotKeep = LastShotUnset;   // 이번 공격의 마지막 슛 시점 (남은 0.1초, 0 = 버저와 함께, -1 = 평소처럼)
        public bool InboundPasses;  // 규칙 판 11: 라인 밖 선수가 인바운드 패스를 한다 (아니면 넣는 선수가 그대로 몰고 들어온다)
        public bool CatchFirst;     // 규칙 판 15: 공을 잡은 그 순간(리바운드·스틸·인바운드 직후)에는 마지막 슛을 쏘지 않는다
        public bool ShotSense;       // 규칙 판 16: 공 가진 선수가 자기 슛 성공률을 농구 IQ만큼만 안다
        public bool Matchups;        // 규칙 판 16: 수비가 맡을 선수를 바꿀 수 있다 (스위치·속공 뒤 가까운 선수부터)
        private readonly System.Collections.Generic.List<(int A, int B)> _swaps = new System.Collections.Generic.List<(int A, int B)>();
        public int SwitchCount => _swaps.Count;
        public bool Inertia;         // 규칙 판 16: 이번 틱 속도는 직전 틱에 가던 방향의 속도 + 가속만큼까지 (꺾거나 서 있다 출발하면 느리다)
        public bool BodySpacing;     // 규칙 판 16: 움직인 뒤 몸이 겹친 두 선수를 떼어 놓는다
        public bool ReboundCarom;    // 규칙 판 16: 빗나간 슛은 쏜 자리의 반대편으로 많이 튄다 (아니면 12방향 고르게)
        public bool ReactiveDefense; // 규칙 판 16: 공을 막는 수비가 공격수의 목표가 아니라 직전 움직임을 보고 따라간다
        public bool DriveFinish;    // 규칙 판 28: 빈 길 마무리, 레이업·골밑슛·풋백 구분과 성공률, 레이업 도움 블록
        public bool PaintZones;     // 규칙 판 30: 골밑 슛은 림 4ft 안만 (그 밖 페인트는 미드레인지 계산의 플로터·훅슛)
        public bool ThreeBalance;   // 규칙 판 31: 3점 성공률 기울기를 낮추고 한 경기 3점 시도를 나눈다 (SpatialShotEval)
        public bool FreeThrowLane;  // 규칙 판 36: NBA 자유투 대형(FreeThrowLane), 리바운드를 잡는 선수가 순간 이동하지 않는다
        public int FtShooterSlot = -1;   // 판 36: 이번 자유투 슈터 슬롯 (공격 팀)
        public readonly bool[][] FtLane = { new bool[5], new bool[5] };   // 판 36: 자유투 레인 칸에 선 선수 [팀][슬롯]
        public bool HeaveStats;     // 규칙 판 33: 빗나간 장거리 버저 헤이브는 팀 야투 시도로만 센다 (SpatialPlays.IsHeave)
        public bool FromBackcourt;  // 규칙 판 33: 이번 공격(공격 리바운드 뒤는 새 플레이)이 백코트에서 시작했다
        public bool PositionRoles;  // 규칙 판 32: 포지션 역할(공격 중심·돌파·버티기·아웃렛·스크리너), 클러치 템포, 제자리 골밑슛, NBA식 어시스트
        public bool SelfCreated;    // 규칙 판 32: 지금 공 가진 선수가 공을 받은 뒤 스스로 수비를 제쳤다 (돌파·페이크·페이스 체인지·스텝백). 넣어도 어시스트가 아니다
        public int RimRangeNow =>PaintZones ? Court.RestrictedArea : Court.RimRange;   // 골밑 슛 거리 (0.1ft)
        public bool RimFinishRates; // 규칙 판 29: 골밑 마무리 성공률을 NBA 쪽으로, 림 앞에서 받아 꽂은 덩크는 앨리웁
        public bool PutbackNow;     // 규칙 판 28: 이번 판단이 공격 리바운드 바로 뒤의 골밑 슛 기회였다 (슛이 풋백으로 기록된다)
        public int DriveExtraTicks; // 규칙 판 28: 빈 길이라 이번 돌파를 더 이어 간 틱
        public bool StoppageInbounds; // 규칙 판 19: 테크니컬·플래그런트·수비 3초 자유투 뒤 인바운드로 다시 시작한다 (아니면 멈춘 자리에서 그대로 이어 간다)
        public bool PassTravel;     // 규칙 판 16: 리드 패스를 받는 선수가 그 자리로 순간 이동하지 않고 뛰어 들어가 받는다
        public int LeadRunTicks;    // 리드 패스를 받으러 뛰어 들어가는 틱 (공은 그 틱 끝에 닿는다)
        public int LeadX;
        public int LeadY;
        public bool AfterMadeBasket; // 방금 공격이 필드골 성공으로 끝났다 (규칙 판 15: 그 데드볼에는 교체하지 않는다)
        public bool QuarterSpread;  // 규칙 판 14: 2~4쿼터 시작에 센터라인에 일렬로 서지 않고 인바운드 대형으로 벌려 선다
        public int InboundTo = -1;  // 인바운드 패스를 받을 선수 (-1 = 패스 없음)
        public int NextInboundX;  // 데드볼이 난 공 자리 (그때의 공격 팀 좌표)
        public int NextInboundY;
        public readonly bool[] PaintJammed = new bool[5]; // 이번에 페인트에 있는 동안 수비에 막힌 적이 있다
        public int BlockX;       // 블록된 공이 떨어질 곳
        public int BlockY;
        public bool Crossed;     // 이번 공격에서 공이 프런트코트로 넘어왔다 (백코트 판정)
        public int FeintTicks;   // 페이크 돌파: 가는 척하는 틱이 남았다
        public bool CrossPending; // 페이크 뒤 반대쪽으로 꺾는 틱이 남았다
        public bool AroundPending; // 제친 수비를 스쳐 지나가는 틱이 남았다
        public int HesitateTicks; // 페이스 체인지: 느리게 끄는 틱이 남았다
        public bool BurstPending; // 끈 뒤 치고 나가는 틱이 남았다
        public int FakeX;
        public int FakeY;
        public int WayX;
        public int WayY;

        private readonly int[][] _targetX = { new int[5], new int[5] };
        private readonly int[][] _targetY = { new int[5], new int[5] };
        private readonly int[][] _units = { new int[5], new int[5] };
        private readonly int[][] _lastDx = { new int[5], new int[5] };   // 직전 틱에 실제로 움직인 거리 (수비가 보고 읽는 움직임)
        private readonly int[][] _lastDy = { new int[5], new int[5] };

        public readonly SpatialStyle[] Style = { SpatialStyle.Default, SpatialStyle.Default };   // 팀별 성향 (경기 시작 때 정한다)
        public SpatialStyle OffStyle => Style[OffSide];
        public SpatialStyle DefStyle => Style[DefSide];

        public int OffSide { get; private set; }
        public int DefSide => 1 - OffSide;
        public TeamState Off => G.Teams[OffSide];
        public TeamState Def => G.Teams[DefSide];

        public int Handler;
        public int ShotClock;
        public int AgeDs;
        public int DriveTicks;
        public int Primary;
        public SetPlay Play;      // 이번 공격의 세트 플레이
        public int PlayTicks;     // 대본이 자리를 정해 주는 남은 틱
        public int Star;          // 플레이의 주인공 슬롯
        public int Screener = -1;
        public bool Screened;
        public int Mirror = 1;
        public bool Push;        // 공을 잡자마자 뛰기로 했다 (공격 내내 서두른다)
        public bool BreakOff;    // 수비가 먼저 돌아와 속공 전개(레인 달리기·앞으로 패스)는 접었다
        public bool ZoneDefense;
        public bool Press;
        public bool PutbackChance;
        public int HelpSlot = -1;
        public int TrapSlot = -1;   // 더블팀을 간 수비 슬롯
        public int TrapTicks;
        public int TrapCooldown;

        public PlayerState? LastPasser;
        public int LastPasserSlot = -1;
        public int LastPassDs;
        public PlayerState? Solo;
        public bool HasPassed;

        public PossessionStart NextStart = PossessionStart.Inbound;
        public int NextHandler;

        public PlayerState HandlerState => Off.Court[Handler];
        public int BallX => X[OffSide][Handler];
        public int BallY => Y[OffSide][Handler];

        // 공격권이 넘어가면 같은 코트를 새 공격 팀 기준으로 뒤집는다 (선수는 그 자리 그대로다)
        public void FlipTo(int side)
        {
            if (side == OffSide) return;
            OffSide = side;
            for (int s = 0; s < 2; s++)
            {
                for (int i = 0; i < 5; i++)
                {
                    X[s][i] = -X[s][i];
                    Y[s][i] = Court.HoopGap - Y[s][i];
                }
            }
        }

        // 규칙 판 14 쿼터 시작 공격 대형 (공격 좌표, 0.1ft): PG는 인바운드 쪽 백코트에서 받고, 둘은 백코트 반대편·가운데, 둘은 프런트코트 양 윙
        // (인바운드 자리에서 가장 가까운 프런트코트 윙이 라인 밖으로 나가 넣는다)
        private static readonly int[] SpreadX = { 120, -120, 200, -200, 0 };
        private static readonly int[] SpreadY = { Court.HalfY + 70, Court.HalfY + 90, Court.HalfY - 110, Court.HalfY - 100, Court.HalfY - 170 };
        private const int SpreadDefGap = 50;   // 수비는 맡은 선수보다 자기 골대 쪽으로 5ft

        // 쿼터 시작: 공격 팀은 하프라인 뒤, 수비 팀은 자기 골대 쪽에 선다 (판 14부터는 인바운드 대형으로 벌려 선다)
        public void SetupFormation(int side)
        {
            OffSide = side;
            for (int i = 0; i < 5; i++)
            {
                if (QuarterSpread)
                {
                    X[side][i] = SpreadX[i];
                    Y[side][i] = SpreadY[i];
                    X[1 - side][i] = SpreadX[i] * 9 / 10;
                    Y[1 - side][i] = SpreadY[i] - SpreadDefGap;
                }
                else
                {
                    X[side][i] = (i - 2) * 70;
                    Y[side][i] = Court.HalfY + 60 + (i == 0 ? 140 : 40);
                    X[1 - side][i] = (i - 2) * 60;
                    Y[1 - side][i] = Court.HalfY - 80;
                }
                Stun[0][i] = Stun[1][i] = 0;
            }
            ClearCuts();
            NextStart = PossessionStart.Inbound;
            NextInbound = InboundKind.Formation;
            NextHandler = 0;
        }

        private const int TipJumperGap = 15;     // 뛰는 선수가 서클 중심에서 서는 거리 (재생과 같다)
        private const int TipCircleRadius = 75;  // 나머지 여덟이 서는 서클 둘레

        private const int TipLooseBp = 400;      // 4%는 쳐낸 공이 아무 데나 떨어져 가까운 선수(어느 팀이든)가 줍는다
        private const int TipLooseMinDist = 30;  // 떨어지는 자리: 중심에서 3~10ft
        private const int TipLooseMaxDist = 100;

        // 1쿼터·연장 시작 점프볼: 열 명이 센터 서클에 선다. 키 + 점프가 가장 큰 둘이 가운데, 나머지는 둘레에 양 팀이 번갈아 (재생의 TipSpot과 같은 배치).
        // 이긴 쪽(winner) 선수가 쳐낸 공은 자기 팀 나머지 넷 중 아무에게나 간다. 4%는 아무 데나 떨어져 가장 가까운 선수가 줍는다.
        // 돌려주는 값은 공을 잡은 팀 (좌표는 winner 기준으로 두고, 상대가 잡으면 Run이 뒤집는다)
        public int SetupTipOff(int winner)
        {
            OffSide = winner;
            int sign = winner == GameResult.HomeSide ? 1 : -1;   // 공격 팀 좌표: 홈이 공격이면 코트 +x(길이)는 -y, 코트 +y(너비)는 +x
            var jumper = new int[2];
            for (int s = 0; s < 2; s++)
            {
                jumper[s] = TipJumperSlot(s);
                int k = 0;
                for (int i = 0; i < 5; i++)
                {
                    Stun[s][i] = 0;
                    if (i == jumper[s])
                    {
                        // 제 진영 쪽 1.5ft: 홈은 코트 -x 쪽
                        int wx = s == GameResult.HomeSide ? -TipJumperGap : TipJumperGap;
                        X[s][i] = 0;
                        Y[s][i] = Court.HalfY - wx * sign;
                        continue;
                    }
                    int cell = k * 2 + (s == GameResult.HomeSide ? 0 : 1);
                    double angle = (cell + 0.5) * System.Math.PI / 4;
                    int rx = (int)System.Math.Round(System.Math.Cos(angle) * TipCircleRadius), ry = (int)System.Math.Round(System.Math.Sin(angle) * TipCircleRadius);
                    X[s][i] = ry * sign;
                    Y[s][i] = Court.HalfY - rx * sign;
                    k++;
                }
            }
            ClearCuts();
            NextStart = PossessionStart.Live;

            if (G.Rng.Chance(TipLooseBp))
            {
                // 루즈볼: 중심에서 3~10ft 아무 방향에 떨어지고 가장 가까운 선수가 달려가 줍는다
                int dist = G.Rng.NextInclusive(TipLooseMinDist, TipLooseMaxDist);
                double a = G.Rng.NextInt(360) * System.Math.PI / 180;
                int lx = (int)System.Math.Round(System.Math.Cos(a) * dist), ly = Court.HalfY + (int)System.Math.Round(System.Math.Sin(a) * dist);
                int bestSide = winner, bestSlot = 0, best = int.MaxValue;
                for (int s = 0; s < 2; s++)
                {
                    for (int i = 0; i < 5; i++)
                    {
                        if (i == jumper[s]) continue;   // 뛴 둘은 공중에 있어 못 줍는다
                        int d = Court.Dist(X[s][i], Y[s][i], lx, ly);
                        if (d < best) { best = d; bestSide = s; bestSlot = i; }
                    }
                }
                X[bestSide][bestSlot] = lx;
                Y[bestSide][bestSlot] = ly;
                NextHandler = bestSlot;
                return bestSide;
            }

            // 쳐낸 공: 자기 팀 나머지 넷 중 무작위
            int pick = G.Rng.NextInt(4);
            for (int i = 0; i < 5; i++)
            {
                if (i == jumper[winner]) continue;
                if (pick-- == 0) { NextHandler = i; break; }
            }
            return winner;
        }

        // 점프볼에 나서는 슬롯: 코트 위 다섯 중 키 + 점프가 가장 큰 선수
        public int TipJumperSlot(int side)
        {
            int best = -1, slot = 0;
            for (int i = 0; i < 5; i++)
            {
                int score = SpatialSimulator.TipScore(G.Teams[side].Court[i].Player);
                if (score > best) { best = score; slot = i; }
            }
            return slot;
        }

        // 데드볼: 다음 공격은 이 자리(지금 공격 팀 좌표)에서 가까운 사이드라인에서 넣는다
        public void InboundFromSideline(int x, int y)
        {
            NextInbound = InboundKind.Sideline;
            NextInboundX = x;
            NextInboundY = y;
        }

        // 보너스 전 수비 파울: 같은 팀이 그 자리(지금 공격 팀 좌표)에서 가까운 사이드라인에서 다시 넣는다
        public void InboundKeepingTheBall(int x, int y)
        {
            NextInbound = InboundKind.SidelineKeep;
            NextInboundX = x;
            NextInboundY = y;
        }

        // 다음 인바운드 자리 (지금 공격 팀 좌표). 정해진 자리가 없으면 false (예전 규칙의 쿼터 시작: 선 자리에서 몰고 나간다)
        public bool InboundSpot(out int x, out int y)
        {
            switch (NextInbound)
            {
                case InboundKind.Endline:
                    x = SpatialTuning.EndlineInboundX;
                    y = Court.HoopGap + SpatialTuning.EndlineInboundDepth;
                    return true;
                case InboundKind.Sideline:
                case InboundKind.SidelineKeep:
                    // 공격권이 바뀌었으면 자리는 뒤집혀 있다 (뒤집기 전 좌표를 저장했다)
                    bool flip = NextInbound == InboundKind.Sideline;
                    int sx = flip ? -NextInboundX : NextInboundX, sy = flip ? Court.HoopGap - NextInboundY : NextInboundY;
                    x = sx < 0 ? -Court.SideX : Court.SideX;
                    y = sy < Court.BaselineY ? Court.BaselineY : sy > Court.FarBaselineY ? Court.FarBaselineY : sy;
                    return true;
                default:
                    // 규칙 판 11의 2~4쿼터 시작: 하프라인 옆 사이드라인에서 넣는다
                    x = Court.SideX;
                    y = Court.HalfY;
                    return InboundPasses;
            }
        }

        // 공격 시작(이미 좌표를 뒤집은 뒤): 넣는 선수를 인바운드 자리에 세운다
        public void PlaceInbounder(int slot)
        {
            if (InboundSpot(out int x, out int y))
            {
                X[OffSide][slot] = x;
                Y[OffSide][slot] = y;
            }
            NextInbound = InboundKind.Formation;
        }

        // 공 가진 선수의 진행 중인 동작(돌파·페이크·페이스 체인지·스텝백)을 모두 접는다: 공이 손을 떠나거나 데드볼이 됐을 때
        public void ClearHandlerMoves()
        {
            DriveTicks = 0;
            FeintTicks = 0;
            CrossPending = false;
            AroundPending = false;
            HesitateTicks = 0;
            BurstPending = false;
            StepBackTicks = 0;
            StepBackShot = false;
            LeadRunTicks = 0;
            SideStepNow = false;
            SideStepShot = false;
            HandoffTo = -1;
            HandoffTicks = 0;
        }

        public void ClearCuts()
        {
            for (int i = 0; i < 5; i++)
            {
                Cut[i] = 0;
                Move[i] = OffBallMove.None;
                MoveTicks[i] = 0;
                PaintTicks[i] = 0;
                PaintJammed[i] = false;
            }
            TouchTicks = 0;
            ProbeTicks = 0;
        }

        // 이번 틱이 끝난 자리로 페인트 체류 시간을 잰다. 나가면 처음부터 다시 잰다.
        // 수비는 공격수가 팔 하나 거리 안에 없을 때만 센다 (수비 3초)
        public void CountPaintTime()
        {
            bool frontcourt = BallY <= Court.HalfY;
            for (int i = 0; i < 5; i++)
            {
                PaintTicks[i] = frontcourt && Court.InPaint(X[OffSide][i], Y[OffSide][i]) ? PaintTicks[i] + 1 : 0;
                if (PaintTicks[i] == 0) PaintJammed[i] = false;
                DefPaintTicks[i] = frontcourt && DefenderIdleInPaint(i) ? DefPaintTicks[i] + 1 : 0;
            }
        }

        // 수비 slot이 페인트에서 아무도 안 맡고 있다
        public bool DefenderIdleInPaint(int slot)
        {
            int x = X[DefSide][slot], y = Y[DefSide][slot];
            if (!Court.InPaint(x, y)) return false;
            Nearest(OffSide, x, y, out int dist);
            return dist > SpatialTuning.DefGuardDist;
        }

        // 수비 3초를 넘긴 수비 슬롯, 없으면 -1
        public int DefensiveThreeSecondViolator()
        {
            for (int i = 0; i < 5; i++)
            {
                if (DefPaintTicks[i] > SpatialTuning.ThreeSecondTicks) return i;
            }
            return -1;
        }

        public void ResetDefPaintTime()
        {
            for (int i = 0; i < 5; i++) DefPaintTicks[i] = 0;
        }

        // 수비에 막혀 못 나온 3초인가: 막힌 적이 있고 지금도 수비가 몸을 대고 있다
        public bool JammedByDefender(int slot)
        {
            if (!PaintJammed[slot]) return false;
            Nearest(DefSide, X[OffSide][slot], Y[OffSide][slot], out int dist);
            return dist <= SpatialTuning.PaintJamCallDist;
        }

        // 공이 프런트코트로 넘어온 뒤 하프라인 뒤로 다시 갔나
        public bool BackcourtViolation()
        {
            if (BallY > Court.HalfY) return Crossed;
            Crossed = true;
            return false;
        }

        // 3초를 넘긴 선수의 슬롯, 없으면 -1. 골대로 돌파하는 중인 선수는 봐준다
        public int ThreeSecondViolator()
        {
            for (int i = 0; i < 5; i++)
            {
                if (PaintTicks[i] <= SpatialTuning.ThreeSecondTicks) continue;
                if (i == Handler && DrivingNow) continue;
                return i;
            }
            return -1;
        }

        // 공을 넘겨받은 순간: 새 공 가진 선수는 하던 움직임을 그만두고, 판단 시간이 새로 시작된다
        public void OnCatch(int slot)
        {
            Move[slot] = OffBallMove.None;
            MoveTicks[slot] = 0;
            Cut[slot] = 0;
            TouchTicks = 0;
            ProbeTicks = 0;
            SelfCreated = false;   // 판 32 어시스트: 패스를 받은 뒤부터 다시 본다
        }

        // 좌표 (x, y)에 가장 가까운 side 팀 선수의 슬롯
        public int Nearest(int side, int x, int y, out int dist)
        {
            int best = 0, bestSq = int.MaxValue;
            for (int i = 0; i < 5; i++)
            {
                int sq = Court.DistSq(X[side][i], Y[side][i], x, y);
                if (sq < bestSq)
                {
                    bestSq = sq;
                    best = i;
                }
            }
            dist = Court.Isqrt(bestSq);
            return best;
        }

        // 슈터보다 골대에 가까운 수비 수 (속공 판단: 앞에 수비가 없으면 2대1 이상이다)
        public int DefendersAhead(int x, int y)
        {
            int rim = Court.DistSq(x, y, 0, 0), count = 0;
            for (int i = 0; i < 5; i++)
            {
                if (Court.DistSq(X[DefSide][i], Y[DefSide][i], 0, 0) < rim) count++;
            }
            return count;
        }

        // 속도: 스피드 60이면 전력으로 초당 18ft (틱당 9ft). 지치면 조금 느려진다
        public static int SpeedUnits(PlayerState p, int pct, int extraSpeed = 0)
        {
            int units = 50 + (p[RatingId.Speed] + extraSpeed) * 2 / 3;
            int energyPct = 85 + 15 * (p.Energy / 100) / (SimTuning.MaxEnergy / 100);
            return units * energyPct / 100 * pct / 100;
        }

        public void SetTarget(int side, int slot, int x, int y, int units)
        {
            _targetX[side][slot] = x;
            _targetY[side][slot] = y;
            _units[side][slot] = units;
        }

        // 모든 목표가 정해진 뒤 동시에 움직인다 (먼저 계산한 선수가 유리해지지 않게)
        public void ApplyMoves()
        {
            for (int s = 0; s < 2; s++)
            {
                for (int i = 0; i < 5; i++)
                {
                    if (Stun[s][i] > 0)
                    {
                        Stun[s][i]--;
                        _lastDx[s][i] = _lastDy[s][i] = 0;
                        continue;
                    }
                    Step(s, i);
                }
            }
            if (BodySpacing) SeparateBodies();
        }

        // 몸이 겹친 두 선수(같은 팀이든 상대든)를 이은 선을 따라 반씩 밀어 BodyGap만큼 떼어 놓는다. 한 번 밀어 생긴 겹침도 풀리게 두 번 돈다
        private void SeparateBodies()
        {
            int gap = SpatialTuning.BodyGap;
            for (int pass = 0; pass < SpatialTuning.BodyPasses; pass++)
            {
                for (int a = 0; a < 10; a++)
                {
                    for (int b = a + 1; b < 10; b++)
                    {
                        int sa = a / 5, ia = a % 5, sb = b / 5, ib = b % 5;
                        int dx = X[sb][ib] - X[sa][ia], dy = Y[sb][ib] - Y[sa][ia];
                        int d = Court.Isqrt(dx * dx + dy * dy);
                        if (d >= gap) continue;
                        if (d == 0)
                        {
                            // 같은 자리: 슬롯에 따라 옆으로 비킨다
                            dx = a < b ? 1 : -1;
                            dy = 0;
                            d = 1;
                        }
                        int push = gap - d;
                        int px = dx * push / d, py = dy * push / d;
                        X[sa][ia] = Clamp(X[sa][ia] - px / 2, -Court.SideX, Court.SideX);
                        Y[sa][ia] = Clamp(Y[sa][ia] - py / 2, Court.BaselineY, Court.FarBaselineY);
                        X[sb][ib] = Clamp(X[sb][ib] + px - px / 2, -Court.SideX, Court.SideX);
                        Y[sb][ib] = Clamp(Y[sb][ib] + py - py / 2, Court.BaselineY, Court.FarBaselineY);
                    }
                }
            }
        }

        // 이번 틱에 이 선수가 갈 자리를 share%만큼만 내다본 자리 (목표가 정해진 뒤에만 쓴다). 공을 막는 수비가 드리블 방향을 반쯤 읽을 때 쓴다
        public void PredictMove(int side, int slot, int sharePct, out int x, out int y)
        {
            x = X[side][slot];
            y = Y[side][slot];
            if (Stun[side][slot] > 0) return;
            int dx = _targetX[side][slot] - x, dy = _targetY[side][slot] - y;
            int d = Court.Isqrt(dx * dx + dy * dy);
            int units = _units[side][slot] * sharePct / 100;
            if (d <= units)
            {
                x = _targetX[side][slot];
                y = _targetY[side][slot];
                return;
            }
            x += dx * units / d;
            y += dy * units / d;
        }

        // 수비 슬롯 a와 b를 맞바꾼다: 수비는 늘 같은 번호의 공격수를 맡으니, 사람과 그 자리·상태를 함께 옮기면 맡는 선수가 바뀐다
        public void SwapDefenders(int a, int b)
        {
            if (a == b) return;
            SwapDefendersRaw(a, b);
            _swaps.Add((a, b));
        }

        // 그 공격에서 바꾼 매치업을 거꾸로 되돌린다 (그사이 6반칙으로 들어온 선수는 나간 선수의 원래 슬롯으로 간다)
        public void RestoreMatchups()
        {
            for (int k = _swaps.Count - 1; k >= 0; k--) SwapDefendersRaw(_swaps[k].A, _swaps[k].B);
            _swaps.Clear();
        }

        private void SwapDefendersRaw(int a, int b)
        {
            int s = DefSide;
            PlayerState[] court = Def.Court;
            (court[a], court[b]) = (court[b], court[a]);
            court[a].Slot = a;
            court[b].Slot = b;
            Swap(X[s], a, b);
            Swap(Y[s], a, b);
            Swap(Stun[s], a, b);
            Swap(DefPaintTicks, a, b);
            Swap(_targetX[s], a, b);
            Swap(_targetY[s], a, b);
            Swap(_units[s], a, b);
            Swap(_lastDx[s], a, b);
            Swap(_lastDy[s], a, b);
            TrapSlot = TrapSlot == a ? b : TrapSlot == b ? a : TrapSlot;
            HelpSlot = HelpSlot == a ? b : HelpSlot == b ? a : HelpSlot;
        }

        private static void Swap(int[] v, int a, int b) => (v[a], v[b]) = (v[b], v[a]);

        // 직전 틱의 움직임이 이어진다고 보고 share%만큼 앞을 내다본 자리. 방향을 바꾸는 순간에는 수비가 한 틱 늦는다
        public void ReadMove(int side, int slot, int sharePct, out int x, out int y)
        {
            x = X[side][slot] + _lastDx[side][slot] * sharePct / 100;
            y = Y[side][slot] + _lastDy[side][slot] * sharePct / 100;
        }

        // 직전 틱에 움직인 거리 (0.1ft): 레이업 판정(골대 쪽으로 움직였나)과 도움 블록(슈터 쪽으로 달려오나)
        public int LastDx(int side, int slot) => _lastDx[side][slot];
        public int LastDy(int side, int slot) => _lastDy[side][slot];

        private void Step(int side, int slot)
        {
            int fromX = X[side][slot], fromY = Y[side][slot];
            StepTo(side, slot);
            _lastDx[side][slot] = X[side][slot] - fromX;
            _lastDy[side][slot] = Y[side][slot] - fromY;
        }

        private void StepTo(int side, int slot)
        {
            int dx = _targetX[side][slot] - X[side][slot];
            int dy = _targetY[side][slot] - Y[side][slot];
            int d = Court.Isqrt(dx * dx + dy * dy);
            int units = _units[side][slot];
            if (Inertia && d > 0) units = System.Math.Min(units, InertiaCap(side, slot, dx, dy, d));
            if (d <= units)
            {
                X[side][slot] = _targetX[side][slot];
                Y[side][slot] = _targetY[side][slot];
            }
            else
            {
                X[side][slot] += dx * units / d;
                Y[side][slot] += dy * units / d;
            }
            X[side][slot] = Clamp(X[side][slot], -Court.SideX, Court.SideX);
            Y[side][slot] = Clamp(Y[side][slot], Court.BaselineY, Court.FarBaselineY);
        }

        private static int Clamp(int v, int min, int max) => v < min ? min : v > max ? max : v;

        // 이번 틱에 낼 수 있는 속도: 직전 틱 움직임 중 이번 방향 성분 + 가속. 정반대로 꺾으면 가속만큼만 (멈췄다 다시 출발)
        private int InertiaCap(int side, int slot, int dx, int dy, int d)
        {
            long along = ((long)_lastDx[side][slot] * dx + (long)_lastDy[side][slot] * dy) / d;
            return (int)System.Math.Max(0, along) + SpatialTuning.AccelUnits;
        }

        public void RecordFrame()
        {
            Record(HandlerState.Player.Id, BallX, BallY, HandlerMove);
            HandlerMove = SpatialTrace.MoveNone;
        }

        // 슛이 떠 있어 공을 가진 선수가 없다. (landingX, landingY)는 공이 떨어질 곳
        public void RecordAirFrame(int landingX, int landingY) => Record(0, landingX, landingY);

        // 자유투 한 개: 슈터가 라인에서 공을 쥔 장면 (시계는 멈춰 있어 시각은 앞 프레임과 같다)
        public void RecordFreeThrowFrame(PlayerState shooter, int lineX, int lineY) => Record(shooter.Player.Id, lineX, lineY);

        private void Record(int holderId, int ballX, int ballY, int handlerMove = SpatialTrace.MoveNone)
        {
            if (Trace == null) return;
            Trace.Begin(G.NowDs, OffSide, holderId, G.Events.Count, ballX, ballY, holderId != 0 ? TrapSlot : -1, handlerMove, ScreenerId, SwitchId, BackdoorId);
            ScreenerId = 0;
            SwitchId = 0;
            BackdoorId = 0;
            for (int s = 0; s < 2; s++)
            {
                for (int i = 0; i < 5; i++) Trace.AddPlayer(G.Teams[s].Court[i].Player.Id, X[s][i], Y[s][i]);
            }
        }
    }
}
