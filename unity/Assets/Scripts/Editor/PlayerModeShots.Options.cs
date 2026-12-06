using System;
using System.IO;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Options;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Share;
using Basketball.Unity.UI;

namespace Basketball.Unity.Editor
{
    // 옵션 메뉴 캡처 (작업 89, 시안 P89All). 서버 선수 탭이 보이게 가짜 공유 클라이언트(목록 128명)를 쓰고, 기기 설정은 따로 칸(shot.share.):
    //   OptionsView | OptionsSound | OptionsServer | OptionsServerOff | OptionsCareer (육성 모드 홈 위 옵션 창 탭) |
    //   OptionsSave (저장·불러오기 화면, 슬롯 2 덮어쓰기 경고) | OptionsTitle (타이틀 [옵션] 버튼) | OptionsTitleOff (서버 선수 끔 알약) |
    //   EscMenu (운영 화면 ESC 메뉴) | EscGame (경기 화면 ESC 일시정지)
    public static partial class PlayerModeShots
    {
        // 옵션 캡처면 화면을 준비하고 true (아니면 false)
        private static bool CaptureOptions(HomeBootstrap bootstrap, string kind)
        {
            if (!kind.StartsWith("options", StringComparison.Ordinal) && !kind.StartsWith("esc", StringComparison.Ordinal)) return false;
            RetireeShareStore.KeyPrefix = "shot.share.";
            RetireeShareStore.CacheFolder = Path.Combine(Path.GetTempPath(), "basketball-share-shot");
            RetireeShareStore.ClearForTests();
            RetireeShare.UseClient(new ShotClient { Body = ShotList(128) });
            RetireeShare.FetchOnce();   // 받아 온 목록 128명 · 방금 받음 (타이틀을 거치지 않는 캡처도)
            if (kind.EndsWith("off", StringComparison.Ordinal)) RetireeShareStore.ServerPlayersOn = false;

            if (kind.StartsWith("optionstitle", StringComparison.Ordinal))
            {
                bootstrap.ShowTitle();
                bootstrap.Title.PickMode(true);
                return true;
            }

            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 82);
            for (int i = 0; i < 8; i++) p.PlayNextGame();
            bootstrap.ShowPlayerCreate(ShotPack, 1);
            bootstrap.StartPlayerCareer(p);
            Shell shell = bootstrap.View;
            shell.Navigate(Page.PlayerHome);
            switch (kind)
            {
                case "escmenu":
                    shell.OpenEscMenu();
                    return true;
                case "escgame":
                {
                    MyGameScreen game = shell.PlayerPlayNextGame();
                    if (game == null) return true;
                    game.Advance(2f);
                    game.WatchFromBench();
                    game.Advance(0.5f);
                    game.PressEscape();
                    return true;
                }
                case "optionssave":
                    SaveSlots.Root = Path.Combine(Path.GetTempPath(), "bb-shot-saves");
                    SaveSlots.Save(2, PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "시시보", Position.SG, PlayerBuild.Shooter, 195), 7, 2, 82));
                    shell.Navigate(Page.Saves);
                    ((Basketball.Unity.Saves.SavePage)shell.PageOf(Page.Saves)).Save(2);
                    return true;
            }
            OptionsTab tab = kind == "optionssound" ? OptionsTab.Sound
                : kind.StartsWith("optionsserver", StringComparison.Ordinal) ? OptionsTab.Server
                : kind == "optionscareer" ? OptionsTab.Career
                : OptionsTab.View;
            shell.Options.Open(tab);
            return true;
        }
    }
}
