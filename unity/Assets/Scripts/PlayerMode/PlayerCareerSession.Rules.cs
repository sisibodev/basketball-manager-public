using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;

namespace Basketball.Unity.PlayerMode
{
    // 패치로 육성 모드 규칙 판이 올라갔을 때 (2026-11-17 사용자: "유저에게 선택권을 주고 싶어"):
    // 시즌 도중이면 세 가지 중 고른다 — 이번 시즌 처음부터 새 규칙으로 / 지금부터 새 규칙 / 다음 시즌부터(지금과 같음).
    // 시즌 첫 경기 전이면 묻지 않고 바로 새 규칙. 한 번 고르면 같은 시즌 · 같은 판으로는 다시 묻지 않는다
    public sealed partial class PlayerCareerSession
    {
        // 지금 시즌이 쓰는 규칙 판 · 이 빌드의 육성 모드 규칙 판
        public int SeasonRulesVersion => Season.Options.RulesVersion;
        public static int NewRulesVersion => SeasonRules.PlayerModeCurrent;

        public string RulesKey => $"{Year}-rules-{NewRulesVersion}";

        // 고를 것이 있다: 은퇴 전 · 이번 시즌이 옛 판으로 진행 중 · 아직 고르지 않았다
        public bool RulesChoicePending => !Retired && SeasonRulesVersion < NewRulesVersion && !Data.SeenAlerts.Contains(RulesKey);

        // 지금부터 새 규칙: 시즌 구조(겨울 휴식기)가 같은 판끼리만 (판 2 이후). 그보다 옛 시즌은 처음부터 다시 · 다음 시즌만
        public bool CanApplyRulesNow => SeasonRulesVersion >= SeasonRules.WinterCamp;

        // 이번 시즌 시작 때 기록이 있어 돈 · 산 물건까지 정확히 되돌린다 (2026-11-17 전에 시작한 시즌은 없다)
        public bool HasSeasonStartCopy => Data.SeasonStartPack != null && Data.SeasonStartPack.Length > 0;

        // ── 규칙 변경 선택 창이 읽는 값 (읽기만 한다) ──

        // 이번 정규 시즌에 소속 팀이 치른 경기 (팀이 없으면 리그 진행 비율로)
        public int MyTeamGamesPlayed
        {
            get
            {
                if (TeamId >= 0) return Season.Standings.Of(TeamId).Games;
                int total = Season.Schedule.Count;
                return total == 0 ? 0 : Season.RegularSeasonGamesPlayed * Season.Options.GamesPerTeam / total;
            }
        }

        // 시즌 시작 때 화면 종합 (시즌 OVR 추이의 첫 값, 없으면 지금 값)
        public int SeasonStartOvr => Data.OvrTrend.Count > 0 ? Ovr.Scale(Data.OvrTrend[0]) : Me?.DisplayOvr ?? 0;

        // 시즌 시작 때 기록 (돈 · 집 · 도구). 저장돼 있지 않은 시즌이면 null
        public PlayerSaveData SeasonStartCopy() => HasSeasonStartCopy ? MsgPackMapper.Unpack<PlayerSaveData>(Data.SeasonStartPack) : null;

        // 가진 훈련 도구 수 (산 것 + 집에 놓은 것, 겹치면 하나)
        public int GearCount => Data.OwnedGear.Union(Season.MyGear).Count();

        // 시즌 시작 때 가진 훈련 도구 수 (그때 산 것 + 그때 집에 놓은 것)
        public int SeasonStartGearCount(PlayerSaveData start) => start.OwnedGear.Union(Season.Options.MyGear).Count();

        // 다음 시즌부터 (지금과 같은 동작): 고른 것으로만 적는다
        public void KeepRulesUntilNextSeason() => SeeAlert(RulesKey);

        // 지금부터 새 규칙: 이번 시즌 지금 상태 그대로 규칙 판만 바꾼다 (앞 경기는 옛 규칙, 남은 경기는 새 규칙)
        public void ApplyRulesNow()
        {
            if (!CanApplyRulesNow) throw new InvalidOperationException($"rules {SeasonRulesVersion} cannot switch mid-season");
            SeasonSave save = Season.CreateSave();
            save.RulesVersion = NewRulesVersion;
            ReplaceSeason(Season.Restore(save, League.Rules));
            SeeAlert(RulesKey);
        }

