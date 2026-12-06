using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using UnityEngine;
using UnityEngine.UI;
using static Basketball.Unity.UI.CeremonyMotion;

namespace Basketball.Unity.UI
{
    // MVP 발표 연출 (확정 시안 P58MX · 움직이는 판 P59MvpPlay, 약 14초):
    // 후보마다 1.2초씩 팀 색 바탕에 시즌 최고의 한 경기 → 큰 팀 마크가 줄어들며 아래 칸으로 → 칸이 올라가 기록 표 머리 → 기록 여섯 줄 → "1위 N개"
    // → 5위 · 4위 · 3위를 차례로 지움 → 둘이 남은 채 암전 → 어둠 속에서 MVP 카드가 올라온다 → 지금 MVP 창
    public sealed partial class AwardsCeremony
    {
        private const float IntroEach = 1.2f, ShrinkFrom = 0.75f, ShrinkTo = 1.15f;   // 후보 소개 길이 · 마크가 칸으로 옮겨 가는 때
        private const float TableUp = 6.0f, RowsFrom = 6.6f, RowGap = 0.42f;          // 칸이 올라가 표 머리가 되는 때 · 기록 줄이 켜지는 때
        private const float BlackAt = 11.7f, MvpUpAt = 12.7f, MvpSlideAt = 13.6f;     // 암전 · MVP 카드 · 지금 창으로
        private static readonly float[] DropAt = { 9.8f, 10.4f, 11.0f };              // 5위 · 4위 · 3위를 지우는 때
        private const float ColW = 320f, SlotTop = 880f, HeadTop = 216f, MarkSmall = 90f, MarkBig = 396f, MarkBigX = 150f, MarkBigY = 320f;
        private static readonly string[] MvpRows = { "득점", "리바운드", "어시스트", "경기 MVP", "더블더블", "트리플더블" };
        private static readonly Color Ink = new Color(0x17 / 255f, 0x12 / 255f, 0x0E / 255f), Black = new Color(0x0B / 255f, 0x09 / 255f, 0x07 / 255f);
        private static readonly Color CellOff = new Color(1f, 1f, 1f, 0.08f), OnGold = new Color(0x3A / 255f, 0x2A / 255f, 0x1C / 255f);

        private float ColX(int i, int n) => (Ui.Reference.x - n * ColW) / 2f + 90f + i * ColW;

