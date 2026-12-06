using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using UnityEngine;
using UnityEngine.UI;
using static Basketball.Unity.UI.CeremonyMotion;

namespace Basketball.Unity.UI
{
    // 플레이오프 MVP 발표 연출 (확정 시안 P58F1 · 움직이는 판 P59FinPlay, 4라운드면 10초):
    // 우승 팀 마크 + "우승" → 라운드 칸이 1.5초마다 하나씩 놓이고, 아래 다섯 칸(최다 출전 · 리바운드 · 어시스트 · 스틸 · 득점, 우승 팀 안 경기당)이
    // 그 라운드까지의 누적 기록으로 바뀐다(1위가 바뀐 칸은 "바뀜") → MVP 띠가 올라오고 그 선수가 1위인 칸만 금색 → 수상 카드 + 우승 팀과 우승까지의 길
    public sealed partial class AwardsCeremony
    {
        private const float RoundEvery = 1.5f, StripAfter = 1.7f, FinalsSlide = 0.8f;
        private const float BoxX = 110f, BoxY = 490f, BoxW = 320f, BoxStep = 344f, StripW = 1580f;   // 띠는 오른쪽 아래 [건너뛰기]를 비켜 간다
        private static readonly string[] Leaders = { "최다 출전", "최다 리바운드", "최다 어시스트", "최다 스틸", "최다 득점" };
        private static readonly Color Cream = new Color(0xF6 / 255f, 0xE7 / 255f, 0xC4 / 255f);

        // 한 라운드까지의 한 칸: 1위 선수와 표시 값
        private sealed class LeaderCell
        {
            public Player Player;
            public string Value = "-";
        }

