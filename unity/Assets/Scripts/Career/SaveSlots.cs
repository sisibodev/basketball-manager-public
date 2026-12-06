using System;
using System.IO;
using System.Linq;
using Basketball.Sim.Data;
using Basketball.Sim.Model;
using Basketball.Sim.Saves;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;
using UnityEngine;

namespace Basketball.Unity.Career
{
    // 세이브 슬롯 1~3 (persistentDataPath/saves/slotN.json)과 자동 저장 슬롯 0 (autosave.json, 경기가 끝날 때마다).
    // 테스트는 Root를 임시 폴더로 바꿔 쓴다
    public static class SaveSlots
    {
        public const int Count = 3;
        public const int Auto = 0;
        private static string _root;

        public static string Root
        {
            get
            {
                if (_root != null) return _root;
                string root = Path.Combine(Application.persistentDataPath, "saves");
                BringOldSaves(root);
                return root;
            }
            set => _root = value;
        }

        private const string OldProductName = "Basketball Manager";
        private static bool _oldSavesChecked;

        // 앱 이름을 바꾸면 저장 폴더도 바뀐다: 새 폴더가 비어 있으면 옛 폴더의 세이브를 복사한다 (옛 폴더는 그대로 둔다)
        private static void BringOldSaves(string root)
        {
            if (_oldSavesChecked || !Application.isPlaying) return;
            _oldSavesChecked = true;
            if (Directory.Exists(root)) return;
            try
            {
                DirectoryInfo company = Directory.GetParent(Application.persistentDataPath);
                string old = company == null ? null : Path.Combine(company.FullName, OldProductName, "saves");
                if (old == null || !Directory.Exists(old)) return;
                Directory.CreateDirectory(root);
                foreach (string file in Directory.GetFiles(old)) File.Copy(file, Path.Combine(root, Path.GetFileName(file)));
            }
            catch (IOException e)
            {
                Debug.LogError($"could not bring the old saves over: {e.Message}");
            }
            catch (System.UnauthorizedAccessException e)
            {
                Debug.LogError($"could not bring the old saves over: {e.Message}");
            }
        }

        // 저장할 파일 (메시지팩 .sav). 2026-11-10 전 세이브는 같은 이름의 .json으로 남아 있고, 그 슬롯에 다시 저장하면 .sav로 바뀐다
        public static string PathOf(int slot)
        {
            if (slot < Auto || slot > Count) throw new ArgumentOutOfRangeException(nameof(slot), slot, $"slot must be {Auto}-{Count}");
            return Path.Combine(Root, (slot == Auto ? "autosave" : $"slot{slot}") + UnitySaveFile.PackedExtension);
        }

        public static string JsonPathOf(int slot) => Path.ChangeExtension(PathOf(slot), ".json");

        // 읽을 파일: 메시지팩이 있으면 그것, 없으면 옛 JSON. 둘 다 없으면 null
        public static string FileOf(int slot)
        {
            if (File.Exists(PathOf(slot))) return PathOf(slot);
            return File.Exists(JsonPathOf(slot)) ? JsonPathOf(slot) : null;
        }

        public static bool Exists(int slot) => FileOf(slot) != null;

        public static string NameOf(int slot) => slot == Auto ? "자동 저장" : $"슬롯 {slot}";

        public static void Save(int slot, CareerSession session)
        {
            UnitySaveFile.Write(PathOf(slot), session.ToSave());
            Delete(JsonPathOf(slot));
            Delete(SidecarOf(slot));   // 감독 모드 세이브에는 육성 기록이 없다
            Delete(JsonSidecarOf(slot));
        }

        // ── 육성 모드: 같은 슬롯 파일(시뮬 세이브) + 옆 파일 slotN.player.sav (등번호·지명·지난 시즌 기록) ──

        public static string SidecarOf(int slot) => Path.ChangeExtension(PathOf(slot), ".player" + UnitySaveFile.PackedExtension);

        public static string JsonSidecarOf(int slot) => Path.ChangeExtension(PathOf(slot), ".player.json");

