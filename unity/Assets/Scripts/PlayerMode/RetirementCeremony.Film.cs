using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;
using static Basketball.Unity.UI.CeremonyMotion;

namespace Basketball.Unity.PlayerMode
{
    // 은퇴식 ② 시즌 필름 (확정 시안 P58R2 · 움직이는 판 P59RetPlayb, 19시즌이면 약 15초):
    // 시즌 카드가 필름처럼 왼쪽으로 지나가고(시즌당 SeasonSeconds), 바탕은 가운데 온 시즌의 팀 색(팀을 옮길 때 약 1초에 걸쳐 바뀐다).
    // 위 두 줄은 가운데 온 시즌까지의 합계: 윗줄 선수 기록은 끊기지 않고 계속 올라가고, 아랫줄 MVP · 우승 · 플레이오프 MVP · 올스타는 그 시즌에 한 칸 오른다.
    // 필름이 걷히면 두 줄이 가운데로 조금 커지며 내려오고 "이름 · N시즌 최종 성적".
    // 작업 78: 시즌이 지나가는 중에 누르면 바로 최종 성적, 최종 성적은 저절로 넘어가지 않고 누를 때까지 기다린다. 시즌 카드에는 받은 상마다 트로피
    public sealed partial class RetirementCeremony
    {
        // 시즌 카드 한 장이 가운데에 머무는 시간 (사용자 결정 2026-11-16: 전체 길이를 이 값 하나로 조절한다.
        // 작업 78: 0.6 → 1.0초, 20시즌이면 카드가 지나가는 데 약 20초)
        public static float SeasonSeconds = 1f;

        private const float FilmFadeAfter = 0.9f, TotalsHold = 3.4f, FilmTail = 0.5f, TeamFade = 1f;
        private const float CardW = 270f, CardH = 360f, CardStep = 350f, CardX0 = 825f, CardY = 500f;
        private const float TotalsX = 120f, TotalsW = 1680f, TotalsY = 110f, AwardsY = 250f, Grow = 1.07f, GrowDown = 220f;
        private static readonly Color Cream = Rgb(0xF6, 0xE7, 0xC4), FilmMuted = Rgb(0xCD, 0xBF, 0xA8), Dim = new Color(1f, 1f, 1f, 0.4f);
        private static readonly Color GoldCard = Rgb(0xFB, 0xF0, 0xD2), CardText = Rgb(0x1C, 0x1D, 0x20), CardSub = Rgb(0x5B, 0x5F, 0x66);
        public const string FilmSkipHint = "아무 곳이나 누르면 최종 성적으로 넘어갑니다 ▶", FilmWaitHint = "클릭해서 계속 ▶";

        private Action<float> _filmAnim;
        private float _filmFinalAt;   // 필름이 걷히고 최종 성적이 뜨기 시작하는 시각 (시즌이 지나가는 중에 누르면 여기로)

        // 필름 장면 길이 (시즌 수와 SeasonSeconds로 정해진다): 마지막 시즌이 가운데 온 뒤 필름이 걷히고 최종 성적을 보인다
        public float FilmSeconds => FilmTimes(_p.Data.Seasons.Count).end;

        private static (float last, float fade, float end) FilmTimes(int seasons)
        {
            float last = SeasonSeconds + Math.Max(0, seasons - 1) * SeasonSeconds;
            return (last, last + FilmFadeAfter, last + TotalsHold + FilmTail);
        }