        private void FinalsShowBuild(Transform body, SeasonAward award)
        {
            int champ = _season.Playoffs?.ChampionId ?? award.Winner.Line.TeamId;
            TeamIdentity team = _season.League.Teams[champ].Identity;
            IReadOnlyList<ChampionRound> path = ChampionPath.Of(_season.Playoffs, _season.League);
            int rounds = path.Count;
            float[] at = Enumerable.Range(0, rounds).Select(k => RoundEvery * (k + 1)).ToArray();
            float mvpAt = RoundEvery * (rounds + 1);
            _slideAt = mvpAt + StripAfter;
            _showEnd = _slideAt + FinalsSlide;
            _cheerAt = mvpAt;

            // 바탕: 우승 팀 색에서 무대 색으로
            Theme tt = ThemeSettings.ForTeam(team);
            SlantGraphic.Add(body, "FinalsBg", 0f, 0f, Ui.Reference.x, Ui.Reference.y, tt.Bg, Ink, 0f, false);
            Ui.Label(body, "FinalsEyebrow", _title.Replace("시즌 ", "SEASON ").Replace(" 시상식", " PLAYOFFS"), 80f, 40f, 800f, 32f, 28, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(body, "FinalsTitle", SeasonAwards.Name(AwardKind.PlayoffMvp), 80f, 72f, 1000f, 72f, 56, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);

            CanvasGroup intro = Layer(body, "ChampIntro");
            Kit.Mark(intro.transform, "Mark", team, 810f, 200f, 300f);
            Ui.Label(intro.transform, "Won", "우승", 0f, 520f, Ui.Reference.x, 140f, 120, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            OneLine(intro.transform, "Team", team.KoreanName, 0f, 660f, Ui.Reference.x, 90f, 72, 40, Color.white).alignment = TextAnchor.MiddleCenter;

            float rw = rounds == 0 ? 400f : Mathf.Min(400f, (1700f - (rounds - 1) * 34f) / rounds);
            var roundBoxes = new RectTransform[rounds];
            var roundGroups = new CanvasGroup[rounds];
            var labels = new CanvasGroup[rounds];
            for (int k = 0; k < rounds; k++)
            {
                roundGroups[k] = Layer(body, $"Round {k}", BoxX + k * (rw + 34f), 250f, rw, 190f);
                roundBoxes[k] = (RectTransform)roundGroups[k].transform;
                RoundBox(roundGroups[k].transform, path[k], rw);
                labels[k] = Layer(body, $"UpTo {k}");
                string upto = k == 0 ? $"{path[0].Name} 기록" : k == rounds - 1 ? "플레이오프 전체 기록" : $"{path[0].Name} ~ {path[k].Name} 누적 기록";
                Ui.Label(labels[k].transform, "Text", upto + " · 경기당", BoxX, 448f, 1200f, 36f, 28, Muted, TextAnchor.MiddleLeft);
            }

            List<PlayerSeasonLine> lines = _season.PlayoffStats.All.Where(l => l.TeamId == champ && l.Games > 0).ToList();
            LeaderCell[][] stages = Enumerable.Range(0, rounds).Select(k => LeadersUpTo(lines, k + 1)).ToArray();

            CanvasGroup cards = Layer(body, "LeaderCards");
            var boxes = new Image[Leaders.Length];
            var values = new Text[Leaders.Length];
            var names = new Text[Leaders.Length];
            var changed = new GameObject[Leaders.Length];
            var boxGroups = new CanvasGroup[Leaders.Length];
            for (int i = 0; i < Leaders.Length; i++)
            {
                boxGroups[i] = Layer(cards.transform, $"Leader {i}", BoxX + i * BoxStep, BoxY, BoxW, 320f);
                Transform b = boxGroups[i].transform;
                boxes[i] = Ui.Rect(b, "Bg", 0f, 0f, BoxW, 320f, CardBg, 20);
                Ui.Border(boxes[i], CardLine, 2f);
                Ui.Label(b, "Key", Leaders[i], 20f, 20f, 200f, 34f, 28, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
                values[i] = Ui.Label(b, "Value", "-", 0f, 84f, BoxW, 110f, 92, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold, Ui.Num);
                names[i] = OneLine(b, "Name", "-", 10f, 212f, BoxW - 20f, 50f, 40, 20, Color.white);
                names[i].alignment = TextAnchor.MiddleCenter;
                Image tag = Ui.Rect(b, "Changed", 196f, 14f, 104f, 38f, Cream, 19);
                Ui.Label(tag.transform, "Text", "바뀜", 0f, 0f, 104f, 38f, 22, OnGold, TextAnchor.MiddleCenter, FontStyle.Bold);
                changed[i] = tag.gameObject;
                changed[i].SetActive(false);
            }

            AwardVote win = award.Winner;
            int mvpId = win.Player.Id;
            LeaderCell[] last = rounds > 0 ? stages[rounds - 1] : new LeaderCell[0];
            List<string> led = Leaders.Where((_, i) => i < last.Length && last[i].Player?.Id == mvpId).ToList();
            CanvasGroup strip = Layer(body, "MvpStrip", BoxX, 840f, StripW, 200f);
            Image sb = Ui.Rect(strip.transform, "Bg", 0f, 0f, StripW, 200f, CardBg, 20);
            Ui.Border(sb, Gold, 6f);
            Ui.Label(strip.transform, "Award", SeasonAwards.Name(AwardKind.PlayoffMvp), 40f, 22f, 600f, 44f, 34, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Mark(strip.transform, "Mark", team, 40f, 78f, 100f);
            OneLine(strip.transform, "Name", win.Player.KoreanName, 170f, 76f, 570f, 100f, 84, 40, Cream);
            PlayerSeasonLine wl = win.Line;
            Ui.Label(strip.transform, "Line", $"{PerGame(wl.Points, wl.Games)}점 · {PerGame(wl.Reb, wl.Games)}리바 · {PerGame(wl.Ast, wl.Games)}어시",
                760f, 64f, StripW - 790f, 62f, 50, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            string why = "종합 활약 1위" + (led.Count > 0 ? " · " + string.Join(" · ", led) : "");
            Ui.Label(strip.transform, "Why", why, 760f, 132f, StripW - 790f, 40f, 30, Muted, TextAnchor.MiddleLeft);

            int shownStage = -2;
            _showAnim = t =>
            {
                Alpha(intro, At(t, 1.4f - Ramp, 1f, 1.4f, 0f));
                for (int k = 0; k < rounds; k++)
                {
                    Alpha(roundGroups[k], At(t, at[k] - Ramp, 0f, at[k], 1f));
                    Place(roundBoxes[k], BoxX + k * (rw + 34f), 250f - 30f * (1f - Smooth(t, at[k] - Ramp, at[k])));
                    float next = k + 1 < rounds ? at[k + 1] : _slideAt + 0.3f;
                    Alpha(labels[k], At(t, at[k] - Ramp, 0f, at[k], 1f, next - Ramp, 1f, next, 0f));
                }
                Alpha(cards, rounds == 0 ? 0f : At(t, at[0] - Ramp, 0f, at[0], 1f));
                int stage = -1;
                for (int k = 0; k < rounds; k++)
                {
                    if (t >= at[k]) stage = k;
                }
                bool final = t >= mvpAt;
                int key = final ? rounds : stage;
                if (key != shownStage && stage >= 0)
                {
                    shownStage = key;
                    for (int i = 0; i < Leaders.Length; i++)
                    {
                        LeaderCell c = stages[stage][i];
                        values[i].text = c.Value;
                        names[i].text = c.Player?.KoreanName ?? "-";
                        bool moved = !final && stage > 0 && stages[stage - 1][i].Player?.Id != c.Player?.Id;
                        bool gold = final && c.Player?.Id == mvpId;
                        changed[i].SetActive(moved);
                        Outline o = boxes[i].GetComponent<Outline>();
                        o.effectColor = gold ? Gold : moved ? Cream : CardLine;
                        o.effectDistance = gold ? new Vector2(7f, -7f) : moved ? new Vector2(4f, -4f) : new Vector2(2f, -2f);
                        names[i].color = gold ? Cream : Color.white;
                    }
                }
                for (int i = 0; i < Leaders.Length; i++)
                {
                    bool gold = i < last.Length && last[i].Player?.Id == mvpId;
                    boxGroups[i].alpha = final && !gold ? 0.35f : 1f;
                }
                Alpha(strip, At(t, mvpAt, 0f, mvpAt + 0.3f, 1f));
                Place((RectTransform)strip.transform, BoxX, 840f + 60f * (1f - Smooth(t, mvpAt, mvpAt + 0.3f)));
            };
        }

        // 라운드 칸: 라운드 이름 · 상대 마크 · "vs 상대" · 시리즈 승패 (파이널은 금색 테두리)
        private void RoundBox(Transform g, ChampionRound r, float w)
        {
            Image box = Ui.Rect(g, "Bg", 0f, 0f, w, 190f, new Color(20 / 255f, 16 / 255f, 12 / 255f, 0.8f), 18);
            Ui.Border(box, r.Final ? Gold : new Color(1f, 1f, 1f, 0.25f), 3f);
            TeamIdentity opp = _season.League.Teams[r.OpponentId].Identity;
            Ui.Label(g, "Name", r.Name, 22f, 14f, w - 44f, 36f, 28, r.Final ? Gold : Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            Kit.Mark(g, "Opp", opp, 22f, 66f, 100f);
            OneLine(g, "Vs", "vs " + ChampionPath.ShortName(opp), 136f, 66f, w - 150f, 40f, 30, 18, Color.white);
            Ui.Label(g, "Series", $"{r.Wins}-{r.Losses}", 136f, 104f, w - 150f, 80f, 70, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
        }

        // 1라운드부터 round까지 우승 팀 안 다섯 부문 1위 (경기당). 그 사이 팀 경기의 절반 이상 뛴 선수만
        private static LeaderCell[] LeadersUpTo(List<PlayerSeasonLine> lines, int round)
        {
            var sums = lines.Select(l => (l.Player, r: l.UpToRound(round))).Where(x => x.r.Games > 0).ToList();
            int most = sums.Count == 0 ? 0 : sums.Max(x => x.r.Games);
            var ok = sums.Where(x => x.r.Games * 2 >= most).ToList();
            var cells = new LeaderCell[Leaders.Length];
            for (int i = 0; i < Leaders.Length; i++)
            {
                int k = i;
                var best = ok.OrderByDescending(x => Stat(x.r, k) * 1000L / x.r.Games).ThenByDescending(x => Stat(x.r, k)).ThenBy(x => x.Player.Id).FirstOrDefault();
                cells[i] = best.Player == null ? new LeaderCell() : new LeaderCell { Player = best.Player, Value = LeaderText(best.r, k) };
            }
            return cells;
        }

        private static int Stat(RoundTotals r, int k) => k switch
        {
            0 => r.TimeDs,
            1 => r.Reb,
            2 => r.Ast,
            3 => r.Stl,
            _ => r.Points,
        };

        private static string LeaderText(RoundTotals r, int k) => k switch
        {
            0 => $"{r.TimeDs * 10 / 600 / r.Games / 10f:0.0}분",
            4 => $"{PerGame(r.Points, r.Games)}점",
            _ => $"{PerGame(Stat(r, k), r.Games)}개",
        };
    }
}
