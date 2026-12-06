using System;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Replay;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using UnityEngine;

namespace Basketball.Unity.Editor
{
    // 육성 모드 화면 스크린샷 (HomeSceneTools.CaptureFromCommandLine에 -player 이름):
    //   Title | Create | CreateFilled | Reveal | Home | Training | Camp | Jersey | Bench | Court | Highlights | Skip | Summary | Details | Career | Retirement
    //   Ceremony1~5 (은퇴식 장면 ①~⑤, 레전드 예시) | CeremonyLow (낮은 등급: ③에서 끝나는 은퇴식의 마지막 장면)
    //   -homeGames N: 홈·요약 등을 찍기 전에 먼저 치를 소속 팀 경기 수 (기본 8)
    public static partial class PlayerModeShots
    {
        // 포트폴리오 캡처: -shotPack fictional 이면 가상 리그로 찍는다 (기본은 패러디 리그)
        private static string ShotPack => ReplaySceneTools.Arg("-shotPack") ?? LeaguePacks.Parody;

        // 연속 프레임 (GIF용): 좌표 재생(trace*) 화면에서 -frames N 장을 -frameStep 초(기본 0.1) 간격으로, -frameLead 초 앞에서부터 찍는다.
        // 파일 이름은 path의 확장자 앞에 _000, _001 …
        private static MyGameScreen _sequenceGame;