        private void MvpShowBuild(Transform body, SeasonAward award)
        {
            int[] order = Lineup(award.Top.Count);
            int n = order.Length;
            _slideAt = MvpSlideAt;
            _showEnd = MvpShowSeconds;
            _cheerAt = MvpUpAt;
            AwardVote[] cands = order.Select(r => award.Top[r]).ToArray();

            // 기록 표 (스테이지 바탕 위): 줄 이름 · 칸 · 1위 개수
            var rows = new CanvasGroup[MvpRows.Length];
            int[] firsts = new int[n];
            for (int r = 0; r < MvpRows.Length; r++)
            {
                rows[r] = Layer(body, $"MvpRow {r}");
                Ui.Label(rows[r].transform, "Key", MvpRows[r], 40f, 400f + r * 86f, 200f, 74f, 32, Muted, TextAnchor.MiddleRight, FontStyle.Bold);
                int[] vals = cands.Select(v => MvpValue(v.Line, r)).ToArray();
                int best = vals.Max();
                for (int i = 0; i < n; i++)
                {
                    bool top = best > 0 && vals[i] == best;
                    if (top) firsts[i]++;
                    Image cell = Ui.Rect(rows[r].transform, $"Cell {i}", ColX(i, n) + 20f, 400f + r * 86f, 270f, 74f, top ? Gold : CellOff, 12);
                    Ui.Label(cell.transform, "Value", MvpText(cands[i].Line, r), 0f, 0f, 270f, 74f, 50, top ? OnGold : Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
                }
            }
            CanvasGroup tally = Layer(body, "MvpTally");
            for (int i = 0; i < n; i++)
            {
                Ui.Label(tally.transform, $"Firsts {i}", $"1위 {firsts[i]}개", ColX(i, n), 400f + MvpRows.Length * 86f + 10f, 310f, 44f, 34,
                    firsts[i] > 0 ? Gold : Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            // 5위 · 4위 · 3위 지우기 (후보가 셋 이하이면 있는 만큼)
            var drops = new List<(CanvasGroup g, float at)>();
            for (int k = 0; k < DropAt.Length; k++)
            {
                int rank = SeasonAwards.Ballot - 1 - k;   // 4, 3, 2 (0부터)
                if (rank >= n || rank < 2) continue;
                int i = System.Array.IndexOf(order, rank);
                CanvasGroup g = Layer(body, $"Drop {rank + 1}");
                Ui.Rect(g.transform, "Shade", ColX(i, n) + 5f, 200f, 300f, 810f, new Color(0x17 / 255f, 0x12 / 255f, 0x0E / 255f, 0.88f), 16);
                Ui.Label(g.transform, "Rank", $"{rank + 1}위", ColX(i, n), 540f, 310f, 140f, 110, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
                drops.Add((g, DropAt[k]));
            }

            // 후보 소개 (팀 색 바탕 + 시즌 최고의 한 경기), 그 위에 팀 마크 · 이름 칸
            var intros = new CanvasGroup[n];
            for (int i = 0; i < n; i++) intros[i] = MvpIntro(body, cands[i], i, n);
            var marks = new RectTransform[n];
            var markGroups = new CanvasGroup[n];
            var names = new CanvasGroup[n];
            for (int i = 0; i < n; i++)
            {
                TeamIdentity team = _season.League.Teams[cands[i].Line.TeamId].Identity;
                markGroups[i] = Layer(body, $"SlotMark {i}", ColX(i, n) + 110f, SlotTop, MarkSmall, MarkSmall);
                marks[i] = (RectTransform)markGroups[i].transform;
                Kit.Mark(marks[i], "Mark", team, 0f, 0f, MarkSmall);
                names[i] = Layer(body, $"SlotName {i}", ColX(i, n), SlotTop + 100f, 310f, 44f);
                OneLine(names[i].transform, "Name", cands[i].Player.KoreanName, 0f, 0f, 310f, 44f, 32, 18, Color.white).alignment = TextAnchor.MiddleCenter;
            }

            Image black = Plain(body, "Blackout", 0f, 0f, Ui.Reference.x, Ui.Reference.y, Black);
            CanvasGroup mvp = Layer(body, "MvpReveal");
            Ui.Label(mvp.transform, "MvpWord", "MVP", 0f, 170f, Ui.Reference.x, 150f, 130, Gold, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
            CanvasGroup card = Candidate(mvp.transform, "MvpCard", AwardKind.Mvp, award.Winner, 770f, 360f, 380f, 506f, true);
            RectTransform cardRt = (RectTransform)card.transform;
            float fade = BlackAt + 0.1f + 0.3f;   // 표 층이 사라지는 때 (암전 뒤)

            _showAnim = t =>
            {
                float up = Smooth(t, TableUp, TableUp + 0.5f);
                for (int i = 0; i < n; i++)
                {
                    float t0 = i * IntroEach;
                    Alpha(intros[i], i == 0
                        ? At(t, t0 + IntroEach - Ramp, 1f, t0 + IntroEach, 0f)
                        : At(t, t0, 0f, t0 + Ramp, 1f, t0 + IntroEach - Ramp, 1f, t0 + IntroEach, 0f));
                    float shrink = Smooth(t, t0 + ShrinkFrom, t0 + ShrinkTo);
                    float sx = ColX(i, n) + 110f;
                    float x = Mathf.Lerp(MarkBigX, sx, shrink), y = Mathf.Lerp(MarkBigY, SlotTop, shrink) - (SlotTop - HeadTop) * up;
                    float s = Mathf.Lerp(MarkBig / MarkSmall, 1f, shrink);
                    Place(marks[i], x, y);
                    marks[i].localScale = new Vector3(s, s, 1f);
                    float dim = At(t, BlackAt - Ramp, 1f, BlackAt, 0.25f, fade - Ramp, 0.25f, fade, 0f);
                    Alpha(markGroups[i], (i == 0 ? 1f : At(t, t0, 0f, t0 + Ramp, 1f)) * dim);
                    Alpha(names[i], At(t, t0 + IntroEach - 0.4f, 0f, t0 + IntroEach, 1f) * dim);
                    Place((RectTransform)names[i].transform, ColX(i, n), SlotTop + 100f - (SlotTop - HeadTop) * up);
                }
                for (int r = 0; r < rows.Length; r++)
                {
                    float on = RowsFrom + r * RowGap;
                    Alpha(rows[r], At(t, on - Ramp, 0f, on, 1f, BlackAt - Ramp, 1f, BlackAt, 0.25f, fade - Ramp, 0.25f, fade, 0f));
                }
                float tallyOn = RowsFrom + MvpRows.Length * RowGap;
                Alpha(tally, At(t, tallyOn - Ramp, 0f, tallyOn, 1f, BlackAt - Ramp, 1f, BlackAt, 0.25f, fade - Ramp, 0.25f, fade, 0f));
                foreach ((CanvasGroup g, float at) in drops) Alpha(g, At(t, at - Ramp, 0f, at, 1f, fade - Ramp, 1f, fade, 0f));
                black.color = new Color(Black.r, Black.g, Black.b, At(t, BlackAt - 0.5f, 0f, BlackAt, 1f, MvpSlideAt - 0.1f, 1f, MvpSlideAt + 0.4f, 0f));
                Alpha(mvp, At(t, MvpUpAt - Ramp, 0f, MvpUpAt, 1f, MvpSlideAt + 0.15f, 1f, MvpSlideAt + 0.3f, 0f));
                float cs = At(t, MvpUpAt - Ramp, 0.8f, MvpUpAt, 1f);
                cardRt.localScale = new Vector3(cs, cs, 1f);
            };
        }

        // 후보 소개 한 장: 팀 색 바탕(왼쪽 팀 주 색 → 오른쪽 어둡게), 시즌 최고의 한 경기 날짜와 상대 · 큰 기록 · 이름 · 팀, 오른쪽 위 "후보 n / 5"
        private CanvasGroup MvpIntro(Transform body, AwardVote v, int i, int n)
        {
            TeamIdentity team = _season.League.Teams[v.Line.TeamId].Identity;
            Theme tt = ThemeSettings.ForTeam(team);
            CanvasGroup g = Layer(body, $"MvpIntro {i}");
            Transform c = g.transform;
            float stop = Mathf.Round(Ui.Reference.x * 0.6f);
            SlantGraphic.Add(c, "BgFrom", 0f, 0f, stop + 1f, Ui.Reference.y, tt.TeamMain, tt.Bg, 0f, false);
            SlantGraphic.Add(c, "BgTo", stop, 0f, Ui.Reference.x - stop, Ui.Reference.y, tt.Bg, Ink, 0f, false);
            Plain(c, "Floor1", 0f, 850f, Ui.Reference.x, 90f, new Color(0f, 0f, 0f, 0.22f));
            Plain(c, "Floor2", 0f, 940f, Ui.Reference.x, 140f, new Color(0f, 0f, 0f, 0.55f));
            Ui.Label(c, "Count", $"후보 {i + 1} / {n}", 1100f, 190f, 700f, 56f, 44, Color.white, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            const float x = 620f, w = 1240f;
            SeasonBestGame b = v.Line.Best;
            if (b != null)
            {
                TeamIdentity opp = b.OpponentId >= 0 && b.OpponentId < _season.League.Teams.Count ? _season.League.Teams[b.OpponentId].Identity : null;
                string when = $"{b.Day + 1}일차 {(b.Home ? "vs" : "@")} {(opp == null ? "" : ChampionPath.ShortName(opp))}";
                Ui.Label(c, "When", when, x, 300f, w, 56f, 44, Color.white, TextAnchor.MiddleLeft);
                OneLine(c, "Big", BestLine(b), x, 366f, w, 190f, 160, 80, Color.white, Ui.Num);
            }
            OneLine(c, "Name", v.Player.KoreanName, x, 590f, w, 116f, 96, 48, Color.white);
            Ui.Label(c, "Team", team.KoreanName, x, 712f, w, 46f, 36, Color.white, TextAnchor.MiddleLeft);
            return g;
        }

        // "48점 15리바" · "22점 21리바 11어시": 득점 + 두 자릿수 기록 (없으면 리바 · 어시 중 큰 쪽)
        public static string BestLine(SeasonBestGame b)
        {
            var extra = new List<(int v, string k)> { (b.Reb, "리바"), (b.Ast, "어시"), (b.Stl, "스틸"), (b.Blk, "블록") };
            var big = extra.Where(e => e.v >= 10).ToList();
            if (big.Count == 0) big.Add(b.Reb >= b.Ast ? (b.Reb, "리바") : (b.Ast, "어시"));
            return $"{b.Points}점 " + string.Join(" ", big.Select(e => $"{e.v}{e.k}"));
        }

        // 기록 표 값 (비교용 정수: 경기당은 ×10)
        private static int MvpValue(PlayerSeasonLine l, int row) => row switch
        {
            0 => l.Games == 0 ? 0 : l.Points * 10 / l.Games,
            1 => l.Games == 0 ? 0 : l.Reb * 10 / l.Games,
            2 => l.Games == 0 ? 0 : l.Ast * 10 / l.Games,
            3 => l.GameMvps,
            4 => l.DoubleDoubles,
            _ => l.TripleDoubles,
        };

        private static string MvpText(PlayerSeasonLine l, int row) => row < 3 ? (MvpValue(l, row) / 10f).ToString("0.0") : $"{MvpValue(l, row)}회";
    }
}
