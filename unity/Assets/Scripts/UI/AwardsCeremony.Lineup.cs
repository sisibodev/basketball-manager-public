using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using UnityEngine;
using UnityEngine.UI;
using static Basketball.Unity.UI.CeremonyMotion;

namespace Basketball.Unity.UI
{
    // 신인상 · 식스맨상 · 기량발전상 · 올해의 수비수 발표 연출 (확정 시안 P58A2 · 움직이는 판 P59A2Playpc, 4초):
    // 팀 마크만 보이는 꺼진 카드가 한 줄 → 빛이 왼쪽부터 한 장씩 가리키면 켜지며 이름 · 팀 · 기록 → "수상자는…" → 빛이 수상자에게 돌아가 멈추고 카드가 한 걸음 커진다
    public sealed partial class AwardsCeremony
    {
        private const float LineupSeconds = 4f;
        private const float CandW = 300f, CandH = 400f, CandGap = 40f, CandY = 400f;
        private static readonly float[] LitAt = { 0.10f, 0.22f, 0.34f, 0.46f, 0.58f };   // × 길이: 빛이 n번째 카드를 가리키는 때
        private const float PauseAt = 0.70f, WinAt = 0.80f, SlideAt = 0.92f;              // "수상자는…" · 수상자 · 창으로
        private const float Ramp = 0.15f;                                                   // 값이 바뀌는 데 걸리는 시간
        private static readonly int[] StageOrder = { 2, 0, 4, 1, 3 };                       // 무대 자리 → 득표 순위 (수상자가 한가운데가 아니게)
        private static readonly Color DarkCard = new Color(0x43 / 255f, 0x30 / 255f, 0x1F / 255f, 0.55f);
        private static readonly Color CardLine = new Color(1f, 1f, 1f, 0.18f);

        // 무대 자리 순서 (득표 순위 번호). 시즌 · 상마다 돌려 세워 수상자가 늘 같은 자리에 오지 않는다
        private int[] Lineup(int count)
        {
            int shift = (_season.League.SeasonNumber + (int)Current.Kind) % StageOrder.Length;
            return Enumerable.Range(0, StageOrder.Length).Select(i => StageOrder[(i + shift) % StageOrder.Length]).Where(r => r < count).ToArray();
        }

        private static float SlotX(int i, int n, float w, float gap) => (Ui.Reference.x - (n * w + (n - 1) * gap)) / 2f + i * (w + gap);

        private void LineupBuild(Transform body, SeasonAward award)
        {
            const float d = LineupSeconds;
            int[] order = Lineup(award.Top.Count);
            int n = order.Length, win = System.Array.IndexOf(order, 0);
            float[] lit = order.Select((_, i) => LitAt[i] * d).ToArray();
            float pause = PauseAt * d, winAt = WinAt * d;
            _slideAt = SlideAt * d;
            _showEnd = d;
            _cheerAt = winAt;

            Text head = Ui.Label(body, "LineupHead", $"{SeasonAwards.Name(award.Kind)} 후보", 0f, 200f, Ui.Reference.x, 74f, 64, Muted, TextAnchor.MiddleCenter, FontStyle.Bold);
            Text pauseText = Ui.Label(body, "LineupPause", "수상자는…", 0f, 200f, Ui.Reference.x, 74f, 64, Gold, TextAnchor.MiddleCenter, FontStyle.Bold);
            BeamGraphic beam = BeamGraphic.Add(body, "Spotlight", 0f, 0f, 420f, Ui.Reference.y, new Color(1f, 0.925f, 0.667f, 0.55f));

            var off = new CanvasGroup[n];
            var on = new CanvasGroup[n];
            for (int i = 0; i < n; i++)
            {
                AwardVote v = award.Top[order[i]];
                float x = SlotX(i, n, CandW, CandGap);
                off[i] = DarkCandidate(body, $"Dark {i}", v, x, CandY);
                on[i] = Candidate(body, $"Lit {i}", award.Kind, v, x, CandY, CandW, CandH, false);
            }
            float wx = SlotX(win, n, CandW, CandGap) - 30f;
            CanvasGroup winner = Candidate(body, "WinnerCard", award.Kind, award.Winner, wx, 330f, 360f, 480f, true);
            RectTransform winRt = (RectTransform)winner.transform;

            float BeamX(int i) => SlotX(i, n, CandW, CandGap) + CandW / 2f - 210f;
            var beamKeys = new System.Collections.Generic.List<float>();
            for (int i = 0; i < n; i++)
            {
                if (i > 0) beamKeys.AddRange(new[] { lit[i] - Ramp, BeamX(i - 1) });
                beamKeys.AddRange(new[] { lit[i], BeamX(i) });
            }
            beamKeys.AddRange(new[] { winAt - 0.2f, BeamX(n - 1), winAt - 0.19f, BeamX(win) });
            float[] beamX = beamKeys.ToArray();

            _showAnim = t =>
            {
                head.color = new Color(Muted.r, Muted.g, Muted.b, At(t, lit[0] - Ramp, 1f, lit[0], 0f));
                pauseText.color = new Color(Gold.r, Gold.g, Gold.b, At(t, pause - Ramp, 0f, pause, 1f, winAt - Ramp, 1f, winAt, 0f));
                beam.rectTransform.anchoredPosition = new Vector2(At(t, beamX), 0f);
                float a = At(t, lit[0] - Ramp, 0f, lit[0], 1f, pause - Ramp, 1f, pause, 0f, winAt - 0.2f, 0f, winAt, 1.2f, _slideAt + 0.15f, 1.2f, _slideAt + 0.3f, 0f);
                beam.color = new Color(beam.color.r, beam.color.g, beam.color.b, 0.55f * Mathf.Min(1f, a));
                for (int i = 0; i < n; i++)
                {
                    float next = i + 1 < n ? lit[i + 1] : pause;
                    float gone = i == win ? winAt : _slideAt + 0.3f;
                    Alpha(off[i], 0.5f * At(t, lit[i] - Ramp, 1f, lit[i], 0f));
                    Alpha(on[i], At(t, lit[i] - Ramp, 0f, lit[i], 1f, next - Ramp, 1f, next, 0.3f, gone - Ramp, 0.3f, gone, 0f));
                }
                Alpha(winner, At(t, winAt - Ramp, 0f, winAt, 1f, _slideAt + 0.15f, 1f, _slideAt + 0.3f, 0f));
                float s = At(t, winAt - Ramp, 0.82f, winAt, 1f);
                winRt.localScale = new Vector3(s, s, 1f);
            };
        }