        private void Film(Transform b)
        {
            IReadOnlyList<CareerSeasonLine> seasons = _p.Data.Seasons;
            int n = seasons.Count;
            float fade = FilmTimes(n).fade;
            _filmFinalAt = fade;
            float per = SeasonSeconds;
            float CenterAt(int s) => per + s * per;   // s번째 시즌이 가운데 오는 때

            // 바탕: 팀이 바뀌는 시즌마다 한 장, 앞 장 위에 서서히 겹친다
            var stints = new List<(int from, CanvasGroup g)>();
            for (int s = 0; s < n; s++)
            {
                if (s > 0 && seasons[s].TeamAbbr == seasons[s - 1].TeamAbbr) continue;
                CanvasGroup g = Layer(b, $"FilmBg {s}");
                TeamIdentity team = TeamOf(_p, seasons[s].TeamAbbr) ?? _team;
                TeamBackground(g.transform, ThemeSettings.ForTeam(team));
                stints.Add((s, g));
            }

            CanvasGroup rails = Layer(b, "FilmRails");
            Ui.Rect(rails.transform, "RailTop", 0f, 470f, Ui.Reference.x, 10f, new Color(1f, 1f, 1f, 0.25f));
            Ui.Rect(rails.transform, "RailBottom", 0f, 880f, Ui.Reference.x, 10f, new Color(1f, 1f, 1f, 0.25f));
            // 가운데 자리 금색 틀 (네 변)
            const float fx = CardX0 - 10f, fy = CardY - 10f, fw = CardW + 20f, fh = CardH + 20f, line = 4f;
            Ui.Rect(rails.transform, "FrameTop", fx, fy, fw, line, HallGold);
            Ui.Rect(rails.transform, "FrameBottom", fx, fy + fh - line, fw, line, HallGold);
            Ui.Rect(rails.transform, "FrameLeft", fx, fy, line, fh, HallGold);
            Ui.Rect(rails.transform, "FrameRight", fx + fw - line, fy, line, fh, HallGold);

            HashSet<int> mvp = AwardSeasons(SeasonAwards.Name(AwardKind.Mvp));
            HashSet<int> finals = AwardSeasons(SeasonAwards.Name(AwardKind.PlayoffMvp));
            HashSet<int> allStar = AwardSeasons(PlayerCareerSession.AllStarLabel);
            CanvasGroup strip = Layer(b, "FilmStrip", 0f, 0f, CardX0 + n * CardStep, Ui.Reference.y);
            for (int s = 0; s < n; s++) SeasonCard(strip.transform, seasons[s], s, mvp, finals);
            List<(int season, CanvasGroup g)> shelves = Shelves(b, seasons, out CanvasGroup shelf);   // 필름 아래 선반 (RetirementCeremony.Trophies.cs)

            // 합계 두 줄
            string[] topKeys = { "경기", "득점", "리바운드", "어시스트", "스틸", "블록" };
            Func<CareerSeasonLine, int>[] top =
            {
                l => l.Games, l => l.Points, l => l.Reb, l => l.Ast, l => l.Stl, l => l.Blk,
            };
            string[] awardKeys = { "MVP", "우승", SeasonAwards.Name(AwardKind.PlayoffMvp), "올스타", "경기 MVP", "더블더블", "트리플더블" };
            Func<CareerSeasonLine, int>[] awards =
            {
                l => mvp.Contains(l.SeasonNumber) ? 1 : 0, l => l.Champion ? 1 : 0, l => finals.Contains(l.SeasonNumber) ? 1 : 0,
                l => allStar.Contains(l.SeasonNumber) ? 1 : 0, l => l.GameMvps, l => l.DoubleDoubles, l => l.TripleDoubles + l.QuadrupleDoubles,
            };
            bool[] stepped = { true, true, true, true, false, false, false };   // 그 시즌에 딱 오르는 칸

            RectTransform totals = Pivoted(b, "FilmTotals", 0f, 0f, Ui.Reference.x, Ui.Reference.y, 0.5f, 0f);
            var counters = new List<(Text value, Text key, float[] keys, bool step, bool award)>();
            float cw = TotalsW / topKeys.Length;
            for (int i = 0; i < topKeys.Length; i++)
            {
                float x = TotalsX + i * cw;
                Text key = Ui.Label(totals, $"TotalKey {i}", topKeys[i], x, TotalsY, cw, 32f, 26, FilmMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
                Text value = Ui.Label(totals, $"Total {i}", "0", x, TotalsY + 30f, cw, 90f, 76, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
                counters.Add((value, key, Running(seasons, top[i], CenterAt), false, false));
            }
            cw = TotalsW / awardKeys.Length;
            for (int i = 0; i < awardKeys.Length; i++)
            {
                float x = TotalsX + i * cw;
                Text key = Ui.Label(totals, $"AwardKey {i}", awardKeys[i], x, AwardsY, cw, 30f, 24, FilmMuted, TextAnchor.MiddleCenter, FontStyle.Bold);
                Text value = Ui.Label(totals, $"Award {i}", "0회", x, AwardsY + 28f, cw, 72f, 60, Dim, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
                counters.Add((value, key, Running(seasons, awards[i], CenterAt), stepped[i], true));
            }
            CanvasGroup final = Layer(b, "FilmFinal");
            Ui.Label(final.transform, "FinalHead", $"{_name} · {n}시즌 최종 성적", 0f, 190f, Ui.Reference.x, 80f, 64, Cream, TextAnchor.MiddleCenter, FontStyle.Bold);

            _filmAnim = t =>
            {
                for (int k = 1; k < stints.Count; k++)
                {
                    float cross = per + (stints[k].from - 0.5f) * per + 0.5f;   // 그 시즌이 가운데로 오는 길에서 색이 다 바뀐다
                    CeremonyMotion.Alpha(stints[k].g, At(t, cross - TeamFade, 0f, cross, 1f));
                }
                CeremonyMotion.Alpha(rails, At(t, fade - 0.4f, 1f, fade, 0f));
                CeremonyMotion.Alpha(strip, At(t, fade - 0.4f, 1f, fade, 0f));
                CeremonyMotion.Alpha(shelf, At(t, fade - 0.4f, 1f, fade, 0f));
                float pos = Mathf.Clamp(t - per, 0f, Math.Max(0, n - 1) * per) / per;
                Place((RectTransform)strip.transform, -pos * CardStep, 0f);
                int center = Mathf.RoundToInt(pos);   // 지금 가운데 금색 틀에 온 시즌
                foreach ((int season, CanvasGroup g) in shelves) g.alpha = season == center ? 1f : 0f;
                float grow = Smooth(t, fade, fade + 0.6f);
                float sc = Mathf.Lerp(1f, Grow, grow);
                totals.localScale = new Vector3(sc, sc, 1f);
                totals.anchoredPosition = new Vector2(Ui.Reference.x / 2f, -GrowDown * grow);
                CeremonyMotion.Alpha(final, At(t, fade, 0f, fade + 0.6f, 1f));
                if (_skipPill != null) _skipPill.alpha = t >= fade ? 0f : 1f;
                if (_waitPill != null) _waitPill.alpha = t >= fade ? 1f : 0f;
                foreach ((Text value, Text key, float[] keys, bool step, bool award) in counters)
                {
                    int v = Mathf.RoundToInt(step ? Stepped(t, keys) : At(t, keys));
                    value.text = award ? $"{v:N0}회" : v.ToString("N0");
                    if (!award) continue;
                    value.color = v > 0 ? HallGold : Dim;
                    key.color = v > 0 ? HallGold : FilmMuted;
                }
            };
        }

        // 시즌 카드: "시즌 N · 나이", 팀 마크, 그 시즌 종합(큰 숫자), 평균 득점, 팀 이름. MVP · 우승 시즌은 옅은 금색 + 금색 테두리, 아래에 받은 상마다 트로피
        private void SeasonCard(Transform strip, CareerSeasonLine l, int s, HashSet<int> mvp, HashSet<int> finals)
        {
            var marks = new List<string>();
            if (mvp.Contains(l.SeasonNumber)) marks.Add("MVP");
            if (l.Champion) marks.Add("우승");
            if (finals.Contains(l.SeasonNumber)) marks.Add(SeasonAwards.Name(AwardKind.PlayoffMvp));
            bool gold = marks.Count > 0;
            Image card = Ui.Rect(strip, $"Season {s}", CardX0 + s * CardStep, CardY, CardW, CardH, gold ? GoldCard : Color.white, 18);
            if (gold) Ui.Border(card, HallGold, 6f);
            Transform c = card.transform;
            TeamIdentity team = TeamOf(_p, l.TeamAbbr);
            Ui.Label(c, "When", $"시즌 {l.SeasonNumber} · {l.Age}세", 22f, 16f, CardW - 44f, 34f, 28, CardText, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (team != null) Kit.Mark(c, "Mark", team, 22f, 64f, 80f);
            Ui.Label(c, "Ovr", Ovr.Scale(l.Ovr).ToString(), 120f, 56f, CardW - 130f, 96f, 84, CardText, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(c, "Ppg", $"{l.PointsTenths / 10f:0.0}점", 22f, 160f, CardW - 44f, 56f, 44, CardText, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(c, "Team", team == null ? l.TeamAbbr : team.KoreanName, 22f, 226f, CardW - 44f, 32f, 24, CardSub, TextAnchor.MiddleLeft);
            Trophies(c, l);   // 그 시즌에 받은 상마다 트로피 하나 (RetirementCeremony.Trophies.cs)
        }

        // 받은 상 글에서 그 상을 받은 시즌 번호들
        private HashSet<int> AwardSeasons(string name) =>
            new HashSet<int>(_p.Data.Awards.Select(CareerEvaluation.ParseAward).Where(a => a.name == name).Select(a => a.season));

        // (시각, 누적 값) 쌍: 0초에 0, s번째 시즌이 가운데 오는 때에 그 시즌까지의 합
        private static float[] Running(IReadOnlyList<CareerSeasonLine> seasons, Func<CareerSeasonLine, int> f, Func<int, float> at)
        {
            var keys = new List<float> { 0f, 0f };
            int sum = 0;
            for (int s = 0; s < seasons.Count; s++)
            {
                sum += f(seasons[s]);
                keys.Add(at(s));
                keys.Add(sum);
            }
            return keys.ToArray();
        }

        // 한 번씩 오르는 칸: 시각이 지난 마지막 쌍의 값
        private static float Stepped(float t, float[] keys)
        {
            float v = 0f;
            for (int i = 2; i + 1 < keys.Length; i += 2)
            {
                if (t >= keys[i]) v = keys[i + 1];
            }
            return v;
        }

        private static RectTransform Pivoted(Transform parent, string name, float x, float y, float w, float h, float px, float py)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            rt.pivot = new Vector2(px, 1f - py);
            rt.anchoredPosition = new Vector2(x + px * w, -(y + py * h));
            return rt;
        }
    }
}
