using System;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

namespace Basketball.Unity.Share
{
    // 서버 두 길 (시험은 가짜 클라이언트로 바꾼다). 결과는 메인 스레드에서 done으로 돌려준다
    public interface IRetireeShareClient
    {
        // 목록 전체: 성공이면 (true, 받은 글), 실패면 (false, null)
        void FetchAll(Action<bool, string> done);

        // 한 명 올리기: 서버가 받았으면(새로 · 중복 모두) true
        void Upload(string json, Action<bool> done);
    }

    // UnityWebRequest로 서버와 이야기한다 (10초 안에 답이 없으면 실패)
    public sealed class RetireeShareClient : IRetireeShareClient
    {
        private const int TimeoutSeconds = 10;
        private readonly RetireeShareConfig _config;

        public RetireeShareClient(RetireeShareConfig config) => _config = config ?? throw new ArgumentNullException(nameof(config));

        public void FetchAll(Action<bool, string> done)
        {
            UnityWebRequest req = UnityWebRequest.Get(_config.ListUrl);
            Send(req, ok => done(ok, ok ? req.downloadHandler.text : null));
        }

        public void Upload(string json, Action<bool> done)
        {
            var req = new UnityWebRequest(_config.ListUrl, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)),
                downloadHandler = new DownloadHandlerBuffer(),
            };
            req.SetRequestHeader("Content-Type", "application/json");
            req.SetRequestHeader("X-Upload-Key", _config.UploadKey);
            Send(req, done);
        }

        private static void Send(UnityWebRequest req, Action<bool> done)
        {
            req.timeout = TimeoutSeconds;
            UnityWebRequestAsyncOperation op = req.SendWebRequest();
            op.completed += _ =>
            {
                bool ok = req.result == UnityWebRequest.Result.Success && req.responseCode >= 200 && req.responseCode < 300;
                if (!ok) Debug.LogWarning($"retiree share {req.method} failed: {req.responseCode} {req.error}");
                try
                {
                    done(ok);
                }
                finally
                {
                    req.Dispose();
                }
            };
        }
    }
}