        // 꺼진 카드: 반투명 바탕 + 점선 테두리 + 가운데 팀 마크만
        private CanvasGroup DarkCandidate(Transform parent, string name, AwardVote v, float x, float y)
        {
            CanvasGroup g = Layer(parent, name, x, y, CandW, CandH);
            Ui.Rect(g.transform, "Bg", 0f, 0f, CandW, CandH, DarkCard, 22);
            Basketball.Unity.PlayerMode.DashedFrameGraphic.Add(g.transform, "Dash", 0f, 0f, CandW, CandH, CardLine, 2f);
            Kit.Mark(g.transform, "Mark", _season.League.Teams[v.Line.TeamId].Identity, (CandW - 150f) / 2f, (CandH - 150f) / 2f, 150f);
            return g;
        }

        // 켜진 후보 카드 (시안 pcard): 팀 마크 · 이름 · 팀 · 기록 한 줄, 내 선수는 "나". 수상 카드는 금색 테두리 + 빛 번짐
        private CanvasGroup Candidate(Transform parent, string name, AwardKind kind, AwardVote v, float x, float y, float w, float h, bool win)
        {
            RectTransform holder = Pivoted(parent, name, x, y, w, h, 0.5f, 0.5f);
            var g = holder.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            Image bg = Ui.Rect(holder, "Bg", 0f, 0f, w, h, CardBg, 22);
            Ui.Border(bg, win ? Gold : CardLine, win ? 7f : 2f);
            if (win)
            {
                Outline glow = bg.gameObject.AddComponent<Outline>();
                glow.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.6f);
                glow.effectDistance = new Vector2(10f, -10f);
            }
            TeamIdentity team = _season.League.Teams[v.Line.TeamId].Identity;
            float ms = Mathf.Round(w * 0.42f);
            Kit.Mark(holder, "Mark", team, (w - ms) / 2f, Mathf.Round(h * 0.08f), ms);
            if (v.Player.Id == _myId) Kit.Tag(holder, "Me", "나", w - 86f, 14f, Gold, CardBg, 24, 40f);
            OneLine(holder, "Name", v.Player.KoreanName, 7f, h * 0.50f, w - 14f, w * 0.15f, Mathf.RoundToInt(w * 0.12f), 18, win ? Pale : Color.white)
                .alignment = TextAnchor.MiddleCenter;
            Ui.Label(holder, "Team", ChampionPath.ShortName(team), 7f, h * 0.66f, w - 14f, w * 0.11f, Mathf.RoundToInt(w * 0.08f), Muted, TextAnchor.MiddleCenter);
            Ui.Label(holder, "Line", VoteLine(kind, v), 7f, h * 0.79f, w - 14f, w * 0.12f, Mathf.RoundToInt(w * 0.075f), Color.white, TextAnchor.MiddleCenter);
            return g;
        }

        // (x, y, w, h) 자리에 놓되 크기를 바꾸는 기준점을 (px, py)에 둔 상자 (px · py는 0~1, 왼쪽 위가 0, 0)
        private static RectTransform Pivoted(Transform parent, string name, float x, float y, float w, float h, float px, float py)
        {
            RectTransform rt = Ui.Box(parent, name, x, y, w, h);
            rt.pivot = new Vector2(px, 1f - py);
            rt.anchoredPosition = new Vector2(x + px * w, -(y + py * h));
            return rt;
        }
    }
}