        private static bool CaptureFrames(HomeBootstrap bootstrap, string path)
        {
            if (_sequenceGame == null || !int.TryParse(ReplaySceneTools.Arg("-frames"), out int frames) || frames <= 0) return false;
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            float step = float.TryParse(ReplaySceneTools.Arg("-frameStep"), System.Globalization.NumberStyles.Float, inv, out float s) ? s : 0.1f;
            float lead = float.TryParse(ReplaySceneTools.Arg("-frameLead"), System.Globalization.NumberStyles.Float, inv, out float l) ? l : 0f;
            MyGameScreen game = _sequenceGame;
            if (lead > 0f)
            {
                game.View.Seek(Mathf.Max(0f, game.View.TimeDs - lead * 10f));
                game.Advance(0f);
            }
            string stem = System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path) ?? ".", System.IO.Path.GetFileNameWithoutExtension(path));
            for (int i = 0; i < frames; i++)
            {
                Canvas.ForceUpdateCanvases();
                ReplaySceneTools.RenderToPng(bootstrap.Camera, $"{stem}_{i:000}.png");
                for (float t = 0f; t < step - 0.001f; t += 0.05f)
                {
                    game.WatchFromBench();
                    game.Advance(Mathf.Min(0.05f, step - t));
                }
            }
            return true;
        }

        // 좌표 재생 경기 화면 (규칙 판 10): 평소 장면 · 작전 타임 벤치로 걷는 중 · 벤치에서 작전 카드 · 자유투 대형으로 서는 중 · 2쿼터 시작 작전 카드
        private static void CaptureTrace(HomeBootstrap bootstrap, string kind)
        {
            PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 41);
            bootstrap.ShowPlayerCreate(ShotPack, 1);
            bootstrap.StartPlayerCareer(p);
            MyGameScreen game = bootstrap.View.PlayerPlayNextGame();
            bool needTimeout = kind == "tracewalk" || kind == "tracebench";
            for (int tries = 0; needTimeout && tries < 20 && !game.Result.Events.Any(e => e.Type == GameEventType.Timeout); tries++)
            {
                game.SkipToEnd();
                game = bootstrap.View.PlayerPlayNextGame();
            }
            // 포트폴리오 캡처: -player traceword -fxWord Spin [-fxIndex N] [-fxSkip N] = 그 기술 글자(PlayWord)가 뜨는 N번째 장면. 없으면 다음 경기로 (최대 30경기)
            Basketball.Unity.Replay.PlayWord? word = kind == "traceword" && Enum.TryParse(ReplaySceneTools.Arg("-fxWord"), true, out Basketball.Unity.Replay.PlayWord pw)
                ? pw : (Basketball.Unity.Replay.PlayWord?)null;
            int wordIndex = int.TryParse(ReplaySceneTools.Arg("-fxIndex"), out int wi) ? Math.Max(0, wi) : 0;
            int WordCount(MyGameScreen g) => g.View.PlayFx == null ? 0 : g.View.PlayFx.Cues.Count(c => c.Word == word);
            int skipGames = int.TryParse(ReplaySceneTools.Arg("-fxSkip"), out int sk) ? sk : 0;   // 그 기술이 나온 경기 중 앞의 N경기는 건너뛴다
            for (int tries = 0; word != null && tries < 30 && (WordCount(game) <= wordIndex || skipGames-- > 0); tries++)
            {
                game.SkipToEnd();
                game = bootstrap.View.PlayerPlayNextGame();
            }
            if (word != null) Debug.Log($"CaptureTrace traceword {word}: {WordCount(game)} cue(s) in this game");
            if (kind == "keptreplay" || kind == "keptreplayold")
            {
                // 작업 90: 방금 경기를 보관함에 넣고 다시 보기 (keptreplayold = 좌표 기록이 없는 옛 보관 경기). traceplay와 같은 경기 · 같은 장면
                game.SkipToEnd();
                KeptGames.Keep(p, p.LastResult);
                if (kind == "keptreplayold") p.Data.KeptGames[0].Game.Trace = "";
                game = bootstrap.View.PlayerRewatch(KeptGames.Open(p.Data.KeptGames[0]), Page.ReplayBox);
                Debug.Log($"CaptureTrace {kind}: trace playback = {game.View.TraceMode}");
                if (!game.View.TraceMode)
                {
                    game.WatchFromBench();
                    game.View.Seek(3000f);
                    for (int i = 0; i < 20; i++) game.Advance(0.05f);
                    return;
                }
                kind = "traceplay";
            }
            Basketball.Unity.Replay.TraceDriver trace = game.View.Trace;
            if (trace == null)
            {
                Debug.LogWarning("CaptureTrace: this game has no recorded positions");
                return;
            }
            Basketball.Unity.SpatialTrial.SpatialPlayback pb = trace.Playback;
            void Run(Func<bool> until, int max = 400)
            {
                for (int i = 0; i < max && !until(); i++)
                {
                    game.WatchFromBench();
                    game.Advance(0.05f);
                }
            }
            game.WatchFromBench();
            _sequenceGame = game;
            switch (kind)
            {
                case "tracepaint":
                    // 3초 카운트가 1.5초를 넘긴 순간
                    game.View.Seek(1500f);
                    Run(() => game.View.Tokens.Any(tk => game.View.ThreeSecondsShown(tk.PlayerId) >= 1.5f), 6000);
                    break;
                case "tracechip":
                {
                    // 상대 작전 칩을 눌러 펼친 장면
                    game.View.Seek(3000f);
                    Run(() => pb.IsShotLeg(Mathf.FloorToInt(trace.Cursor)) && trace.Cursor % 1f > 0.3f);
                    int mine = game.Result.Home.Lines.Any(l => l.Player.Id == p.MyId) ? Basketball.Sim.Game.GameResult.HomeSide : Basketball.Sim.Game.GameResult.AwaySide;
                    game.ToggleTacticChip(1 - mine);
                    break;
                }
                case "traceplay":
                    game.View.Seek(3000f);
                    Run(() => pb.IsShotLeg(Mathf.FloorToInt(trace.Cursor)) && trace.Cursor % 1f > 0.3f);
                    break;
                case "traceword":
                {
                    // 그 기술 글자가 뜨는 프레임으로 (연속 프레임은 -frameLead 초 앞에서부터)
                    var cues = game.View.PlayFx == null ? new System.Collections.Generic.List<Basketball.Unity.Replay.PlayFxCue>() : game.View.PlayFx.Cues.Where(c => c.Word == word).ToList();
                    if (cues.Count == 0)
                    {
                        Debug.LogWarning($"CaptureTrace traceword: no {word} in 30 games");
                        break;
                    }
                    int leg = Mathf.FloorToInt(cues[Math.Min(wordIndex, cues.Count - 1)].At);
                    game.View.Seek(pb.TimeDsAt(Math.Max(0, leg)));
                    game.Advance(0f);
                    break;
                }
                case "tracefx":
                    // 내 선수 머리 위 플레이 글자가 다 커진 순간
                    game.View.Seek(1500f);
                    Run(() => game.View.PlayFx != null && game.View.PlayFx.Active.Any(fx => fx.Visible && fx.Age >= 0.25f), 20000);
                    break;
                case "tracewalk":
                case "tracebench":
                {
                    int e = Enumerable.Range(0, pb.EventCount).First(i => game.Result.Events[i].Type == GameEventType.Timeout);
                    game.View.Seek(pb.TimeDsAt(Math.Max(0, pb.EventLeg(e) - 2)));
                    game.Advance(0f);
                    if (kind == "tracewalk")
                    {
                        Run(() => trace.Now == Basketball.Unity.Replay.TraceDriver.Phase.ToBench);
                        for (int i = 0; i < 20; i++) game.Advance(0.05f);   // 벤치까지 반쯤 (걷는 데 2초)
                        break;
                    }
                    Run(() => trace.Now == Basketball.Unity.Replay.TraceDriver.Phase.Bench);
                    Run(() => game.TacticAlertShown, 3);
                    break;
                }
                case "traceft":
                {
                    int e = Enumerable.Range(0, pb.EventCount).First(i => game.Result.Events[i].Type == GameEventType.FreeThrow && pb.EventLeg(i) > 200
                        && !pb.IsShotLeg(pb.EventLeg(i) - 1) && !pb.IsTip(pb.EventLeg(i) - 1));
                    int leg = pb.EventLeg(e) - 1;
                    game.View.Seek(pb.TimeDsAt(leg));
                    game.Advance(0f);
                    Run(() => trace.Cursor >= leg + 0.45f);
                    break;
                }
                case "tracequarter":
                {
                    int last = Enumerable.Range(0, pb.LastFrame).First(f => pb.CrossesPeriod(f) && pb.Period(f) == 1);
                    game.View.Seek(pb.TimeDsAt(last - 4));
                    game.Advance(0f);
                    Run(() => pb.Period(Mathf.FloorToInt(trace.Cursor)) == 2 && trace.Now == Basketball.Unity.Replay.TraceDriver.Phase.Play);
                    Run(() => game.TacticAlertShown, 3);
                    break;
                }
            }
        }

        public static void Capture(HomeBootstrap bootstrap, string kind, int games, string path)
        {
            FirstRunGuide.Suppressed = kind.ToLowerInvariant() != "guide";   // 처음 시작 안내는 "Guide"로 찍을 때만
            switch (kind.ToLowerInvariant())
            {
                case "title":
                    bootstrap.ShowTitle();
                    bootstrap.Title.PickMode(true);
                    break;
                case "createskills":
                    bootstrap.ShowPlayerCreate("fictional", 1);
                    bootstrap.Create.SetName("강도윤");
                    bootstrap.Create.SpreadPoints();
                    bootstrap.Create.OpenSkillStep();
                    bootstrap.Create.PickSkillLine(TrainingLine.ThreePoint);
                    bootstrap.Create.ToggleSkill(SkillId.FireThree);
                    bootstrap.Create.ToggleSkill(SkillId.CatchAndShoot);
                    break;
                case "create":
                    bootstrap.ShowPlayerCreate("fictional", 1);
                    break;
                case "createfilled":
                    bootstrap.ShowPlayerCreate("fictional", 1);
                    bootstrap.Create.SetName("강도윤");
                    foreach (RatingId id in new[] { RatingId.Three, RatingId.MidRange, RatingId.PerimeterD, RatingId.Dribble }) bootstrap.Create.SetPoints(id, 15);
                    break;
                case "autosave":
                {
                    // 이어 하기 맨 위 자동 저장 칸: 임시 세이브 폴더에 자동 저장 하나를 두고 시작 화면을 찍는다
                    SaveSlots.Root = System.IO.Path.Combine(Application.temporaryCachePath, "shot-saves");
                    if (System.IO.Directory.Exists(SaveSlots.Root)) System.IO.Directory.Delete(SaveSlots.Root, true);
                    PlayerCareerSession auto = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 82);
                    for (int i = 0; i < 3; i++) auto.PlayNextGame();
                    SaveSlots.Save(SaveSlots.Auto, auto);
                    SaveSlots.Save(1, auto);
                    bootstrap.ShowTitle();
                    break;
                }
                case "contract":
                case "offerroster":
                {
                    // 계약 오퍼 비교: 2라운드 신인(2년 계약)으로 두 시즌을 마친 오프시즌
                    for (ulong seed = 1; seed <= 40; seed++)
                    {
                        PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                            new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, 82);
                        if (p.League.Contracts.Of(p.MyId).YearsRemaining > 2) continue;
                        while (!p.ContractEnding && !p.Retired)
                        {
                            while (!p.IsFinished) p.SimulateDay();
                            p.SeeAwards(p.PendingAwards);
                            p.SeeAwards(p.PendingAwards);
                            if (!p.ContractEnding) p.FinishSeason();
                        }
                        bootstrap.ShowPlayerCreate(ShotPack, 1);
                        bootstrap.StartPlayerCareer(p);
                        bootstrap.View.PlayerFinishSeason();
                        bootstrap.View.Navigate(Page.ContractOffers);   // 시즌 마무리는 오프시즌 유료 훈련부터 연다
                        if (kind.ToLowerInvariant() == "offerroster") ((ContractOffersPage)bootstrap.View.PageOf(Page.ContractOffers)).ShowRoster(1);
                        break;
                    }
                    break;
                }
                case "intro1":
                case "intro2":
                case "intro3":
                case "intro4":
                case "intro5":
                case "intro6":
                case "intro7":
                case "introparody":
                {
                    // 경기 전 스타팅: 실제 게임의 패러디 리그 (구단 마크가 원 안에 보인다)
                    PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 41);
                    bootstrap.ShowPlayerCreate(ShotPack, 1);
                    bootstrap.StartPlayerCareer(p);
                    MyGameScreen starting = bootstrap.View.PlayerPlayNextGame();
                    string which = kind.ToLowerInvariant();
                    if (which != "introparody")
                    {
                        // -introMotion <이름>: 등장 연출 (기본 FromCenter)
                        IntroMotion motion = Enum.TryParse(ReplaySceneTools.Arg("-introMotion"), true, out IntroMotion m) ? m : IntroMotion.FromCenter;
                        starting.ShowIntro((IntroPattern)(which[5] - '1'), motion);
                        starting.SettleIntro();
                    }
                    break;
                }
                case "painhome":
                {
                    // 판 35 통증: 내 선수가 통증일 때의 홈 (주황 띠 + 몸 상태 칸). 통증이 생기는 시드를 찾을 때까지 시즌을 치른다
                    PlayerCareerSession p = null;
                    for (ulong seed = 1; seed <= 10; seed++)
                    {
                        p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                            new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, 82);
                        for (int i = 0; i < 82 && !p.IsFinished && p.Season.PainGamesLeft(p.MyId) == 0; i++) p.PlayNextGame();
                        if (p.Season.PainGamesLeft(p.MyId) > 0) break;
                    }
                    if (p.Season.PainGamesLeft(p.MyId) == 0) Debug.LogWarning("painhome: my player never got a pain");
                    bootstrap.ShowPlayerCreate("fictional", 1);
                    bootstrap.StartPlayerCareer(p);
                    bootstrap.View.Navigate(Page.PlayerHome);
                    break;
                }
                case "introform":
                {
                    // 판 35 경기 소개: 홈·원정 강세 칩과 통증 선발이 함께 보이는 경기까지 넘긴다 (-introPattern 1~7, 기본 1 = 좌우)
                    PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 82);
                    for (int i = 0; i < 24 && !p.IsFinished; i++) p.PlayNextGame();
                    bootstrap.ShowPlayerCreate(ShotPack, 1);
                    bootstrap.StartPlayerCareer(p);
                    MyGameScreen starting = null;
                    for (int tries = 0; tries < 60; tries++)
                    {
                        starting = bootstrap.View.PlayerPlayNextGame();
                        if (starting == null) break;
                        bool effect = starting.IntroEffectChip(GameResult.HomeSide) != null || starting.IntroEffectChip(GameResult.AwaySide) != null;
                        bool pain = starting.Result.Home.Lines.Concat(starting.Result.Away.Lines).Any(l => l.Started && p.Season.PainGamesLeft(l.Player.Id) > 0);
                        if (effect && (pain || tries >= 40)) break;
                        starting.SkipToEnd();
                    }
                    if (starting == null) break;
                    int pattern = int.TryParse(ReplaySceneTools.Arg("-introPattern"), out int ip) ? Mathf.Clamp(ip, 1, MyGameScreen.IntroPatternCount) - 1 : 0;
                    starting.ShowIntro((IntroPattern)pattern, IntroMotion.FromCenter);
                    starting.SettleIntro();
                    break;
                }
                case "tacticpopupmine":
                {
                    // 내 플레이 보기: 넘긴 구간에서 바뀐 작전을 다음 장면 시작 때 카드로
                    PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 41);
                    bootstrap.ShowPlayerCreate(ShotPack, 1);
                    bootstrap.StartPlayerCareer(p);
                    for (int tries = 0; tries < 30; tries++)
                    {
                        MyGameScreen game = bootstrap.View.PlayerPlayNextGame();
                        Basketball.Sim.Replay.ReplayTimeline timeline = Basketball.Sim.Replay.ReplayTimeline.Build(game.Result);
                        game.SetHighlightsOnly(true);
                        int next = Enumerable.Range(1, Math.Max(0, game.Scenes.Count - 1)).FirstOrDefault(i =>
                            game.Scenes[i].StartDs > game.Scenes[i - 1].EndDs && MyGameScreen.TacticChangeText(timeline, 0, game.Scenes[i - 1].EndDs, game.Scenes[i].StartDs) != null);
                        if (next == 0)
                        {
                            game.SkipToEnd();
                            continue;
                        }
                        game.View.Seek(game.Scenes[next - 1].EndDs + 1);
                        game.Advance(0f);
                        game.View.Seek(game.Scenes[next].StartDs);
                        game.Advance(0f);
                        break;
                    }
                    PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);
                    break;
                }
                case "tacticpopup":
                {
                    // 경기 중 작전 변경 카드: 작전이 바뀌는 첫 순간을 경기 화면으로 지나간다
                    PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 41);
                    bootstrap.ShowPlayerCreate(ShotPack, 1);
                    bootstrap.StartPlayerCareer(p);
                    MyGameScreen game = bootstrap.View.PlayerPlayNextGame();
                    Basketball.Sim.Replay.ReplayTimeline timeline = Basketball.Sim.Replay.ReplayTimeline.Build(game.Result);
                    foreach (Basketball.Sim.Replay.ReplayFrame f in timeline.Frames)
                    {
                        if (f.TimeDs <= 100 || MyGameScreen.TacticChangeText(timeline, 0, f.TimeDs - 1, f.TimeDs) == null) continue;
                        game.View.Seek(f.TimeDs - 5f);
                        game.WatchFromBench();
                        game.Advance(0f);
                        for (int i = 0; i < 40 && !game.TacticAlertShown; i++)
                        {
                            game.WatchFromBench();
                            game.Advance(0.1f);
                        }
                        break;
                    }
                    break;
                }
                case "playintab":
                case "conftab":
                case "brackettab":
                case "leaderstab":
                {
                    // 플레이인 표: 첫날 경기(7·8위전·9·10위전)를 치른 뒤
                    PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 41);
                    while (!p.IsFinished && p.Season.PlayoffGames.Count == 0)
                    {
                        if (p.AtWinterCamp) p.RunWinterCamp();
                        else p.SimulateDay();
                    }
                    p.SeeAwards(p.PendingAwards);
                    p.SeePlayoffAlert();
                    bootstrap.ShowPlayerCreate(ShotPack, 1);
                    bootstrap.StartPlayerCareer(p);
                    bootstrap.View.Navigate(Page.Standings);
                    ((Basketball.Unity.Rankings.StandingsPage)bootstrap.View.PageOf(Page.Standings)).SelectTab(kind == "conftab" ? Basketball.Unity.Rankings.StandingsTab.Conferences : kind == "brackettab" ? Basketball.Unity.Rankings.StandingsTab.Playoffs : kind == "leaderstab" ? Basketball.Unity.Rankings.StandingsTab.Leaders : Basketball.Unity.Rankings.StandingsTab.PlayIn);
                    break;
                }
                case "traceplay":
                case "tracewalk":
                case "tracebench":
                case "traceft":
                case "tracequarter":
                case "tracepaint":
                case "tracechip":
                case "tracefx":
                case "traceword":
                case "keptreplay":
                case "keptreplayold":
                    CaptureTrace(bootstrap, kind.ToLowerInvariant());
                    break;
                case "arena":
                {
                    // 구단 경기장: 패러디 리그의 경기 화면. -homeGames로 몇 번째 경기인지 고른다 (홈 팀 경기장이 나온다)
                    PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 82);
                    for (int i = 0; i < games; i++) p.PlayNextGame();
                    bootstrap.ShowPlayerCreate(ShotPack, 1);
                    bootstrap.StartPlayerCareer(p);
                    MyGameScreen game = bootstrap.View.PlayerPlayNextGame();
                    game.WatchFromBench();
                    game.View.Seek(3000f);
                    game.Advance(0.01f);
                    break;
                }
                case "playinalert":
                {
                    // 플레이인 시작 알림: 소속 팀이 7~10위로 끝나는 시드를 찾는다
                    for (ulong seed = 1; seed <= 40; seed++)
                    {
                        PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                            new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, 41);
                        while (!p.IsFinished && p.Season.Phase != Basketball.Sim.Seasons.SeasonPhase.Playoffs)
                        {
                            if (p.AtWinterCamp) p.RunWinterCamp();
                            else p.SimulateDay();
                        }
                        if (p.Season.PlayIn == null || p.Season.PlayIn.SeedOf(p.TeamId) == 0) continue;
                        p.SeeAwards(p.PendingAwards);
                        bootstrap.ShowPlayerCreate(ShotPack, 1);
                        bootstrap.StartPlayerCareer(p);
                        bootstrap.View.Navigate(Page.PlayerHome);
                        break;
                    }
                    break;
                }
                case "news":
                case "homenews":
                {
                    // 리그 소식: 트레이드 마감 가까이까지 진행 (AI 트레이드 몇 건) → 소식 화면 / 내 선수 홈 띠
                    PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 82);
                    while (p.Season.Day < p.Season.TradeDeadlineDay - 6 || p.Season.News.Count == 0)
                    {
                        if (p.AtWinterCamp) p.RunWinterCamp();
                        else p.SimulateDay();
                    }
                    p.Data.NewsSeenDay = p.Season.News.Count > 1 ? p.Season.News[p.Season.News.Count - 2].Day : -1;   // 마지막 소식만 새 소식
                    bootstrap.ShowPlayerCreate(ShotPack, 1);
                    bootstrap.StartPlayerCareer(p);
                    bootstrap.View.Navigate(kind == "news" ? Page.LeagueNews : Page.PlayerHome);
                    break;
                }
                case "farequest":
                case "farequestpick":
                {
                    // 감독 면담 (시즌을 끝낸 1라운드 신인): 첫 화면 · 선수 지명 화면
                    PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 5, 20);
                    while (!p.IsFinished)
                    {
                        if (p.AtWinterCamp) p.RunWinterCamp();
                        else p.SimulateDay();
                    }
                    p.SeeAwards(p.PendingAwards);
                    p.SeeAwards(p.PendingAwards);
                    bootstrap.ShowPlayerCreate("fictional", 1);
                    bootstrap.StartPlayerCareer(p);
                    bootstrap.View.Navigate(Page.FaRequest);
                    if (kind.ToLowerInvariant() == "farequestpick") ((FaRequestPage)bootstrap.View.PageOf(Page.FaRequest)).ShowPick();
                    break;
                }
                case "fadays":
                case "draftresults":
                case "retirees":
                {
                    // 오프시즌 FA 시장 2일차 (draftresults·retirees는 같은 오프시즌의 신인 드래프트 결과 · 코트를 떠나는 선수들)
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
                    bootstrap.ShowPlayerCreate(ShotPack, 1);
                    bootstrap.StartPlayerCareer(p);
                    string offseasonKind = kind.ToLowerInvariant();
                    if (offseasonKind != "fadays")
                    {
                        bootstrap.View.Navigate(offseasonKind == "draftresults" ? Page.DraftResults : Page.Retirees);
                        break;
                    }
                    bootstrap.View.Navigate(Page.FreeAgencyDays);
                    ((FreeAgencyDaysPage)bootstrap.View.PageOf(Page.FreeAgencyDays)).NextDay();
                    break;
                }
                case "retirechoice":
                case "retireconfirm":
                case "retirechoicefa":
                case "retireconfirmfa":
                {
                    string k = kind.ToLowerInvariant();
                    RetireChoiceShot(bootstrap, k.StartsWith("retireconfirm"), k.EndsWith("fa"));   // 작업 79 은퇴 창 (fa: 이번 시즌으로 계약이 끝난다)
                    break;
                }
                case "reveal":
                    bootstrap.ShowPlayerCreate("fictional", 1);
                    bootstrap.Create.SetName("강도윤");
                    bootstrap.Create.SpreadPoints();
                    bootstrap.Create.JoinDraft();
                    break;
                default:
                    if (CaptureShare(bootstrap, kind.ToLowerInvariant())) break;   // 작업 69: Share* (PlayerModeShots.Share.cs)
                    if (CaptureCoach(bootstrap, kind.ToLowerInvariant())) break;   // 작업 84: Coach* (PlayerModeShots.Coach.cs)
                    if (CaptureOptions(bootstrap, kind.ToLowerInvariant())) break;   // 작업 89: Options* · Esc* (PlayerModeShots.Options.cs)
                    Career(bootstrap, kind.ToLowerInvariant(), games <= 0 ? 8 : games);
                    break;
            }
            Canvas.ForceUpdateCanvases();
            if (!CaptureFrames(bootstrap, path)) ReplaySceneTools.RenderToPng(bootstrap.Camera, path);
            _sequenceGame = null;
            PlayerPrefs.DeleteKey(MyGameScreen.HighlightsKey);   // 내 활약만 보기 촬영이 켠 설정을 되돌린다
            PlayerPrefs.DeleteKey(MyGameScreen.SceneKindsKey);
            SaveSlots.Root = null;
        }

        private static void Career(HomeBootstrap bootstrap, string kind, int games)
        {
            // 신인이 거의 못 뛰는 리그도 있어, 먼저 치른 경기에서 한 번이라도 뛴 리그 시드를 고른다
            PlayerCareerSession p = null;
            for (ulong seed = 1; seed <= 12; seed++)
            {
                p = PlayerCareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                    new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, 82);
                for (int i = 0; i < games; i++) p.PlayNextGame();
                bool played = p.RecentGames.Any(r => r.Home.Lines.Concat(r.Away.Lines).Any(l => l.Player.Id == p.MyId && l.Played));
                if (played && p.Season.InjuryGamesRemaining(p.MyId) == 0) break;
            }
            if (kind.StartsWith("rule", StringComparison.Ordinal)) p = OldRulesSave(p, kind);
            bootstrap.ShowPlayerCreate("fictional", 1);
            bootstrap.StartPlayerCareer(p);
            Shell shell = bootstrap.View;
            switch (kind)
            {
                case "rulechoice":        // 규칙 변경 선택 창 (판 34 → 35, "다음 시즌부터" 골라 둠)
                case "rulechoiceredo":    // "시즌 처음부터 다시"를 고른 모습 (빨강 진행 버튼)
                case "rulechoicemulti":   // 여러 판을 건너뛴 경우 (판 31 → 35, 바뀐 점 칸 스크롤)
                case "ruleconfirm":       // 확인 창 · 시즌 시작 기록이 없는 시즌 (자금 · 집 · 도구 그대로)
                case "ruleconfirmfull":   // 확인 창 · 시즌 시작 기록이 있는 시즌 (자금 · 집 · 도구도 돌아감)
                {
                    shell.Navigate(Page.PlayerHome);
                    var home = (PlayerHomePage)shell.PageOf(Page.PlayerHome);
                    if (kind != "rulechoice" && kind != "rulechoicemulti") home.PickRules(RulesChoiceDialog.Pick.Restart);
                    if (kind.StartsWith("ruleconfirm", StringComparison.Ordinal)) home.GoRules();
                    break;
                }
                case "home":
                case "guide":
                    shell.Navigate(Page.PlayerHome);
                    break;
                case "playstyle":
                case "defstyle":
                    shell.Navigate(Page.PlayStyle);
                    if (kind.ToLowerInvariant() == "defstyle") ((PlayStylePage)shell.PageOf(Page.PlayStyle)).ShowDefense(true);
                    break;
                case "playerinfo":
                {
                    while (!p.IsFinished)
                    {
                        if (p.AtWinterCamp) p.RunWinterCamp();
                        else p.SimulateDay();
                    }
                    Basketball.Sim.Seasons.SeasonHistoryBook.Record(p.League, p.Season);
                    shell.Navigate(Page.TeamRoster);
                    shell.ShowPlayer(p.Team.Roster.OrderByDescending(x => x.Ovr).First().Id);
                    break;
                }
                case "tacticbook":
                    shell.Navigate(Page.TacticBook);
                    break;
                case "savewarn":
                    SaveSlots.Root = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bb-shot-saves");
                    SaveSlots.Save(2, PlayerCareerSession.NewCareer(UnityPackLoader.Load(ShotPack), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                        new MyPlayerSpec("", "시시보", Position.SG, PlayerBuild.Shooter, 195), 7, 2, 82));
                    shell.Navigate(Page.Saves);
                    ((Basketball.Unity.Saves.SavePage)shell.PageOf(Page.Saves)).Save(2);
                    break;
                case "history":
                case "historyplayin":
                case "historyplayoff":
                {
                    Basketball.Sim.Seasons.Season season = p.Season;
                    while (!p.IsFinished)
                    {
                        if (p.AtWinterCamp) p.RunWinterCamp();
                        else p.SimulateDay();
                    }
                    Basketball.Sim.Seasons.SeasonHistoryBook.Record(p.League, season);
                    shell.Navigate(Page.Standings);
                    var standings = (Basketball.Unity.Rankings.StandingsPage)shell.PageOf(Page.Standings);
                    standings.SelectTab(Basketball.Unity.Rankings.StandingsTab.History);
                    if (kind == "historyplayin") standings.SelectHistoryView(Basketball.Unity.Rankings.HistoryView.PlayIn);
                    if (kind == "historyplayoff") standings.SelectHistoryView(Basketball.Unity.Rankings.HistoryView.Playoff);
                    break;
                }
                case "training":
                    shell.Navigate(Page.PlayerHome);
                    TrainingPickPage.Open(shell);
                    break;
                case "playoffs":
                case "bracket":
                case "poschedule":
                    while (p.Season.Phase != Basketball.Sim.Seasons.SeasonPhase.Playoffs && !p.IsFinished) p.SimulateDay();
                    p.SeeAwards(p.PendingAwards);   // 시상식은 따로 찍는다 (Awards)
                    if (kind != "playoffs")
                    {
                        p.SeePlayoffAlert();
                        while (p.Season.Playoffs == null && !p.IsFinished) p.SimulateDay();   // 플레이인을 지나 1라운드까지
                        for (int i = 0; i < 3 && p.StillInPlayoffs; i++) p.PlayNextGame();
                        p.SeePlayoffAlert();
                    }
                    shell.Navigate(kind == "poschedule" ? Page.Schedule : kind == "bracket" ? Page.Standings : Page.PlayerHome);
                    if (kind == "bracket") ((Basketball.Unity.Rankings.StandingsPage)shell.PageOf(Page.Standings)).SelectTab(Basketball.Unity.Rankings.StandingsTab.Playoffs);
                    break;
                case "injury":
                    shell.ShowResult(PlayMine(p), 0);
                    InjuryNotice.Draw(Ui.Stage(shell.Canvas.transform, "Overlay"), ThemeSettings.Current, p.Me.KoreanName, new InjuryReport(p.MyId, 0, 6, 26880), () => { }, () => { });
                    break;
                case "awards":
                case "awardstease":
                case "awardsall":
                case "playoffmvp":
                {
                    // 시즌 시상식 (페이즈 51 발표 연출): -awardStep N (0 식스맨상 … 4 올루키 팀, 5 MVP, 기본 MVP) · -rookieRank N (내 선수를 올루키 순위 N(0부터)에 넣어 그린다) · -showAt 초 (기본: 연출이 끝난 뒤) / 모아 보기
                    // playoffmvp: 우승이 정해질 때까지 굴린 뒤 플레이오프 MVP 연출
                    while (p.Season.Phase != Basketball.Sim.Seasons.SeasonPhase.Playoffs && !p.IsFinished) p.SimulateDay();
                    if (kind == "playoffmvp")
                    {
                        p.SeeAwards(p.PendingAwards);
                        while (!p.IsFinished) p.SimulateDay();
                    }
                    shell.Navigate(Page.PlayerHome);
                    AwardsCeremony c = ((PlayerHomePage)shell.PageOf(Page.PlayerHome)).Ceremony;
                    if (int.TryParse(ReplaySceneTools.Arg("-rookieRank"), out int rookieRank)) c = AllRookieShot(shell, p, rookieRank);
                    if (kind == "awardsall") c.ShowAll();
                    else
                    {
                        int step = int.TryParse(ReplaySceneTools.Arg("-awardStep"), out int st) ? st : Basketball.Sim.Seasons.SeasonAwards.CeremonyKinds.Count - 1;
                        if (kind != "playoffmvp") c.Go(step);
                        float at = float.TryParse(ReplaySceneTools.Arg("-showAt"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s)
                            ? s : c.ShowEnd + 1f;
                        c.Advance(at);
                    }
                    break;
                }
                case "teaminjury":
                {
                    // 우리 팀 부상 소식 예시: 주전 한 명(내 자리)과 벤치 한 명
                    GameResult r = PlayMine(p);
                    shell.ShowResult(r, 0);
                    TeamBox ours = r.Home.Lines.Any(l => l.Player.Id == p.MyId) ? r.Home : r.Away;
                    PlayerLine starter = ours.Lines.FirstOrDefault(l => l.Started && l.Player.Id != p.MyId && l.Player.Primary == p.Me.Primary)
                        ?? ours.Lines.First(l => l.Started && l.Player.Id != p.MyId);
                    PlayerLine bench = ours.Lines.First(l => !l.Started && l.Player.Id != p.MyId);
                    PlayerLine sore = ours.Lines.First(l => l.Started && l.Player.Id != p.MyId && l.Player.Id != starter.Player.Id);
                    var rows = new[]
                    {
                        new TeamInjury { Player = starter.Player, Starter = true, Report = new InjuryReport(starter.Player.Id, 0, 6, 9400) },
                        new TeamInjury { Player = bench.Player, Starter = false, Report = new InjuryReport(bench.Player.Id, 0, 2, 25300) },
                        new TeamInjury { Player = sore.Player, Starter = true, PainGames = PlayingHurt.Games, Report = new InjuryReport(sore.Player.Id, 0, 0, 0) },   // 판 35 통증 줄
                    };
                    TeamInjuryNotice.Draw(Ui.Stage(shell.Canvas.transform, "Overlay"), ThemeSettings.Current, ours.Team.Identity.KoreanName, rows,
                        $"{p.Me.Primary} 주전이 빠져 다음 경기부터 {p.Me.KoreanName} 선발 출전이 유력합니다", () => { });
                    break;
                }
                case "painroster":
                {
                    // 판 35 통증: 통증 선수가 있는 팀 선수단 (우리 팀이면 소속 팀 화면)
                    Team hurtTeam = null;
                    for (int i = 0; i < 40 && hurtTeam == null && !p.IsFinished; i++)
                    {
                        hurtTeam = p.League.Teams.OrderBy(t => t.Id == p.TeamId ? 0 : 1).FirstOrDefault(t => p.Season.HurtPlayers(t.Id).Any(id => p.Season.InjuryGamesRemaining(id) == 0));
                        if (hurtTeam == null) p.PlayNextGame();
                    }
                    if (hurtTeam == null) Debug.LogWarning("painroster: no player is playing hurt");
                    else if (hurtTeam.Id == p.TeamId) shell.Navigate(Page.TeamRoster);
                    else shell.ShowTeamRoster(hurtTeam.Id);
                    break;
                }
                case "skills":
                    p.Data.Money = 18_500_000;
                    foreach (SkillId id in new[] { SkillId.FireThree, SkillId.HotHand, SkillId.BreakRunner, SkillId.BallHandler }) p.Season.SetMySkills(p.MySkills.Append(id));
                    shell.Navigate(Page.MySkills);
                    ((MySkillsPage)shell.PageOf(Page.MySkills)).PickLine(TrainingLine.ThreePoint);
                    break;
                case "skillswap":
                {
                    // 8칸이 다 찬 뒤 교체: 뺄 스킬과 넣을 스킬을 고른 순간
                    p.Data.Money = 74_500_000;
                    foreach (SkillId id in new[] { SkillId.FireThree, SkillId.HotHand, SkillId.BreakRunner, SkillId.BallHandler, SkillId.CatchAndShoot, SkillId.IronBody, SkillId.Floater, SkillId.CornerSniper })
                        p.Season.SetMySkills(p.MySkills.Append(id));
                    shell.Navigate(Page.MySkills);
                    var skills = (MySkillsPage)shell.PageOf(Page.MySkills);
                    skills.PickLine(TrainingLine.ThreePoint);
                    skills.PickOut(SkillId.BallHandler);
                    skills.PickIn(SkillId.DeepThree);
                    break;
                }
                case "search":
                case "searchname":
                case "searchfilter":
                case "searchboth":
                case "searchempty":
                case "searchmany":
                    SearchShot(shell, p, kind);   // 선수 검색 (작업 목록 73): PlayerModeShots.Search.cs
                    break;
                case "hall":
                case "rebirth":
                case "rebirthgolden":
                {
                    // 명예의 전당과 환생 신인: 상위 선수들이 은퇴한 것처럼 채운다. 황금 세대(RebirthGolden)는 두 명이 함께 돌아온 첫 번째 창
                    Basketball.Sim.Generation.League league = p.League;
                    Player rookie = league.Teams[3].Roster.OrderBy(x => x.Age).First();
                    Player rookie2 = league.Teams[7].Roster.OrderBy(x => x.Age).First();
                    foreach (Player star in new[] { rookie, rookie2 }.Concat(league.Teams.SelectMany(t => t.Roster).OrderByDescending(x => x.Ovr).Take(5)))
                    {
                        league.HallOfFame.Add(new Basketball.Sim.Offseasons.HallEntry
                        {
                            PlayerId = star.Id, FirstName = star.FirstName, LastName = star.LastName, Primary = star.Primary, HeightCm = star.HeightCm, PeakOvr = star.DisplayOvr + 2,
                            Mvps = star.Id % 3, Seasons = 15, RetiredSeason = 3, LastTeam = league.TeamOf(star.Id).Identity.KoreanName,
                            Strengths = new[] { RatingId.MidRange, RatingId.Clutch, RatingId.Three },
                            Skills = new[] { SkillId.MidRangeMaster, SkillId.ClutchShooter, SkillId.Lockdown, SkillId.FirstStep, SkillId.IceVeins },
                        });
                    }
                    league.HallOfFame[0].Reborn = true;
                    league.HallOfFame[0].RebornPlayerId = rookie.Id;   // 지금 뛰는 환생 선수 (줄 강조 · 지금 팀)
                    bool golden = kind == "rebirthgolden";
                    if (golden || kind == "hall")
                    {
                        league.HallOfFame[1].Reborn = true;
                        league.HallOfFame[1].RebornPlayerId = rookie2.Id;
                    }
                    league.HallOfFame[3].Reborn = true;
                    league.HallOfFame[3].ReRetiredSeason = 9;   // 환생했다가 다시 은퇴한 선수 (회색 꼬리표)
                    if (kind == "hall")
                    {
                        shell.Navigate(Page.HallOfFame);
                        break;
                    }
                    Player[] back = golden ? new[] { rookie, rookie2 } : new[] { rookie };
                    p.Data.RebornPlayerId = rookie.Id;
                    p.Data.RebornPlayerIds = back.Select(x => x.Id).ToArray();
                    p.Data.DraftResults = back.Select((x, i) => new Basketball.Sim.Offseasons.DraftResult
                    {
                        Round = 1, Pick = 3 + i * 4, TeamId = league.TeamOf(x.Id).Id, PlayerId = x.Id, Name = x.Name,
                    }).ToList();
                    foreach (int n in new[] { 1, 2, 4, 5, 6 }) p.Data.DraftResults.Add(new Basketball.Sim.Offseasons.DraftResult { Round = 1, Pick = n, PlayerId = -n });   // 1라운드 3순위 · 7순위
                    shell.Navigate(Page.PlayerHome);
                    break;
                }
                case "records":
                case "recordsseason":
                case "recordsgame":
                {
                    // NBA 기록판: 리그 선수 둘과 내 선수가 실제 기록을 넘은 것처럼 (시즌 2·3)
                    var book = p.RecordBook;
                    Player[] stars = p.League.Teams.SelectMany(t => t.Roster).Where(x => x.Id != p.MyId).OrderByDescending(x => x.Ovr).Take(2).ToArray();
                    Basketball.Sim.Records.LeagueRecord Cand(string id, int value, Player who, int season, string detail) => new Basketball.Sim.Records.LeagueRecord
                    {
                        Id = id, Value = value, Holder = who.KoreanName, Team = p.League.TeamOf(who.Id)?.Identity.KoreanName ?? "", When = Basketball.Sim.Records.NbaRecords.SeasonLabel(season, p.League.StartYear),
                        Detail = detail, PlayerId = who.Id, SeasonNumber = season,
                    };
                    book.Offer(Cand("game-3pm", 15, stars[0], 2, "vs 시카고 윈즈"));
                    book.Offer(Cand("game-ast", 31, stars[1], 3, "vs 댈러스 랭글러스"));
                    book.Offer(Cand("season-3pm", 415, stars[0], 2, ""));
                    book.Offer(Cand("season-stl", 305, p.Me, 3, ""));
                    book.Offer(Cand("career-3pm", 4251, stars[0], 3, ""));
                    shell.Navigate(Page.LeagueRecords);
                    var records = (LeagueRecordsPage)shell.PageOf(Page.LeagueRecords);
                    if (kind == "recordsseason") records.Pick(Basketball.Sim.Records.RecordScope.Season);
                    if (kind == "recordsgame") records.Pick(Basketball.Sim.Records.RecordScope.Game);
                    break;
                }
                case "replaybox":
                    // 명경기 보관함: 세 경기를 담은 상태
                    for (int i = 0; i < 3; i++) KeptGames.Keep(p, PlayMine(p));
                    shell.Navigate(Page.ReplayBox);
                    break;
                case "keepsummary":
                    KeptGames.Keep(p, PlayMine(p));
                    shell.ShowResult(p.LastResult, 0);
                    break;
                case "house":
                case "trainingplus":
                    // 내 집: 아파트에 도구 3개를 놓은 상태
                    p.Data.Money = 6_500_000 + 3 * MyHouse.GearPrice + MyHouse.Tiers[0].Price + MyHouse.Tiers[1].Price;
                    p.BuyNextHouse();
                    p.BuyNextHouse();
                    foreach (TrainingDrill d in new[] { TrainingDrill.ThreeShot, TrainingDrill.CatchAndShoot, TrainingDrill.BallHandling }) p.BuyGear(d);
                    shell.Navigate(kind == "house" ? Page.MyHouse : Page.PlayerHome);
                    if (kind == "house") ((MyHousePage)shell.PageOf(Page.MyHouse)).PickLine(TrainingLine.ThreePoint);
                    else TrainingPickPage.Open(shell);
                    break;
                case "camp":
                    while (!p.AtWinterCamp && !p.IsFinished) p.PlayNextGame();
                    shell.Navigate(Page.WinterCamp);
                    break;
                case "teamchanges":
                {
                    // 새 시즌 팀 변화 알림 (시작 연도 실제 리그): 확장팀 둘 + 이름 변경 하나인 것처럼
                    var teams = p.League.Teams;
                    int n = p.League.SeasonNumber;
                    p.League.TeamChanges.Add(new Basketball.Sim.Offseasons.TeamChange { SeasonNumber = n, Kind = Basketball.Sim.Offseasons.TeamChangeKind.Joined, TeamId = teams[teams.Count - 2].Id, NewName = teams[teams.Count - 2].Identity.KoreanName });
                    p.League.TeamChanges.Add(new Basketball.Sim.Offseasons.TeamChange { SeasonNumber = n, Kind = Basketball.Sim.Offseasons.TeamChangeKind.Joined, TeamId = teams[teams.Count - 1].Id, NewName = teams[teams.Count - 1].Identity.KoreanName });
                    p.League.TeamChanges.Add(new Basketball.Sim.Offseasons.TeamChange { SeasonNumber = n, Kind = Basketball.Sim.Offseasons.TeamChangeKind.Renamed, TeamId = teams[3].Id, OldName = "시애틀 파이어스", NewName = teams[3].Identity.KoreanName });
                    shell.Navigate(Page.PlayerHome);
                    break;
                }
                case "jersey":
                    p.Data.Jersey = p.TakenNumbers().Min();   // 이적한 팀에 같은 번호가 있는 상황
                    shell.Navigate(Page.PlayerHome);
                    break;
                case "intro":
                    shell.PlayerPlayNextGame();   // 경기 시작 전 스타팅
                    break;
                case "bench":
                case "court":
                case "courtbox":
                case "sound":
                case "highlights":
                case "skip":
                case "highlightssome":   // 볼 장면 종류: 득점 · 슛 실패 · 어시스트만 (확정 시안 P66FlowSome)
                case "skipzero":         // 볼 장면 종류 0개: 멈춤 카드 (P66Zero)
                {
                    MyGameScreen game = shell.PlayerPlayNextGame();
                    for (int tries = 0; tries < 30 && game.Result.Home.Lines.Concat(game.Result.Away.Lines).All(l => l.Player.Id != p.MyId || !l.Played); tries++)
                    {
                        game.SkipToEnd();
                        game = shell.PlayerPlayNextGame();
                    }
                    ReplayTimeline tl = ReplayTimeline.Build(game.Result);
                    int enter = MyGameFlow.FirstEntryDs(tl, p.MyId);
                    // 벤치: 벤치에 있는 1쿼터 뒤 첫 순간 / 코트: 첫 투입 3분 뒤
                    float at = tl.Frames.Select(f => (float)f.TimeDs).FirstOrDefault(t => t > enter + 900 && MyGameFlow.IsOnCourt(tl, (int)t, p.MyId));
                    if (at <= 0f) at = enter + 300f;
                    if (kind == "bench")
                    {
                        at = tl.Frames.Select(f => (float)f.TimeDs).FirstOrDefault(t => t > 3000f && !MyGameFlow.IsOnCourt(tl, (int)t, p.MyId));
                    }
                    if (kind == "highlights" || kind == "skip" || kind == "highlightssome" || kind == "skipzero")
                    {
                        // 내 활약만 보기: 두 번째 장면 이벤트 1초 전 / 그 장면이 끝난 뒤 넘기는 중
                        game.SetHighlightsOnly(true);
                        if (kind == "highlightssome") game.SetSceneKinds(MySceneKind.Score | MySceneKind.Miss | MySceneKind.Assist);
                        if (kind == "skipzero") game.SetSceneKinds(MySceneKind.None);
                        if (kind == "highlightssome") kind = "highlights";
                        if (kind == "skipzero") kind = "skip";
                        MyScene[] shown = game.Scenes.Where(x => MySceneKinds.Shows(x, game.SceneKinds)).ToArray();
                        MyScene scene = shown.Length > 0 ? shown[Math.Min(1, shown.Length - 1)] : game.Scenes[Math.Min(1, game.Scenes.Count - 1)];
                        game.View.Seek(kind == "highlights" ? scene.EventDs - 10 : scene.EndDs);
                        game.Advance(0f);
                        if (kind == "skip") game.Advance(0.5f);
                        break;
                    }
                    game.View.Seek(at);
                    game.Advance(0.01f);
                    if ((kind == "court" || kind == "courtbox") && game.Mode != MyGameView.Court) game.WatchFromBench();
                    if (kind == "courtbox")
                    {
                        game.ShowBox(true);   // 오른쪽 칸: 양 팀 선수 기록 (득점 순)
                        game.SortBox(4);
                    }
                    break;
                }
                case "allstar":          // 올스타 발표 창 (휴식기 가운데 날 뒤 내 선수 홈)
                case "allstargame":      // 올스타 경기 화면 (2쿼터 중간)
                case "allstarsummary":   // 올스타 결과
                {
                    while (p.Season.AllStars == null && !p.IsFinished)
                    {
                        if (p.AtWinterCamp) p.RunWinterCamp();
                        else p.SimulateDay();
                    }
                    if (p.JerseyTaken)   // 등번호 알림창이 먼저 뜨지 않게 겹치지 않는 번호로
                    {
                        int free = Enumerable.Range(0, 100).First(n => !p.TakenNumbers().Contains(n));
                        p.SetJersey(free);
                    }
                    if (kind == "allstar")
                    {
                        shell.Rebuild();
                        break;
                    }
                    p.SeeAllStars();
                    if (kind == "allstarsummary")
                    {
                        shell.PlayerAllStarResult();
                        break;
                    }
                    MyGameScreen star = shell.PlayerWatchAllStar();
                    star.View.Seek(9000f);
                    star.Advance(0.01f);
                    break;
                }
                case "summary":
                case "summarybig":
                case "details":
                    shell.ShowResult(PlayMine(p, kind == "summarybig" ? 4 : 0), 0);
                    if (kind == "details") shell.Navigate(Page.Details);
                    break;
                case "helpratings":
                case "helptable":   // 작전 카드 탭의 상성표 보기
                    shell.Navigate(Page.Help);
                    ((HelpPage)shell.PageOf(Page.Help)).Pick(HelpPage.Tab.Cards);
                    ((HelpPage)shell.PageOf(Page.Help)).PickCardsView(true);
                    break;
                case "helpcards":
                case "helpskills":
                case "helpgrowth":
                case "helptips":
                    shell.Navigate(Page.Help);
                    ((HelpPage)shell.PageOf(Page.Help)).Pick(kind == "helpcards" ? HelpPage.Tab.Cards : kind == "helpskills" ? HelpPage.Tab.Skills
                        : kind == "helpgrowth" ? HelpPage.Tab.Growth : kind == "helptips" ? HelpPage.Tab.Tips : HelpPage.Tab.Ratings);
                    break;
                case "starterhint":
                    shell.Navigate(Page.PlayerHome);
                    break;
                case "careerseasons":   // 시즌별 기록 탭 (여러 시즌)
                case "careerfirst":     // 시즌별 기록 탭 (첫 시즌)
                    PlayMine(p);
                    if (kind == "careerseasons") Fake(p);
                    if (int.TryParse(ReplaySceneTools.Arg("-allRookie"), out int rookieTeam)) p.Data.Awards.Add(AllRookieMarks.Label(rookieTeam, 1));   // 올루키 꼬리표 (1 · 2군)
                    shell.Navigate(Page.CareerRecord);
                    ((CareerRecordPage)shell.PageOf(Page.CareerRecord)).PickTab(1);
                    break;
                case "career":
                    PlayMine(p);
                    Fake(p);
                    shell.Navigate(Page.CareerRecord);
                    break;
                case "retirement":
                    // 은퇴 기록 화면 (은퇴식이 끝난 뒤): 시안 예시 같은 레전드 커리어
                    FakeLegend(p);
                    p.Data.Retired = true;
                    shell.Navigate(Page.Retirement);
                    break;
                case "ceremony1":
                case "ceremony2":
                case "ceremony3":
                case "ceremony4":
                case "ceremony5":
                case "ceremony6":
                case "ceremonyfilm":
                case "ceremonylow":
                {
                    // 은퇴식 장면 ①~⑤ (레전드 예시: 다섯 장면 모두) / 낮은 등급 (③ 커리어 평가에서 끝나는 세 장면)의 마지막 장면
                    if (kind == "ceremonylow") FakeBench(p);
                    else FakeLegend(p);
                    p.Data.Retired = true;
                    if (kind == "ceremonyfilm")   // 트로피 확인용 상: 시즌 1 신인 · 올루키, 3 올스타, 7 우승 · MVP 외 넷(여섯 개), 10 우승 · 플레이오프 MVP 외 다섯(+N)
                    {
                        foreach (string a in new[] { "시즌 1 신인상", "시즌 1 올루키 1군", "시즌 3 올스타", "시즌 7 올스타", "시즌 7 올스타 MVP", "시즌 7 올해의 수비수", "시즌 7 기량발전상",
                                     "시즌 10 올스타", "시즌 10 올스타 MVP", "시즌 10 올해의 수비수", "시즌 10 식스맨상", "시즌 10 기량발전상" })
                            p.Data.Awards.Add(a);
                    }
                    var record = (CareerRecordPage)shell.PageOf(Page.Retirement);
                    record.OpenCeremony();
                    shell.Navigate(Page.Retirement);
                    RetirementCeremony ceremony = record.Ceremony;
                    if (kind == "ceremonyfilm")
                    {
                        // 시즌 필름 중간: -showAt 초 (기본 3초)
                        ceremony.Go(ceremony.Scenes.ToList().IndexOf(Basketball.Sim.PlayerMode.CeremonyScene.Film));
                        float at = float.TryParse(ReplaySceneTools.Arg("-showAt"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float s) ? s : 3f;
                        ceremony.Advance(Math.Min(at, ceremony.SceneSeconds - 0.01f));
                        break;
                    }
                    int scene = kind == "ceremonylow" ? ceremony.Scenes.Count - 1 : kind[8] - '1';
                    ceremony.Go(Math.Min(scene, ceremony.Scenes.Count - 1));
                    ceremony.Settle();   // 숫자는 다 올라가고 깃발은 걸린 모습
                    break;
                }
                default:
                    // 따로 준비가 필요 없는 메뉴 화면은 화면 이름 그대로 (schedule, teamroster, standings, saves …)
                    if (!Enum.TryParse(kind, true, out Page menuPage)) throw new ArgumentException($"unknown -player page '{kind}'");
                    shell.Navigate(menuPage);
                    break;
            }
        }

        // 규칙 변경 선택 창 예시: 지금 커리어(시즌 도중)를 옛 규칙 판 세이브로 다시 연다. 시즌 시작 기록이 없는 옛 세이브(ruleconfirm)와
        // 여러 판을 건너뛴 세이브(rulechoicemulti)도 만든다. 보유 자금 · 집이 비어 보이지 않게 조금 채운다
        private static PlayerCareerSession OldRulesSave(PlayerCareerSession p, string kind)
        {
            if (kind == "ruleconfirm") p.Data.SeasonStartPack = new byte[0];
            p.Data.Money += 600_000;
            p.Data.HouseLevel = Math.Max(p.Data.HouseLevel, 2);
            Basketball.Sim.Saves.SaveGame save = p.ToSave();
            save.Season.RulesVersion = kind == "rulechoicemulti" ? Basketball.Sim.Seasons.SeasonRules.ThreeBalance : Basketball.Sim.Seasons.SeasonRules.AbilityRetirement;
            return PlayerCareerSession.FromSave(save, p.Data, UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId));
        }

        // 작업 79 은퇴 창: 36세(능력치 80)로 20경기 시즌을 끝까지 치르고 시즌 마무리를 누른 모습 (confirm = [은퇴한다…]를 누른 확인 창)
        private static void RetireChoiceShot(HomeBootstrap bootstrap, bool confirm, bool contractEnds)
        {
            Basketball.Sim.Data.DataPack pack = UnityPackLoader.Load("fictional");
            Basketball.Sim.Finance.LeagueRules rules = UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId);
            PlayerCareerSession fresh = PlayerCareerSession.NewCareer(pack, rules, new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, 1, 20);
            Basketball.Sim.Saves.SaveGame save = fresh.ToSave();
            foreach (Basketball.Sim.Saves.LeagueSave league in new[] { save.Season.StartLeague, save.Season.State?.League })
            {
                if (league == null) continue;
                foreach (Basketball.Sim.Saves.PlayerSave pl in league.Teams.SelectMany(t => t.Roster).Concat(league.FreeAgents).Where(x => x.Id == fresh.MyId))
                {
                    pl.Age = 36;
                    pl.Ratings = Enumerable.Repeat(80, pl.Ratings.Length).ToArray();
                    pl.Potential = 80;
                }
                if (!contractEnds) continue;
                foreach (Basketball.Sim.Saves.ContractSave c in league.Contracts.Where(x => x.PlayerId == fresh.MyId))
                    c.Salaries = c.Salaries.Take(1).ToArray();   // 남은 해가 이번 시즌뿐 (FA)
            }
            PlayerCareerSession p = PlayerCareerSession.FromSave(save, fresh.Data, pack, rules);
            while (!p.IsFinished)
            {
                if (p.AtWinterCamp) p.RunWinterCamp();
                else p.SimulateDay();
            }
            p.SeeAwards(p.PendingAwards);
            p.SeeAwards(p.PendingAwards);
            for (int i = 0; i < 10 && p.CurrentPlayoffAlert != null; i++) p.SeePlayoffAlert();
            bootstrap.ShowPlayerCreate("fictional", 1);
            bootstrap.StartPlayerCareer(p);
            bootstrap.View.PlayerFinishSeason();
            if (!confirm) return;
            bootstrap.View.Canvas.GetComponentsInChildren<UnityEngine.UI.Button>().First(b => b.name == RetireChoiceDialog.AskName).onClick.Invoke();
        }

        // minExtras: 경기 요약 "오늘 기록" 칩이 이만큼 붙는 경기까지 넘긴다
        private static GameResult PlayMine(PlayerCareerSession p, int minExtras = 0)
        {
            for (int i = 0; i < 40; i++)
            {
                GameResult r = p.PlayNextGame();
                PlayerLine mine = r?.Home.Lines.Concat(r.Away.Lines).FirstOrDefault(l => l.Player.Id == p.MyId && l.Played);
                if (mine != null && Results.ResultPage.TodayExtras(mine).Count >= minExtras) return r;
            }
            return p.LastResult;
        }

        // 은퇴·커리어 화면 예시용 지난 시즌 기록 (19세 → 37세 곡선)
        private static void Fake(PlayerCareerSession p)
        {
            int[] ovr = { 47, 58, 68, 76, 81, 84, 86, 85, 84, 82, 80, 78, 76, 74, 72, 70, 68, 66, 64 };
            string[] teams = { "PIT", "PIT", "PIT", "PIT", "BOS", "BOS", "BOS", "BOS", "BOS", "BOS", "MIA", "MIA", "MIA", "MIA", "MIA", "MIA", "MIA", "MIA", "MIA" };
            for (int i = 0; i < ovr.Length; i++)
            {
                int g = 82 - i % 5 * 3;
                p.Data.Seasons.Add(new CareerSeasonLine
                {
                    SeasonNumber = i + 1, Age = 19 + i, Ovr = ovr[i], TeamAbbr = teams[i], Games = g, Starts = i < 1 ? 10 : g, TimeDs = g * (i < 1 ? 900 : 2000) * 10,
                    Points = g * ovr[i] / 3, Reb = g * 4, Ast = g * 3, Tpm = g * 2, Tpa = g * 5, PlayoffGames = i % 3 == 0 ? 0 : 10, Champion = i == 6 || i == 9,
                });
                p.Data.TeamRecords.Add($"{40 + i % 7 * 3}승 {42 - i % 7 * 3}패");
            }
        }
    }
}