        // 이번 시즌 처음부터 새 규칙: 시즌 시작 리그(로스터 · 능력치 · 스킬 · 계약)로 돌아가 첫날부터. 내 선수 기록은
        // 시즌 시작 때 모습이 있으면 그대로 되돌리고(돈 · 집 · 도구 포함), 없으면 이번 시즌 기록만 지운다 (돈 · 집 · 도구는 지금 그대로)
        public void RestartSeasonWithNewRules()
        {
            SeasonSave save = Season.CreateSave();
            save.State = null;
            save.Actions = Array.Empty<SeasonActionSave>();
            save.Day = 0;
            save.Phase = SeasonPhase.Preseason;
            save.RulesVersion = NewRulesVersion;
            ReplaceSeason(Season.Restore(save, League.Rules));
            if (HasSeasonStartCopy) RestoreSeasonStart();
            else ForgetThisSeason();
            SeeAlert(RulesKey);
        }

        // 시즌 첫 경기 전이면 처음부터 다시 해도 잃는 것이 없다: 묻지 않고 새 규칙으로
        internal void UpgradeRulesBeforeFirstGame()
        {
            if (Retired || SeasonRulesVersion >= NewRulesVersion || Season.Phase != SeasonPhase.Preseason) return;
            SeasonSave save = Season.CreateSave();
            save.RulesVersion = NewRulesVersion;
            ReplaceSeason(Season.Restore(save, League.Rules));
        }

        // 시즌이 시작될 때 (새 커리어 · 새 시즌): 이 기록을 그대로 접어 둔다
        internal void KeepSeasonStart()
        {
            Data.SeasonStartPack = Array.Empty<byte>();
            Data.SeasonStartPack = MsgPackMapper.Pack(Data);
        }

        private void RestoreSeasonStart()
        {
            byte[] pack = Data.SeasonStartPack;
            PlayerSaveData start = MsgPackMapper.Unpack<PlayerSaveData>(pack);
            start.SeasonStartPack = pack;   // 다시 처음부터 할 수 있게 그대로 둔다
            start.SeenAlerts.RemoveAll(k => k == RulesKey);
            // 시즌 시작 뒤에 본 오프시즌 소식(FA 시장 · 드래프트 · 은퇴)과 처음 시작 안내는 다시 띄우지 않는다
            foreach (string key in new[] { FaMarketKey, DraftKey, RetireesKey })
            {
                if (Data.SeenAlerts.Contains(key) && !start.SeenAlerts.Contains(key)) start.SeenAlerts.Add(key);
            }
            start.FirstRunGuidePending = start.FirstRunGuidePending && Data.FirstRunGuidePending;
            Data = start;
        }

        // 시즌 시작 때 모습이 없는 옛 세이브: 이번 시즌에 쌓인 것만 지운다 (오프시즌에 본 FA · 드래프트 · 은퇴 알림은 남긴다)
        private void ForgetThisSeason()
        {
            Data.HighGames = Math.Max(0, Data.HighGames - Data.SeasonGames);
            string when = $"시즌 {Year} ";
            Data.KeptGames.RemoveAll(g => g.When != null && g.When.StartsWith(when, StringComparison.Ordinal));
            Data.AllStarGames.RemoveAll(g => g.When != null && g.When.StartsWith(when, StringComparison.Ordinal));
            Data.Awards.RemoveAll(a => a.StartsWith(when, StringComparison.Ordinal));
            var keep = new HashSet<string> { FaMarketKey, DraftKey, RetireesKey };
            Data.SeenAlerts.RemoveAll(k => k.StartsWith($"{Year}-", StringComparison.Ordinal) && !keep.Contains(k));
            Data.NewsSeenDay = -1;
            StartSeasonTracking();
        }

        private void ReplaceSeason(Season season)
        {
            UnityHistory.Attach(season.League, PackId);
            HallOfFame.SeedLegends(season.League, _pack);
            Season = season;
            _games.Clear();
            _view = null;
            _offers = null;
            _allStarLive = null;
            LastResult = null;
            LastGrowth = Array.Empty<RatingGain>();
            LastHighs = Array.Empty<(string, int, bool)>();
            LastBestGame = null;
        }
    }
}
