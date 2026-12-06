using System.IO;
using UnityEditor;
using UnityEngine;

namespace Basketball.Unity.Editor
{
    // 저장소 루트의 data/(팩·규정 JSON)를 StreamingAssets/data로 복사한다. 원본은 data/ 하나이고
    // StreamingAssets/data는 git에 넣지 않는다. 에디터가 열릴 때마다 내용이 다른 파일만 덮어쓴다
    [InitializeOnLoad]
    public static class DataSync
    {
        // 폴더와 그 안에서 복사할 파일 (패치노트는 배포 zip에 넣는 글 그대로: PatchNotes)
        private static readonly (string folder, string pattern)[] Folders = { ("packs", "*.json"), ("history", "*.json"), ("rules", "*.json"), ("patchnotes", "*.txt") };

        // 에디터 로딩(임포트) 도중에 Refresh하지 않도록 로딩이 끝난 뒤에 돈다.
        // 배치 모드(-runTests, -executeMethod)는 delayCall보다 먼저 시작할 수 있어 바로 복사한다
        static DataSync()
        {
            if (Application.isBatchMode) Sync();
            else EditorApplication.delayCall += Sync;
        }

        public static string RepoData => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "data"));

        public static string Destination => Path.Combine(Application.dataPath, "StreamingAssets", "data");

        // 공개판 빌드(-edition public)에 넣지 않는 실제 리그 데이터: 지금 리그 팩과 시작 연도 자료 폴더
        private static readonly string[] RealFiles = { Path.Combine("packs", "real.json") };
        private static readonly string[] RealFolders = { "history" };

        // StreamingAssets/data에서 실제 리그 데이터를 지운다 (원본 data/는 그대로라 다음 Sync가 다시 복사한다)
        public static void RemoveRealData()
        {
            foreach (string file in RealFiles)
            {
                string path = Path.Combine(Destination, file);
                if (File.Exists(path)) File.Delete(path);
                if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
            }
            foreach (string folder in RealFolders)
            {
                string path = Path.Combine(Destination, folder);
                if (Directory.Exists(path)) Directory.Delete(path, true);
                if (File.Exists(path + ".meta")) File.Delete(path + ".meta");
            }
            AssetDatabase.Refresh();
            Debug.Log("DataSync: removed real-league data from StreamingAssets/data (public build)");
        }

        [MenuItem("Basketball/Sync Data")]
        public static void Sync()
        {
            if (!Directory.Exists(RepoData))
            {
                Debug.LogWarning($"DataSync: {RepoData} not found, StreamingAssets/data not updated");
                return;
            }

            int copied = 0;
            foreach ((string folder, string pattern) in Folders)
            {
                string from = Path.Combine(RepoData, folder);
                if (!Directory.Exists(from)) continue;
                string to = Path.Combine(Destination, folder);
                Directory.CreateDirectory(to);
                foreach (string src in Directory.GetFiles(from, pattern))
                {
                    string dst = Path.Combine(to, Path.GetFileName(src));
                    string content = File.ReadAllText(src);
                    if (File.Exists(dst) && File.ReadAllText(dst) == content) continue;
                    File.WriteAllText(dst, content);
                    copied++;
                }
            }
            if (copied > 0)
            {
                Debug.Log($"DataSync: copied {copied} data file(s) to StreamingAssets/data");
                AssetDatabase.Refresh();
            }
        }
    }
}