        public static void Save(int slot, PlayerMode.PlayerCareerSession session)
        {
            // 옆 파일을 먼저 쓴다: 중간에 실패하면 슬롯 파일은 이전 그대로라 감독 모드/이전 저장으로 읽힌다
            UnitySaveFile.WriteData(SidecarOf(slot), session.Data);
            UnitySaveFile.Write(PathOf(slot), session.ToSave());
            // 메시지팩으로 다 쓴 뒤에 옛 JSON을 지운다 (남겨 두면 나중에 옛 상태로 읽힐 수 있다)
            Delete(JsonPathOf(slot));
            Delete(JsonSidecarOf(slot));
        }

        private static void Delete(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }

        public static bool IsPlayerSave(int slot)
        {
            string path = FileOf(slot);
            return path != null && UnitySaveFile.Read(path).Season.MyPlayerId >= 0;
        }

        public static PlayerMode.PlayerCareerSession LoadPlayer(int slot)
        {
            string path = FileOf(slot) ?? throw new FileNotFoundException("no save in that slot", PathOf(slot));
            SaveGame save = UnitySaveFile.Read(path);
            DataPack pack = PackOf(save.PackId);
            FillKoreanNames(save.Season, pack);
            // 슬롯 파일과 같은 형식의 옆 파일 (없으면 다른 형식)
            string sidecar = UnitySaveFile.IsPacked(path) ? SidecarOf(slot) : JsonSidecarOf(slot);
            if (!File.Exists(sidecar)) sidecar = UnitySaveFile.IsPacked(path) ? JsonSidecarOf(slot) : SidecarOf(slot);
            PlayerMode.PlayerSaveData data = File.Exists(sidecar) ? UnitySaveFile.ReadData<PlayerMode.PlayerSaveData>(sidecar) : null;
            return PlayerMode.PlayerCareerSession.FromSave(save, data, pack, UnityRulesLoader.Load(save.RulesId));
        }

        // 그 세이브가 쓴 팩·규정 파일로 불러온다
        public static CareerSession Load(int slot)
        {
            SaveGame save = UnitySaveFile.Read(FileOf(slot) ?? throw new FileNotFoundException("no save in that slot", PathOf(slot)));
            DataPack pack = PackOf(save.PackId);
            FillKoreanNames(save.Season, pack);
            return CareerSession.FromSave(save, pack, UnityRulesLoader.Load(save.RulesId));
        }

        // 세이브가 쓴 리그 팩. 이 빌드에 없는 팩(공개판에서 연 실제 리그 세이브 등)이면 불러오기 오류(IOException)로 알린다
        private static DataPack PackOf(string packId)
        {
            if (!UnityPackLoader.Exists(packId))
            {
                throw new FileNotFoundException($"이 빌드에는 {LeaguePacks.Label(packId)} 데이터가 없다", UnityPackLoader.PathOf(packId));
            }
            return UnityPackLoader.Load(packId);
        }

        // 시즌 시작 리그와 저장 시점 리그(있으면) 둘 다
        private static void FillKoreanNames(SeasonSave season, DataPack pack)
        {
            FillKoreanNames(season.StartLeague, pack);
            if (season.State != null) FillKoreanNames(season.State.League, pack);
        }

        // 슬롯 목록에 보일 리그: 저장 시점 리그 (상태가 없는 옛 세이브는 시즌 시작 리그)
        private static LeagueSave NowLeague(SeasonSave season) => season.State?.League ?? season.StartLeague;

        // 한글 이름·팀 색이 없는 예전 세이브는 팩에서 약칭이 같은 팀의 것을 채운다
        public static void FillKoreanNames(LeagueSave league, DataPack pack)
        {
            foreach (TeamSave t in league.Teams)
            {
                if (t.NicknameKo.Length > 0 && t.PrimaryColor.Length > 0) continue;
                TeamIdentity source = pack.Teams.FirstOrDefault(p => p.Abbr == t.Abbr);
                if (source == null) continue;
                if (t.NicknameKo.Length == 0)
                {
                    t.CityKo = source.CityKo;
                    t.NicknameKo = source.NicknameKo;
                }
                if (t.PrimaryColor.Length == 0)
                {
                    t.PrimaryColor = source.PrimaryColor;
                    t.SecondaryColor = source.SecondaryColor;
                }
            }
        }

