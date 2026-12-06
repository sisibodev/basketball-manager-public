using System.Collections.Generic;

namespace Basketball.Sim.SpatialSim
{
    // 재생용 좌표 기록 (선택 항목: SpatialOptions.RecordTrace). 틱마다 10명의 Id·좌표를 평평한 배열에 쌓는다.
    // 좌표는 그 순간 공격 팀 기준 (골대가 원점, 단위 0.1ft). 해시·저장 형식에는 들어가지 않는다
    public sealed class SpatialTrace
    {
        private const int HeaderStride = 11;

        // 공 가진 선수가 이 프레임으로 오는 동안 한 돌파 동작
        public const int MoveNone = 0, MoveFeint = 1, MoveCross = 2, MoveDrive = 3, MoveStepBack = 4, MoveHesitate = 5, MoveBurst = 6, MoveStepIn = 7,
            MoveInbound = 8,   // 라인 밖에서 공을 들고 인바운드 패스를 기다린다 (규칙 판 11, 드리블하지 않는다)
            MoveSideStep = 9,  // 규칙 판 36: 옆으로 빠지는 사이드스텝 (스텝백의 옆 방향)
            MoveSpin = 10;     // 규칙 판 36: 앞을 막은 수비를 몸을 돌려 제치는 스핀 무브 (연출 표시, 돌파와 같다)
        private const int PlayerStride = 3;
        private const int Players = 10;
        private const int Stride = HeaderStride + Players * PlayerStride;
        internal const int FrameStride = Stride;

        private readonly List<int> _data = new List<int>();

        public SpatialTrace()
        {
        }

        private SpatialTrace(IEnumerable<int> data) => _data.AddRange(data);

        // 보관용 (TraceCodec): 평평한 배열 전체의 복사본과 그 배열에서 다시 만든 기록
        internal int[] ToRaw() => _data.ToArray();

        internal static SpatialTrace FromRaw(int[] data)
        {
            if (data.Length % Stride != 0) throw new System.ArgumentException("not a whole number of frames", nameof(data));
            return new SpatialTrace(data);
        }

        public int FrameCount => _data.Count / Stride;

        public int TimeDs(int frame) => _data[frame * Stride];
        public int OffenseSide(int frame) => _data[frame * Stride + 1];
        public int BallHolderId(int frame) => _data[frame * Stride + 2]; // 0 = 공이 떠 있다
        public int EventCount(int frame) => _data[frame * Stride + 3];   // 이 프레임까지 쌓인 GameResult.Events 수
        public int BallX(int frame) => _data[frame * Stride + 4];        // 가진 선수의 좌표, 떠 있으면 떨어질 곳
        public int BallY(int frame) => _data[frame * Stride + 5];
        public int TrapSlot(int frame) => _data[frame * Stride + 6];   // 더블팀을 간 수비 슬롯, 없으면 -1
        public int HandlerMove(int frame) => _data[frame * Stride + 7]; // 앞 프레임에서 이 프레임으로 오는 동안의 돌파 동작 (Move*)
        public int ScreenerId(int frame) => _data[frame * Stride + 8];  // 앞 프레임에서 이 프레임으로 오는 동안 스크린을 걸어 수비를 막은 공격 선수 (없으면 0. 연출용)
        public int SwitchId(int frame) => _data[frame * Stride + 9];    // 그동안 스크린에 바꿔 막아 공 가진 선수를 새로 맡은 수비 (없으면 0. 연출용)
        public int BackdoorId(int frame) => _data[frame * Stride + 10]; // 그동안 백도어 컷으로 공을 받아 2초 안에 슛한 선수 (없으면 0. 연출용)

        public int PlayerId(int frame, int side, int slot) => _data[At(frame, side, slot)];
        public int X(int frame, int side, int slot) => _data[At(frame, side, slot) + 1];
        public int Y(int frame, int side, int slot) => _data[At(frame, side, slot) + 2];

        private static int At(int frame, int side, int slot) =>
            frame * Stride + HeaderStride + (side * 5 + slot) * PlayerStride;

        internal void Begin(int timeDs, int offenseSide, int ballHolderId, int eventCount, int ballX, int ballY, int trapSlot = -1, int handlerMove = MoveNone, int screenerId = 0, int switchId = 0, int backdoorId = 0)
        {
            _data.Add(timeDs);
            _data.Add(offenseSide);
            _data.Add(ballHolderId);
            _data.Add(eventCount);
            _data.Add(ballX);
            _data.Add(ballY);
            _data.Add(trapSlot);
            _data.Add(handlerMove);
            _data.Add(screenerId);
            _data.Add(switchId);
            _data.Add(backdoorId);
        }

        internal void AddPlayer(int id, int x, int y)
        {
            _data.Add(id);
            _data.Add(x);
            _data.Add(y);
        }
    }
}
