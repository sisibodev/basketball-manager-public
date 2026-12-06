using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Share;
using Basketball.Unity.Title;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Basketball.Unity.Tests
{
    // 작업 69 은퇴 선수 공유: 설정 · 글 검사 · 목록 받기(오프라인이면 마지막 목록) · 내 선수 빼기 · 올리기 상태(아직/올리는 중/실패/완료/이미 올림) ·
    // 은퇴 화면 버튼과 올리기 창 · 타이틀 알약 · 남의 선수 꼬리표. 서버 대신 가짜 클라이언트를 쓴다
    public sealed class RetireeShareTests
    {
        private sealed class FakeClient : IRetireeShareClient
        {
            public bool FetchOk = true, UploadOk = true, Defer;
            public string ListBody = "{\"count\":0,\"retirees\":[]}";
            public readonly List<string> Uploaded = new List<string>();
            private Action<bool> _pending;

            public void FetchAll(Action<bool, string> done) => done(FetchOk, FetchOk ? ListBody : null);

            public void Upload(string json, Action<bool> done)
            {
                Uploaded.Add(json);
                if (Defer) _pending = done;
                else done(UploadOk);
            }

            public void Finish(bool ok)
            {
                Action<bool> p = _pending;
                _pending = null;
                p(ok);
            }
        }

        private Camera _camera;
        private string _cache;

        [SetUp]
        public void SetUp()
        {
            _camera = new GameObject("Camera").AddComponent<Camera>();
            _cache = Path.Combine(Path.GetTempPath(), "retiree-share-tests-" + Guid.NewGuid().ToString("N"));
            RetireeShareStore.KeyPrefix = "test.share.";
            RetireeShareStore.CacheFolder = _cache;
            RetireeShareStore.ClearForTests();
        }

        [TearDown]
        public void TearDown()
        {
            RetireeShareStore.ClearForTests();
            RetireeShareStore.KeyPrefix = "share.";
            RetireeShareStore.CacheFolder = null;
            RetireeShare.UseClient(null);
            if (Directory.Exists(_cache)) Directory.Delete(_cache, true);
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
            {
                Object.DestroyImmediate(go);
            }
        }

        private static SharedRetiree Sample(string id = "srv-aaaa-0001", string nickname = "농구왕", string name = "강도윤") => new SharedRetiree
        {
            Id = id, Nickname = nickname, FirstName = "", LastName = name, Primary = Position.SG, HeightCm = 196,
            Strengths = new[] { RatingId.Three, RatingId.Speed, RatingId.IQ }, Skills = new[] { (SkillId)0, (SkillId)1 },
            PeakOvr = 99, Seasons = 19, Mvps = 1, Titles = 2,
        };

        private static string ListOf(params SharedRetiree[] rs) => "{\"count\":" + rs.Length + ",\"retirees\":[" + string.Join(",", rs.Select(RetireeShareJson.ToUploadJson)) + "]}";

        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray();

        private static string[] Texts(Shell shell) => Texts(shell.transform.root);

        private static Transform FindDeep(Transform root, string name) =>
            root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        // ── 설정 · 글 ──

        [Test]
        public void Config_NeedsHttpsAndAKey_ElseTheFeatureHides()
        {
            Assert.That(RetireeShareConfig.Parse(RetireeShareConfig.ToJson("https://share.example.dev/", "k-123")).ListUrl, Is.EqualTo("https://share.example.dev/retirees"));
            Assert.That(RetireeShareConfig.Parse(RetireeShareConfig.ToJson("http://share.example.dev", "k")), Is.Null);
            Assert.That(RetireeShareConfig.Parse(RetireeShareConfig.ToJson("https://share.example.dev", "")), Is.Null);
            Assert.That(RetireeShareConfig.Parse("{not json"), Is.Null);
            Assert.That(RetireeShareConfig.Load(_cache), Is.Null);   // 파일 없음

            RetireeShare.UseClient(null);
            Assert.That(RetireeShare.Enabled, Is.False);
            Assert.That(RetireeShare.Pool().Entries, Is.Empty);
        }

        [Test]
        public void Nickname_KoreanEnglishDigits_UpTo12()
        {
            Assert.That(RetireeShareJson.NicknameError("파워차"), Is.Null);
            Assert.That(RetireeShareJson.NicknameError("Power12"), Is.Null);
            Assert.That(RetireeShareJson.NicknameError("가나다라마바사아자차카타"), Is.Null);
            Assert.That(RetireeShareJson.NicknameError(""), Is.Not.Null);
            Assert.That(RetireeShareJson.NicknameError("가나다라마바사아자차카타파"), Is.EqualTo("12자를 넘었습니다. 1자를 줄여 주세요."));
            Assert.That(RetireeShareJson.NicknameError("파워 차"), Is.Not.Null);
            Assert.That(RetireeShareJson.NicknameError("<b>"), Is.Not.Null);
        }

        [Test]
        public void UploadJson_RoundTrips_AndBrokenLinesAreSkipped()
        {
            SharedRetiree back = RetireeShareJson.ParseList(ListOf(Sample())).Single();
            Assert.That(back.KoreanName, Is.EqualTo("강도윤"));
            Assert.That(back.Nickname, Is.EqualTo("농구왕"));
            Assert.That(back.Strengths, Is.EqualTo(Sample().Strengths));
            Assert.That(back.Skills, Is.EqualTo(Sample().Skills));
            Assert.That(back.PeakOvr, Is.EqualTo(99));

            string broken = "{\"retirees\":[{\"id\":\"x1\",\"nickname\":\"a\",\"lastName\":\"Kim\",\"primary\":\"XX\",\"heightCm\":200},"
                + "{\"id\":\"x2\",\"nickname\":\"a\",\"lastName\":\"Kim\",\"primary\":\"PG\",\"heightCm\":500},"
                + "{\"id\":\"x3\",\"nickname\":\"a\",\"lastName\":\"Kim\",\"primary\":\"PG\",\"heightCm\":190,\"skills\":[\"NoSuchSkill\",7,\"" + (SkillId)0 + "\"]}]}";
            List<SharedRetiree> list = RetireeShareJson.ParseList(broken);
            Assert.That(list.Select(r => r.Id), Is.EqualTo(new[] { "x3" }));
            Assert.That(list[0].Skills, Is.EqualTo(new[] { (SkillId)0 }));
            Assert.That(RetireeShareJson.ParseList("nope"), Is.Null);
        }

        // ── 목록 받기 ──

        [Test]
        public void Fetch_Online_CachesTheList_Offline_UsesTheLastOne()
        {
            var online = new FakeClient { ListBody = ListOf(Sample("srv-aaaa-0001"), Sample("srv-aaaa-0002", name: "이서준")) };
            RetireeShare.UseClient(online);
            int changed = 0;
            RetireeShare.Changed += () => changed++;
            RetireeShare.FetchOnce();
            RetireeShare.FetchOnce();   // 두 번째는 아무것도 안 한다
            Assert.That(changed, Is.EqualTo(1));
            Assert.That(RetireeShare.ListState, Is.EqualTo(ShareListState.Connected));
            Assert.That(RetireeShare.ListCount, Is.EqualTo(2));

            RetireeShare.UseClient(new FakeClient { FetchOk = false });   // 다음 실행 · 오프라인
            RetireeShare.FetchOnce();
            Assert.That(RetireeShare.ListState, Is.EqualTo(ShareListState.Offline));
            Assert.That(RetireeShare.ListCount, Is.EqualTo(2));
            Assert.That(RetireeShare.ListDate?.Date, Is.EqualTo(DateTime.Now.Date));
            Assert.That(RetireeShare.Pool().Entries.Count, Is.EqualTo(2));
        }

        [Test]
        public void Pool_LeavesOutMyUploads_ByIdAndByMyNickname()
        {
            RetireeShareStore.Nickname = "파워차";
            RetireeShareStore.AddUpload(new RetireeUpload { Id = "srv-mine-0001", CareerKey = "k", Nickname = "다른닉", Date = "2026-11-20" });
            RetireeShare.UseClient(new FakeClient { ListBody = ListOf(Sample("srv-mine-0001", "다른닉"), Sample("srv-mine-0002", "파워차"), Sample("srv-them-0003", "농구왕")) });
            RetireeShare.FetchOnce();

            SharedRetireePool pool = RetireeShare.Pool();
            Assert.That(pool.Entries.Count, Is.EqualTo(3));
            Assert.That(pool.OwnIds, Is.EquivalentTo(new[] { "srv-mine-0001", "srv-mine-0002" }));
        }

        // ── 올리기 상태 ──

        [Test]
        public void Upload_GoesUploading_Failed_ThenDone_WithTheSameId_AndKeepsTheNickname()
        {
            var fake = new FakeClient { Defer = true };
            RetireeShare.UseClient(fake);
            const string key = "7:fictional:12";
            Assert.That(RetireeShare.StateOf(key), Is.EqualTo(ShareUploadState.NotYet));
            SharedRetiree r = Sample(RetireeShare.IdFor(key), "파워차");

            RetireeShare.Upload(key, r, null);
            Assert.That(RetireeShare.StateOf(key), Is.EqualTo(ShareUploadState.Uploading));
            fake.Finish(false);
            Assert.That(RetireeShare.StateOf(key), Is.EqualTo(ShareUploadState.Failed));
            Assert.That(RetireeShareStore.Nickname, Is.Null);
            Assert.That(RetireeShare.IdFor(key), Is.EqualTo(r.Id));

            RetireeShare.Upload(key, r, null);
            fake.Finish(true);
            Assert.That(RetireeShare.StateOf(key), Is.EqualTo(ShareUploadState.Done));
            Assert.That(RetireeShareStore.Nickname, Is.EqualTo("파워차"));
            Assert.That(RetireeShareStore.UploadOf(key).Date, Is.EqualTo(RetireeShareJson.Day(DateTime.Now)));
            Assert.That(fake.Uploaded.Distinct().Count(), Is.EqualTo(1));   // 다시 올려도 같은 내용 · 같은 Id

            RetireeShare.UseClient(fake);   // 게임을 다시 켜도 이미 올림
            Assert.That(RetireeShare.StateOf(key), Is.EqualTo(ShareUploadState.Done));
            RetireeShare.Upload(key, r, null);
            Assert.That(fake.Uploaded.Count, Is.EqualTo(2));
        }

        // ── 은퇴 화면 ──

        private (Shell shell, CareerRecordPage page, PlayerCareerSession p) Retired()
        {
            PlayerCareerSession p = TestCareers.New("fictional", 1, 20);
            p.Data.Seasons.Add(new CareerSeasonLine { SeasonNumber = 1, Age = 19, Ovr = 60, TeamAbbr = p.Team.Identity.Abbr, Games = 40, Points = 300 });
            p.Data.TeamRecords.Add("40승 42패");
            p.Data.Retired = true;
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.Retirement);
            return (shell, (CareerRecordPage)shell.PageOf(Page.Retirement), p);
        }

        private static Button Upload(Shell shell) => FindDeep(shell.transform.root, RetireeUploadDialog.UploadName)?.GetComponent<Button>();

        [Test]
        public void RetirementScreen_HidesTheButton_WithoutAServerConfig()
        {
            RetireeShare.UseClient(null);
            (Shell shell, _, _) = Retired();
            Assert.That(FindDeep(shell.transform.root, CareerRecordPage.ShareButtonName), Is.Null);
            Assert.That(Texts(shell), Does.Not.Contain("다른 사람의 드래프트에 신인으로 나올 수 있습니다"));
        }

        [Test]
        public void RetirementScreen_FirstUpload_TypesANickname_FailsThenSucceeds()
        {
            var fake = new FakeClient { Defer = true };
            RetireeShare.UseClient(fake);
            (Shell shell, CareerRecordPage page, PlayerCareerSession p) = Retired();
            Assert.That(Texts(shell), Does.Contain("서버에 올리기 ↑"));
            Assert.That(Texts(shell), Does.Contain("다른 사람의 드래프트에 신인으로 나올 수 있습니다"));

            page.OpenShareDialog();
            Assert.That(page.ShareDialogOpen, Is.True);
            Assert.That(FindDeep(shell.transform.root, RetireeUploadDialog.NicknameFieldName), Is.Not.Null);
            Assert.That(Upload(shell).interactable, Is.False);   // 비어 있으면 꺼짐

            InputField field = FindDeep(shell.transform.root, RetireeUploadDialog.NicknameFieldName).GetComponent<InputField>();
            field.text = "가나다라마바사아자차카타파";   // 13자
            Assert.That(Upload(shell).interactable, Is.False);
            Assert.That(Texts(shell), Does.Contain("12자를 넘었습니다. 1자를 줄여 주세요."));
            field.text = "파워차";
            Assert.That(Upload(shell).interactable, Is.True);
            Assert.That(Texts(shell), Does.Contain("3 / 12"));

            page.SubmitShare();
            Assert.That(Texts(shell), Does.Contain("올리는 중…"));
            Assert.That(Upload(shell).interactable, Is.False);
            fake.Finish(false);
            Assert.That(page.ShareDialogOpen, Is.True);
            Assert.That(Texts(shell), Does.Contain("다시 올리기 ↑"));
            Assert.That(Texts(shell), Does.Contain("올리지 못했습니다 — 인터넷 연결을 확인하고 다시 올려 주세요."));

            page.SubmitShare();
            fake.Finish(true);
            Assert.That(page.ShareDialogOpen, Is.False);
            Assert.That(page.ShareDoneNoticeOpen, Is.True);
            Assert.That(Texts(shell), Does.Contain("서버에 올렸습니다"));   // 알림 창 제목 (아래 줄 표시는 짧은 상태 칩 "서버에 올렸다")
            Assert.That(FindDeep(shell.transform.root, CareerRecordPage.ShareDoneMarkName), Is.Not.Null);
            Assert.That(FindDeep(shell.transform.root, CareerRecordPage.ShareButtonName), Is.Null);
            Assert.That(Texts(shell).Any(t => t.StartsWith("닉네임 파워차 · ") && t.EndsWith("에 올렸습니다")), Is.True);

            string json = fake.Uploaded.Last();
            Assert.That(json, Does.Contain("\"nickname\":\"파워차\""));
            Assert.That(json, Does.Contain($"\"lastName\":\"{p.Me.LastName}\""));
            page.CloseShareDone();
            Assert.That(page.ShareDoneNoticeOpen, Is.False);
        }

        [Test]
        public void RetirementScreen_SecondPlayer_UsesTheFixedNickname()
        {
            RetireeShareStore.Nickname = "파워차";
            var fake = new FakeClient();
            RetireeShare.UseClient(fake);
            (Shell shell, CareerRecordPage page, _) = Retired();
            page.OpenShareDialog();
            Assert.That(FindDeep(shell.transform.root, RetireeUploadDialog.NicknameFieldName), Is.Null);
            Assert.That(Texts(shell), Does.Contain("정해 둔 닉네임"));
            Assert.That(Upload(shell).interactable, Is.True);
            page.SubmitShare();
            Assert.That(fake.Uploaded.Single(), Does.Contain("\"nickname\":\"파워차\""));
            Assert.That(page.ShareDoneNoticeOpen, Is.True);
        }

        // ── 타이틀 알약 ──

        [Test]
        public void TitlePill_Texts()
        {
            Assert.That(TitleScreen.SharePillText(ShareListState.Connected, 128, DateTime.Now), Is.EqualTo(("서버 선수 ", "128", "명 · 방금 받음")));
            Assert.That(TitleScreen.SharePillText(ShareListState.Offline, 121, new DateTime(2026, 11, 18)).tail, Is.EqualTo("명 · 연결 안 됨 · 11월 18일 목록"));
            Assert.That(TitleScreen.SharePillText(ShareListState.Offline, 0, null).tail, Is.EqualTo("명 · 연결 안 됨"));
        }

        [Test]
        public void TitleScreen_ShowsThePill_OnlyWithAServerConfig()
        {
            RetireeShare.UseClient(new FakeClient { ListBody = ListOf(Sample()) });
            TitleScreen title = TitleScreen.Build(_camera, _ => { }, Basketball.Unity.Data.UnityRulesLoader.DefaultRulesId);
            Transform pill = FindDeep(title.transform, TitleScreen.SharePillName);
            Assert.That(pill, Is.Not.Null);
            Assert.That(Texts(pill), Does.Contain("명 · 방금 받음"));
            Assert.That(Texts(pill), Does.Contain("1"));
            Object.DestroyImmediate(title.gameObject);

            RetireeShare.UseClient(null);
            title = TitleScreen.Build(_camera, _ => { }, Basketball.Unity.Data.UnityRulesLoader.DefaultRulesId);
            Assert.That(FindDeep(title.transform, TitleScreen.SharePillName), Is.Null);
        }

        // ── 꼬리표 ──

        [Test]
        public void SharedTag_ShowsTheNickname_OnlyForServerPlayers()
        {
            PlayerCareerSession p = TestCareers.New("fictional", 1, 20);
            Player other = p.League.Teams[0].Roster[0], shared = p.League.Teams[0].Roster[1];
            p.League.SharedOrigins[shared.Id] = new SharedOrigin { PlayerId = shared.Id, SharedId = "srv-1", Nickname = "파워차", PeakOvr = 99, SkillCount = 4 };
            Transform root = new GameObject("Root", typeof(RectTransform)).transform;

            Assert.That(SharedTags.Draw(root, p.League, other.Id, 0f, 0f, 14, 24f), Is.EqualTo(0f));
            Assert.That(SharedTags.Draw(root, p.League, shared.Id, 0f, 0f, 14, 24f), Is.GreaterThan(0f));
            Assert.That(Texts(root), Is.EqualTo(new[] { "파워차의 선수" }));
            Assert.That(SharedTags.DraftLine(p.League.SharedOrigins[shared.Id]), Is.EqualTo("파워차가 올린 은퇴 선수 · 전성기 종합 99 · 스킬 4개를 물려받았습니다"));
            Assert.That(SharedTags.InfoSuffix(p.League, shared.Id), Does.Contain("· 파워차가 올린 은퇴 선수 (전성기 종합 99)"));
            Assert.That(SharedTags.InfoSuffix(p.League, other.Id), Is.Empty);
        }
    }
}
