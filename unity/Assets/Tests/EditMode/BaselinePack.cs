using System.IO;
using Basketball.Sim.Data;
using Basketball.Unity.Data;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 움직임·장면 테스트의 기준 리그: 예전 가상 리그 팩 (선수를 모두 생성). 기준값이 이 리그의 경기에 맞춰져 있다.
    // 원본은 시뮬 테스트와 같은 tests/Basketball.Sim.Tests/Fixtures/packs/generated-fictional.json (게임의 가상 리그 팩은 바뀌어도 된다)
    internal static class BaselinePack
    {
        public static string FilePath => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "tests", "Basketball.Sim.Tests", "Fixtures", "packs", "generated-fictional.json"));

        public static DataPack Load() => UnityPackLoader.Parse(File.ReadAllText(FilePath), "generated-fictional.json");
    }
}
