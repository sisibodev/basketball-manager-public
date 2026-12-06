using System;
using System.Collections.Generic;
using System.Reflection;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;

namespace Basketball.Unity.Tests
{
    // 여러 테스트가 똑같이 굴리는 시즌 진행을 한 번만 굴린다. 처음 부른 테스트는 굴린 그 커리어를, 다음부터는 굴린 직후 모습의 복사본을 받는다.
    // 만드는 동안 고정된 등번호(JerseyNumbers.Pin)도 기억했다가 복사본을 줄 때 다시 고정한다 (새로 만든 것과 같게)
    internal static class TestCareers
    {
        private sealed class Entry
        {
            public object Master;                      // 굴린 직후의 복사본. 테스트는 이것을 직접 쓰지 않고 그 복사본을 받는다
            public KeyValuePair<int, int>[] Pins;      // 만드는 동안 고정된 등번호 (마지막 값)
        }

        private static readonly Dictionary<string, Entry> Built = new Dictionary<string, Entry>();

        public static T Get<T>(string key, Func<T> build) where T : class
        {
            if (Built.TryGetValue(key, out Entry entry))
            {
                foreach (KeyValuePair<int, int> pin in entry.Pins) JerseyNumbers.Pin(pin.Key, pin.Value);
                return TestDeepClone.Of((T)entry.Master);
            }

            // 만드는 동안의 고정만 따로 모은다. 끝나면 원래 표 위에 그대로 얹는다 (원래 순서대로 Pin한 것과 같은 결과)
            Dictionary<int, int> pinned = PinnedTable();
            var before = new Dictionary<int, int>(pinned);
            pinned.Clear();
            Dictionary<int, int> during;
            T built;
            try
            {
                built = build();
            }
            finally
            {
                during = new Dictionary<int, int>(pinned);
                pinned.Clear();
                foreach (KeyValuePair<int, int> kv in before) pinned[kv.Key] = kv.Value;
                foreach (KeyValuePair<int, int> kv in during) pinned[kv.Key] = kv.Value;
            }
            Built[key] = new Entry { Master = TestDeepClone.Of(built), Pins = new List<KeyValuePair<int, int>>(during).ToArray() };
            return built;
        }

        // JerseyNumbers의 고정 표 (테스트 TearDown이 ClearPins로 비운다)
        private static Dictionary<int, int> PinnedTable() =>
            (Dictionary<int, int>)typeof(JerseyNumbers).GetField("Pinned", BindingFlags.Static | BindingFlags.NonPublic).GetValue(null);

        // ── 여러 묶음이 같은 순서로 굴리는 커리어 (SG 슈터 195cm, 등번호 7) ──

        public static PlayerCareerSession New(string packId, ulong seed, int games) =>
            PlayerCareerSession.NewCareer(UnityPackLoader.Load(packId), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, games);

        // 가상 리그: 정규 시즌이 끝나 플레이인(또는 플레이오프)에 들어선 날까지 SimulateDay
        public static PlayerCareerSession AtPlayoffs(ulong seed, int games) =>
            Get($"fictional {seed} {games} at playoffs", () =>
            {
                PlayerCareerSession p = New("fictional", seed, games);
                while (p.Season.Phase < SeasonPhase.Playoffs) p.SimulateDay();
                return p;
            });

        // 위에서 이어서 1라운드 대진이 나올 때까지(또는 시즌 끝까지) SimulateDay.
        // 처음부터 `while (Playoffs == null && !IsFinished) SimulateDay()`로 굴린 것과 같은 하루들이다 (정규 시즌 동안은 대진이 없다)
        public static PlayerCareerSession AtPlayoffBracket(ulong seed, int games) =>
            Get($"fictional {seed} {games} at bracket", () =>
            {
                PlayerCareerSession p = AtPlayoffs(seed, games);
                while (p.Season.Playoffs == null && !p.IsFinished) p.SimulateDay();
                return p;
            });

        // 위에서 이어서 시즌 끝까지 SimulateDay, 시상식 두 번 확인 (아직 시즌 마무리 전)
        public static PlayerCareerSession Finished(ulong seed, int games) =>
            Get($"fictional {seed} {games} finished", () =>
            {
                PlayerCareerSession p = AtPlayoffBracket(seed, games);
                while (!p.IsFinished) p.SimulateDay();
                p.SeeAwards(p.PendingAwards);
                p.SeeAwards(p.PendingAwards);
                return p;
            });
    }
}
