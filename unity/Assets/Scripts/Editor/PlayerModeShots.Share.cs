using System;
using System.IO;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Share;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Editor
{
    // 은퇴 선수 공유 화면 캡처 (작업 69, 시안 P69All). 서버 대신 가짜 클라이언트, 기기 설정은 따로 칸(shot.share.)을 쓴다:
    //   ShareButton (은퇴 화면 아래 줄) | ShareDialog (처음 올리기 창) | ShareLong (13자 닉네임) | ShareUploading | ShareFailed |
    //   ShareFixed (두 번째 선수: 정해 둔 닉네임) | ShareDone (올렸다 작은 창) | ShareUploaded (이미 올림 표시) |
    //   ShareTitle (알약: 연결됨) | ShareTitleOffline (알약: 연결 안 됨 · 날짜) | ShareDraft | ShareInfo | ShareHall
    public static partial class PlayerModeShots
    {
        private sealed class ShotClient : IRetireeShareClient
        {
            public bool Online = true, UploadOk = true, Hold;
            public string Body = "{\"count\":0,\"retirees\":[]}";

            public void FetchAll(Action<bool, string> done) => done(Online, Online ? Body : null);

            public void Upload(string json, Action<bool> done)
            {
                if (!Hold) done(UploadOk);
            }
        }

        // 공유 캡처면 화면을 준비하고 true (아니면 false)
        private static bool CaptureShare(HomeBootstrap bootstrap, string kind)
        {
            if (!kind.StartsWith("share", StringComparison.Ordinal)) return false;
            RetireeShareStore.KeyPrefix = "shot.share.";
            RetireeShareStore.CacheFolder = Path.Combine(Path.GetTempPath(), "basketball-share-shot");
            RetireeShareStore.ClearForTests();
            var client = new ShotClient { Body = ShotList(128) };
            RetireeShare.UseClient(client);
            switch (kind)
            {
                case "sharetitle":
                    bootstrap.ShowTitle();
                    return true;
                case "sharetitleoffline":
                    RetireeShareStore.SaveList(ShotList(121), new DateTime(2026, 11, 18, 21, 0, 0));
                    client.Online = false;
                    RetireeShare.UseClient(client);
                    bootstrap.ShowTitle();
                    return true;
                case "sharedraft":
                case "shareinfo":
                case "sharehall":
                    SharedTagsShot(bootstrap, kind);
                    return true;
            }
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 82);
            FakeLegend(p);
            p.Data.Retired = true;
            bootstrap.ShowPlayerCreate("fictional", 1);
            bootstrap.StartPlayerCareer(p);
            Shell shell = bootstrap.View;
            shell.Navigate(Page.Retirement);
            var page = (CareerRecordPage)shell.PageOf(Page.Retirement);
            if (kind == "sharefixed" || kind == "shareuploaded") RetireeShareStore.Nickname = "파워차";
            if (kind == "shareuploaded")
            {
                RetireeShareStore.AddUpload(new RetireeUpload { Id = "shot-0001", CareerKey = CareerRecordPage.CareerKey(p), Name = "강도윤", Nickname = "파워차", Date = "2026-11-20" });
                shell.Rebuild();
                return true;
            }
            if (kind == "sharebutton") return true;
            page.OpenShareDialog();
            if (kind == "sharedialog" || kind == "sharefixed") return true;
            UnityEngine.UI.InputField field = shell.transform.root.GetComponentsInChildren<UnityEngine.UI.InputField>(true).FirstOrDefault();
            if (kind == "sharelong")
            {
                if (field != null) field.text = "파워차파워차파워차파워차파";
                return true;
            }
            if (field != null) field.text = "파워차";
            client.Hold = kind == "shareuploading";
            client.UploadOk = kind != "sharefailed";
            page.SubmitShare();
            return true;
        }

        // 남의 선수 꼬리표: 패러디 리그 한 시즌 뒤 드래프트에서 우리 팀 첫 신인과 기대주 한 명을 서버 선수로 표시한다
        private static void SharedTagsShot(HomeBootstrap bootstrap, string kind)
        {
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 82);
            while (!p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            p.FinishSeason();
            DraftResult mine = DraftResultsPage.Mine(p.Data.DraftResults, p.TeamId).FirstOrDefault() ?? p.Data.DraftResults.First();
            DraftResult top = DraftResultsPage.Top(p.Data.DraftResults).First(r => r.PlayerId != mine.PlayerId);
            foreach ((DraftResult r, string nick) in new[] { (mine, "파워차"), (top, "농구왕") })
            {
                p.League.SharedOrigins[r.PlayerId] = new SharedOrigin { PlayerId = r.PlayerId, SharedId = "shot-" + r.PlayerId, Nickname = nick, PeakOvr = 99, SkillCount = 4 };
            }
            bootstrap.ShowPlayerCreate(ShotPack, 1);
            bootstrap.StartPlayerCareer(p);
            Shell shell = bootstrap.View;
            if (kind == "sharedraft")
            {
                shell.Navigate(Page.DraftResults);
                return;
            }
            if (kind == "shareinfo")
            {
                shell.Navigate(Page.TeamRoster);
                shell.ShowPlayer(mine.PlayerId);
                return;
            }
            Player rookie = p.League.FindPlayer(mine.PlayerId);
            p.League.HallOfFame.Add(new HallEntry
            {
                PlayerId = mine.PlayerId, FirstName = rookie?.FirstName ?? "", LastName = rookie?.LastName ?? mine.Name, Primary = mine.Position, HeightCm = mine.HeightCm,
                PeakOvr = 97, Mvps = 1, Seasons = 16, RetiredSeason = 2, LastTeam = p.Team?.Identity.KoreanName ?? "", Strengths = mine.Strengths,
            });
            shell.Navigate(Page.HallOfFame);
        }

        private static string ShotList(int count)
        {
            var names = new[] { "이서준", "박지호", "김하준", "최도현" };
            var list = Enumerable.Range(0, count).Select(i => RetireeShareJson.ToUploadJson(new SharedRetiree
            {
                Id = $"shot-list-{i:0000}", Nickname = i % 2 == 0 ? "농구왕" : "슛도사", LastName = names[i % names.Length], Primary = (Position)(i % 5), HeightCm = 190 + i % 20,
                Strengths = new[] { RatingId.Three, RatingId.Speed, RatingId.IQ }, PeakOvr = 90, Seasons = 15,
            }));
            return "{\"count\":" + count + ",\"retirees\":[" + string.Join(",", list) + "]}";
        }
    }
}
