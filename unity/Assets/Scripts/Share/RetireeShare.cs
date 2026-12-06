using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Offseasons;
using UnityEngine;

namespace Basketball.Unity.Share
{
    public enum ShareListState { Fetching, Connected, Offline }

    public enum ShareUploadState { NotYet, Uploading, Failed, Done }

    // 은퇴 선수 공유 (작업 69). 게임을 켜고 타이틀 화면에서 목록을 한 번 받아 파일로 남기고(못 받으면 마지막 목록),
    // 은퇴 화면의 [서버에 올리기]로 한 명씩 올린다. 설정 파일이 없는 빌드(내 빌드 · 공개판)는 Enabled = false로 모두 숨는다
    public static class RetireeShare
    {
        private static IRetireeShareClient _client;
        private static bool _clientLoaded;
        private static bool _fetchStarted;
        private static List<SharedRetiree> _entries;
        private static readonly Dictionary<string, ShareUploadState> States = new Dictionary<string, ShareUploadState>();
        private static readonly Dictionary<string, string> PendingIds = new Dictionary<string, string>();

        // 목록을 받았거나 못 받았을 때 (타이틀 화면이 다시 그린다)
        public static event Action Changed;

        public static IRetireeShareClient Client
        {
            get
            {
                if (_clientLoaded) return _client;
                _clientLoaded = true;
                RetireeShareConfig config = RetireeShareConfig.Load(Application.streamingAssetsPath);
                _client = config == null ? null : new RetireeShareClient(config);
                return _client;
            }
        }

        public static bool Enabled => Client != null;

        // 시험용: 가짜 클라이언트로 바꾸고(null = 기능 꺼짐) 상태를 처음으로
        public static void UseClient(IRetireeShareClient client)
        {
            _client = client;
            _clientLoaded = true;
            _fetchStarted = false;
            _entries = null;
            ListState = ShareListState.Fetching;
            ListDate = null;
            States.Clear();
            PendingIds.Clear();
            Changed = null;
        }

        // ── 받아 온 목록 ──

        public static ShareListState ListState { get; private set; } = ShareListState.Fetching;
        public static DateTime? ListDate { get; private set; }   // 지금 목록을 받은 때 (한 번도 못 받았으면 null)
        public static int ListCount => Entries.Count;

        private static List<SharedRetiree> Entries
        {
            get
            {
                if (_entries != null) return _entries;
                _entries = new List<SharedRetiree>();
                (string body, DateTime fetchedAt)? cached = RetireeShareStore.LoadList();
                List<SharedRetiree> list = cached == null ? null : RetireeShareJson.ParseList(cached.Value.body);
                if (list != null)
                {
                    _entries = list;
                    ListDate = cached.Value.fetchedAt;
                }
                return _entries;
            }
        }

        // 게임을 켠 뒤 한 번만 받는다 (두 번째부터는 아무것도 안 한다)
        public static void FetchOnce()
        {
            if (!Enabled || _fetchStarted) return;
            _fetchStarted = true;
            _ = Entries;   // 받는 동안은 마지막 목록의 수를 보여 준다
            ListState = ShareListState.Fetching;
            Client.FetchAll((ok, body) =>
            {
                List<SharedRetiree> list = ok ? RetireeShareJson.ParseList(body) : null;
                if (list != null)
                {
                    DateTime now = DateTime.Now;
                    _entries = list;
                    ListDate = now;
                    ListState = ShareListState.Connected;
                    RetireeShareStore.SaveList(body, now);
                }
                else
                {
                    ListState = ShareListState.Offline;
                }
                Changed?.Invoke();
            });
        }

        // 이번 오프시즌 드래프트에 쓸 목록 (기능이 없는 빌드 · 옵션에서 서버 선수를 껐으면 빈 목록). 내가 올린 선수(이 기기 기록 · 내 닉네임)는 뺀다
        public static SharedRetireePool Pool()
        {
            if (!Enabled || !RetireeShareStore.ServerPlayersOn) return SharedRetireePool.Empty;
            List<SharedRetiree> entries = Entries;
            string mine = RetireeShareStore.Nickname;
            IEnumerable<string> own = RetireeShareStore.Uploads.Select(u => u.Id)
                .Concat(entries.Where(e => mine != null && e.Nickname == mine).Select(e => e.Id));
            return new SharedRetireePool(entries, own);
        }

        // ── 올리기 ──

        // 그 커리어 선수의 올리기 상태 (이 기기에 올린 기록이 있으면 Done)
        public static ShareUploadState StateOf(string careerKey)
        {
            if (RetireeShareStore.UploadOf(careerKey) != null) return ShareUploadState.Done;
            return States.TryGetValue(careerKey, out ShareUploadState s) ? s : ShareUploadState.NotYet;
        }

        // 그 커리어 선수의 서버 Id (다시 눌러도 같은 Id: 서버가 중복으로 받는다)
        public static string IdFor(string careerKey)
        {
            RetireeUpload done = RetireeShareStore.UploadOf(careerKey);
            if (done != null) return done.Id;
            if (!PendingIds.TryGetValue(careerKey, out string id)) PendingIds[careerKey] = id = Guid.NewGuid().ToString();
            return id;
        }

        // 올린다 (이미 올리는 중 · 올렸으면 아무것도 안 한다). 끝나면 changed. 성공하면 닉네임을 기기에 정해 둔다
        public static void Upload(string careerKey, SharedRetiree retiree, Action changed)
        {
            if (!Enabled) throw new InvalidOperationException("retiree sharing is not configured in this build");
            if (retiree == null) throw new ArgumentNullException(nameof(retiree));
            ShareUploadState now = StateOf(careerKey);
            if (now == ShareUploadState.Uploading || now == ShareUploadState.Done) return;
            if (!RetireeShareJson.IsUploadable(retiree)) throw new ArgumentException("retiree cannot be uploaded (name, nickname or height)", nameof(retiree));
            States[careerKey] = ShareUploadState.Uploading;
            Client.Upload(RetireeShareJson.ToUploadJson(retiree), ok =>
            {
                if (ok)
                {
                    if (RetireeShareStore.Nickname == null) RetireeShareStore.Nickname = retiree.Nickname;
                    RetireeShareStore.AddUpload(new RetireeUpload
                    {
                        Id = retiree.Id, CareerKey = careerKey, Name = retiree.KoreanName, Nickname = retiree.Nickname, Date = RetireeShareJson.Day(DateTime.Now),
                    });
                    PendingIds.Remove(careerKey);
                }
                States[careerKey] = ok ? ShareUploadState.Done : ShareUploadState.Failed;
                changed?.Invoke();
            });
        }
    }
}
