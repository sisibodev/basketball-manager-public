using System.Collections.Generic;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // "시즌 처음부터 다시" 확인 창 (시안 P62Confirm · P62ConfirmFull): 선택 창 대신 뜨는 먹색 창 1060 × 764.
    // 표 = 항목 · 지금 값 → 다시 시작하면 값(붉은색). 시즌 시작 기록이 없는 시즌(업데이트 전에 시작)은
    // 보유 자금 · 집 · 도구 두 줄이 "= 지금 그대로"(초록), 있는 시즌은 "→ 시즌 시작 때 값"
    public static partial class RulesChoiceDialog
    {
        private const float CX = 430f, CY = 158f, CW = 1060f, CH = 764f;
        private const float KeyW = 150f, NowW = 300f, ArrowW = 24f, ColGap = 12f, TableRowH = 44f;
        private static readonly Color TableLine = new Color(1f, 1f, 1f, 0.12f);
        private static readonly Color TableHeadLine = new Color(1f, 1f, 1f, 0.22f);

        public const string KeepNote = "보유 자금 · 산 집 · 도구는 지금 그대로 남습니다.";
        public const string RollbackNote = "이번 시즌에 번 돈과 산 집 · 도구도 시즌 시작 때로 돌아갑니다.";

        // 표 한 줄: keep = 그대로 남는 줄 ("=" + 초록 "지금 그대로")
        internal readonly struct ConfirmRow
        {
            public ConfirmRow(string key, string now, string after, bool keep = false)
            {
                Key = key;
                Now = now;
                After = after;
                Keep = keep;
            }

            public string Key { get; }
            public string Now { get; }
            public string After { get; }
            public bool Keep { get; }
        }

        private static void DrawConfirm(Transform parent, PlayerCareerSession p, Actions actions)
        {
            Transform d = Window(parent, "RulesConfirm", CX, CY, CW, CH);
            SeasonSpot spot = SeasonSpot.Of(p);
            float w = CW - PadX * 2f;
            Kit.Tag(d, "Tag", "되돌릴 수 없음", PadX, PadTop, FixedPalette.Bad, Color.white, 14, 24f);
            Ui.Label(d, "Title", $"시즌 {SeasonWithParticle(p.Year)} 처음부터 다시 시작합니다", PadX, PadTop + 34f, w, 42f, 34, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            string games = spot.RegularDone ? $"정규 시즌 {spot.Total}경기와 플레이오프를" : $"{spot.Played}경기를";
            Text desc = Ui.Label(d, "Desc", $"이번 시즌 {games} 버리고 시즌 {p.Year} 첫 경기 전으로 돌아가 새 규칙(판 {PlayerCareerSession.NewRulesVersion})으로 시작합니다. 지난 시즌까지의 커리어 기록은 그대로입니다.",
                PadX, PadTop + 82f, w, 26f, 17, Dim);
            float y = PadTop + 82f + Wrapped(desc, w, 17f * 1.5f) + 14f;

            y = Table(d, ConfirmRows(p), PadX, y);

            bool copy = p.HasSeasonStartCopy;
            string note = copy ? RollbackNote
                : $"<color=#6FD6AE><b>{KeepNote}</b></color> 이 시즌은 업데이트 전에 시작해서 시즌 시작 때의 자금 · 집 · 도구가 저장돼 있지 않습니다. 다음 시즌부터는 이것도 함께 돌아갑니다.";
            const float notePadX = 16f, notePadY = 12f;
            Image box = Ui.Rect(d, "Note", PadX, y + 14f, w, 40f, FixedPalette.InkCell, 10);
            Text noteText = Ui.Label(box.transform, "Text", note, notePadX, notePadY, w - notePadX * 2f, 22f, 15, Color.white);
            float nh = Wrapped(noteText, w - notePadX * 2f, 15f * 1.5f);
            box.rectTransform.sizeDelta = new Vector2(w, nh + notePadY * 2f);

            float by = CH - PadBottom - GoH;
            const float restartW = 330f, backW = 180f;
            RedButton(d, "RulesRestart", $"시즌 {p.Year} 처음부터 다시 시작", CW - PadX - restartW, by, restartW, GoH, actions.Restart, 19);
            FixedButtons.Outline(d, "RulesBack", "돌아가기", CW - PadX - restartW - 12f - backW, by, backW, GoH, () => actions.Back(),
                Color.clear, Color.white, Color.white, 2f, 19);
        }

        // 머리 줄 + 표. 다 그린 아래 끝 y를 돌려준다
        private static float Table(Transform d, IReadOnlyList<ConfirmRow> rows, float x, float y)
        {
            float w = CW - PadX * 2f;
            float nowX = x + KeyW + ColGap, arrowX = nowX + NowW + ColGap, afterX = arrowX + ArrowW + ColGap, afterW = x + w - afterX;
            Ui.Label(d, "TableNow", "지금", nowX, y, NowW, 20f, 13, Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(d, "TableAfter", "다시 시작하면", afterX, y, afterW, 20f, 13, Dim, TextAnchor.MiddleLeft, FontStyle.Bold);
            y += 24f;
            Ui.Rect(d, "TableHeadLine", x, y, w, 2f, TableHeadLine).raycastTarget = false;
            y += 2f;
            for (int i = 0; i < rows.Count; i++)
            {
                ConfirmRow row = rows[i];
                Ui.Label(d, $"Key {i}", row.Key, x, y, KeyW, TableRowH, 16, Dim, TextAnchor.MiddleLeft);
                Ui.Label(d, $"Now {i}", row.Now, nowX, y, NowW, TableRowH, Kit.FitSize(row.Now, 16, 13, NowW, FontStyle.Normal), Color.white, TextAnchor.MiddleLeft);
                Ui.Label(d, $"Arrow {i}", row.Keep ? "=" : "→", arrowX, y, ArrowW, TableRowH, 16, Dim, TextAnchor.MiddleLeft);
                string after = row.Keep ? "지금 그대로" : row.After;
                Ui.Label(d, $"After {i}", after, afterX, y, afterW, TableRowH, Kit.FitSize(after, 16, 13, afterW), row.Keep ? Up : Down, TextAnchor.MiddleLeft, FontStyle.Bold);
                y += TableRowH;
                Ui.Rect(d, $"RowLine {i}", x, y - 1f, w, 1f, TableLine).raycastTarget = false;
            }
            return y;
        }

        // 표 값은 지금 세이브에서 채운다. 시즌 시작 기록이 없으면 자금 · 집 · 도구 줄은 그대로 남는다
        internal static IReadOnlyList<ConfirmRow> ConfirmRows(PlayerCareerSession p)
        {
            SeasonSpot spot = SeasonSpot.Of(p);
            Team team = p.Team;
            PlayerSaveData start = p.SeasonStartCopy();
            int grown = p.SeasonGrowth().Count;
            PlayerSeasonLine line = p.Season.RegularSeasonStats.Find(p.MyId);
            string stats = line == null || line.Games == 0 ? "출전 기록 없음"
                : $"평균 {line.Points / (float)line.Games:0.0}점 · 경기 MVP {line.GameMvps}회";
            var rows = new List<ConfirmRow>
            {
                new ConfirmRow("경기 · 순위", team == null ? $"{spot.Played}경기 · 소속 팀 없음" : $"{spot.Played}경기 · {Labels.Record(p.Season.Standings.Of(team.Id))} · {ConferenceRank(p, team)}",
                    "0경기 · 시즌 첫 경기 전"),
                new ConfirmRow("내 선수 능력치", $"종합 {p.Me?.DisplayOvr ?? 0}", $"종합 {p.SeasonStartOvr} (시즌 시작 때)"),
                new ConfirmRow("스킬 · 훈련 성장", grown > 0 ? $"스킬 {p.MySkills.Count}개 · 이번 시즌 오른 능력치 {grown}개" : $"스킬 {p.MySkills.Count}개", "시즌 시작 때 그대로"),
                new ConfirmRow("이번 시즌 기록", stats, "기록 없음"),
                new ConfirmRow("소속 팀 · 선수단", team == null ? "이번 시즌 이적 · 부상 포함" : $"{team.Identity.KoreanName} · 이적 · 부상 포함", "시즌 시작 때 그대로"),
                new ConfirmRow("리그 전체", "다른 팀 전적 · 선수 기록", "처음부터 다시"),
                new ConfirmRow("보유 자금", Labels.Money(p.Data.Money), start == null ? "" : $"{Labels.Money(start.Money)} (시즌 시작 때)", start == null),
                new ConfirmRow("집 · 도구", HouseLine(p.Data.HouseLevel, p.GearCount),
                    start == null ? "" : $"{HouseLine(start.HouseLevel, p.SeasonStartGearCount(start))} (시즌 시작 때)", start == null),
            };
            return rows;
        }

        // "아파트 · 도구 3개" (집이 없으면 "집 없음")
        private static string HouseLine(int level, int gear)
        {
            string house = level <= 0 ? "집 없음" : MyHouse.Tiers[Mathf.Min(level, MyHouse.Tiers.Count) - 1].Name;
            return $"{house} · 도구 {gear}개";
        }

        // "서부 2위"
        private static string ConferenceRank(PlayerCareerSession p, Team team)
        {
            IReadOnlyList<TeamRecord> ranked = p.Season.Standings.Ranked(team.Identity.Conference);
            int rank = 1;
            for (int i = 0; i < ranked.Count; i++)
            {
                if (ranked[i].Team.Id == team.Id) rank = i + 1;
            }
            return $"{Labels.ConferenceName(team.Identity.Conference)} {rank}위";
        }

        // "6을" · "2를" (숫자 읽는 소리의 받침: 0 영 · 1 일 · 3 삼 · 6 육 · 7 칠 · 8 팔은 받침이 있다)
        public static string SeasonWithParticle(int year)
        {
            int last = year % 10;
            bool final = last == 0 || last == 1 || last == 3 || last == 6 || last == 7 || last == 8;
            return year + (final ? "을" : "를");
        }
    }
}
