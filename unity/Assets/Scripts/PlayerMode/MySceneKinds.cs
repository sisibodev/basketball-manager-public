using System;
using System.Collections.Generic;
using Basketball.Sim.Game;

namespace Basketball.Unity.PlayerMode
{
    // 내 장면의 종류 (내 플레이 보기의 "볼 장면" 체크, 작업 목록 66 · 확정 시안 B안). 묶인 장면은 여러 종류를 함께 가진다
    [Flags]
    public enum MySceneKind
    {
        None = 0,
        Score = 1 << 0,      // 득점: 슛 성공(앤드원 · 버저비터 · 앨리웁 포함), 자유투 성공
        Miss = 1 << 1,       // 슛 실패: 슛 실패, 블록 당함, 자유투 실패
        Assist = 1 << 2,
        Rebound = 1 << 3,    // 공격 · 수비 리바운드
        Steal = 1 << 4,
        Block = 1 << 5,
        Turnover = 1 << 6,
        Foul = 1 << 7,       // 내 파울, 얻은 파울(슈팅 파울 얻음 · 차징 유도 · 테크니컬 · 플래그런트)
        All = (1 << 8) - 1,
    }

    public static class MySceneKinds
    {
        // 체크 줄 순서 (첫 줄 다섯 · 둘째 줄 셋)
        public static readonly MySceneKind[] Order =
        {
            MySceneKind.Score, MySceneKind.Miss, MySceneKind.Assist, MySceneKind.Rebound, MySceneKind.Steal,
            MySceneKind.Block, MySceneKind.Turnover, MySceneKind.Foul,
        };

        public const int FirstRow = 5;

        public static string Name(MySceneKind kind)
        {
            switch (kind)
            {
                case MySceneKind.Score: return "득점";
                case MySceneKind.Miss: return "슛 실패";
                case MySceneKind.Assist: return "어시스트";
                case MySceneKind.Rebound: return "리바운드";
                case MySceneKind.Steal: return "스틸";
                case MySceneKind.Block: return "블록";
                case MySceneKind.Turnover: return "턴오버";
                case MySceneKind.Foul: return "파울";
                default: return "";
            }
        }

        // 내 일 하나의 종류 (drawn = 내가 파울을 얻었다). 패스는 어시스트가 된 것만 장면이 된다
        public static MySceneKind Of(GameEvent e, bool drawn)
        {
            if (drawn) return MySceneKind.Foul;
            switch (e.Type)
            {
                case GameEventType.Shot:
                case GameEventType.FreeThrow:
                    return e.Made ? MySceneKind.Score : MySceneKind.Miss;
                case GameEventType.Pass: return MySceneKind.Assist;
                case GameEventType.Rebound: return MySceneKind.Rebound;
                case GameEventType.Steal: return MySceneKind.Steal;
                case GameEventType.Block: return MySceneKind.Block;
                case GameEventType.Turnover: return MySceneKind.Turnover;
                case GameEventType.Foul: return MySceneKind.Foul;
                default: return MySceneKind.None;
            }
        }

        // 켠 종류가 하나라도 들어 있는 장면인가 (묶인 장면은 하나만 켜져 있어도 재생한다)
        public static bool Shows(MyScene scene, MySceneKind on) => (scene.Kinds & on) != 0;

        // 지금 보고 있는 켠 종류 장면 순번 (없으면 -1)
        public static int At(IReadOnlyList<MyScene> scenes, int timeDs, MySceneKind on)
        {
            int i = MyScenes.At(scenes, timeDs);
            return i >= 0 && Shows(scenes[i], on) ? i : -1;
        }

        // 지금 이후 첫 켠 종류 장면 순번 (없으면 -1)
        public static int Next(IReadOnlyList<MyScene> scenes, int timeDs, MySceneKind on)
        {
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].StartDs > timeDs && Shows(scenes[i], on)) return i;
            }
            return -1;
        }

        // timeDs 전에 끝난 마지막 켠 종류 장면 순번 (없으면 -1)
        public static int Previous(IReadOnlyList<MyScene> scenes, int timeDs, MySceneKind on)
        {
            int prev = -1;
            for (int i = 0; i < scenes.Count && scenes[i].EndDs <= timeDs; i++)
            {
                if (Shows(scenes[i], on)) prev = i;
            }
            return prev;
        }
    }
}