        // 한글 이름이 저장돼 있으면 한글, 아니면(예전 세이브) 영어
        private static string TeamName(TeamSave t) =>
            t.NicknameKo.Length > 0 ? $"{t.CityKo} {t.NicknameKo}".Trim() : $"{t.City} {t.Nickname}".Trim();

        // 슬롯 칸을 그 세이브 팀 색 · 마크로 그릴 때 쓰는 팀 (없으면 null)
        private static TeamIdentity Identity(TeamSave t) =>
            t == null ? null : new TeamIdentity(t.Abbr, t.City, t.Nickname, t.Conference, t.CityKo, t.NicknameKo, t.PrimaryColor, t.SecondaryColor);

        // 슬롯 목록에 보일 요약. 비었으면 null, 읽을 수 없으면 Error만 채운다
        public static SlotSummary Peek(int slot)
        {
            string path = FileOf(slot);
            if (path == null) return null;
            try
            {
                SaveGame save = UnitySaveFile.Read(path);
                CareerSave career = save.Career;
                LeagueSave league = NowLeague(save.Season);
                if (league.Teams.Any(t => t.NicknameKo.Length == 0)) FillKoreanNames(league, PackOf(save.PackId));
                int me = save.Season.MyPlayerId;
                TeamSave team = me >= 0 ? Array.Find(league.Teams, t => t.Roster.Any(p => p.Id == me))
                    : career == null ? null : Array.Find(league.Teams, t => t.Id == career.HumanTeamId);
                PlayerSave player = me >= 0 ? team?.Roster.FirstOrDefault(p => p.Id == me) : null;
                string playerName = me < 0 ? null : player == null ? "?" : KoreanNames.Of(player.FirstName.Length == 0 ? player.LastName : $"{player.FirstName} {player.LastName}");
                return new SlotSummary(slot, team == null ? "?" : TeamName(team), team?.Abbr ?? "?", career?.Year ?? 1,
                    save.Season.Day, save.Season.Phase, File.GetLastWriteTime(path), null, playerName, Identity(team));
            }
            catch (Exception ex) when (ex is InvalidDataException || ex is IOException)
            {
                return new SlotSummary(slot, "", "", 0, 0, SeasonPhase.Preseason, File.GetLastWriteTime(path), ex.Message);
            }
        }
    }

    public sealed class SlotSummary
    {
        public SlotSummary(int slot, string team, string abbr, int year, int day, SeasonPhase phase, DateTime savedAt, string error, string playerName = null,
            TeamIdentity identity = null)
        {
            PlayerName = playerName;
            Identity = identity;
            Slot = slot;
            Team = team;
            Abbr = abbr;
            Year = year;
            Day = day;
            Phase = phase;
            SavedAt = savedAt;
            Error = error;
        }

        public int Slot { get; }
        public string Team { get; }
        public string Abbr { get; }
        public int Year { get; }
        public int Day { get; }
        public SeasonPhase Phase { get; }
        public DateTime SavedAt { get; }   // 파일 수정 시각 (로컬 시간)
        public string Error { get; }
        public bool IsReadable => Error == null;
        public string PlayerName { get; }   // 육성 모드 세이브의 내 선수 (감독 모드면 null)
        public bool IsPlayerMode => PlayerName != null;
        public TeamIdentity Identity { get; }   // 그 세이브의 팀 (색 · 마크). 읽을 수 없거나 팀을 못 찾으면 null

        // 슬롯 목록 본문 한 줄째: 감독 모드는 팀, 육성 모드는 "육성 · 선수 (팀)"
        public string Headline => IsPlayerMode ? $"육성 · {PlayerName} ({Team})" : Team;
    }
}
