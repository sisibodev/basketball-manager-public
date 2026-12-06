using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 은퇴식 시즌 필름의 트로피 (작업 78, 확정 B안 + 코덱스 트로피 그림 2026-11-21):
    // 시즌 카드에는 받은 상마다 이름 없는 작은 동그라미(먹색 34, 안에 트로피 그림 26), 일곱 개 이상이면 다섯 개 + "+N".
    // 가운데 온 시즌의 상은 필름 아래 선반에 크게 (트로피 그림 56 + 상 이름). 그림은 Resources/Trophies/<그림 이름>.png
    public sealed partial class RetirementCeremony
    {
        public const int TrophiesPerRow = 6;
        public const string ChampionArt = "champion";
        private const float MiniSize = 34f, MiniArt = 26f, MiniY = 272f, MiniX = 22f, ChampionRing = 2f;
        private const float ShelfY = 898f, ShelfH = 72f, ShelfArt = 56f, ShelfGap = 10f, ShelfMaxW = 1840f, ShelfEdgeAlpha = 0.45f;
        private const int ShelfFont = 22, ShelfHeadFont = 18;
        private static readonly Color TrophyPlate = Rgb(0x1A, 0x12, 0x0D), TrophyPale = Rgb(0xFF, 0xE0, 0x8A);
        private static readonly Color ShelfHead = new Color(1f, 1f, 1f, 0.85f), SkipPillFill = new Color(10f / 255f, 12f / 255f, 22f / 255f, 0.94f);
        private static readonly Dictionary<string, Sprite> TrophySprites = new Dictionary<string, Sprite>();

        // 상 이름 (Data.Awards의 "시즌 N 상 이름") → 그림 · 선반에 적는 이름. 보이는 순서: 우승 다음 이 순서
        private static readonly (string award, string art, string name)[] TrophyKinds =
        {
            (SeasonAwards.Name(AwardKind.Mvp), "mvp", "정규 시즌 MVP"),
            (SeasonAwards.Name(AwardKind.PlayoffMvp), "finals_mvp", SeasonAwards.Name(AwardKind.PlayoffMvp)),
            (SeasonAwards.Name(AwardKind.DefensivePlayer), "defense", SeasonAwards.Name(AwardKind.DefensivePlayer)),
            (SeasonAwards.Name(AwardKind.Rookie), "rookie", SeasonAwards.Name(AwardKind.Rookie)),
            (SeasonAwards.Name(AwardKind.SixthMan), "sixth_man", SeasonAwards.Name(AwardKind.SixthMan)),
            (SeasonAwards.Name(AwardKind.MostImproved), "improved", SeasonAwards.Name(AwardKind.MostImproved)),
            (PlayerCareerSession.AllStarMvpLabel, "allstar_mvp", PlayerCareerSession.AllStarMvpLabel),
            (PlayerCareerSession.AllStarLabel, "allstar", PlayerCareerSession.AllStarLabel),
            (SeasonAwards.AllRookieLabel(1), "allrookie", SeasonAwards.AllRookieLabel(1)),
            (SeasonAwards.AllRookieLabel(2), "allrookie", SeasonAwards.AllRookieLabel(2)),
        };

        // 그 시즌에 받은 트로피들 (우승이 맨 앞): 그림 이름 · 선반 이름 · 우승인지. awards는 "시즌 N 상 이름" 글들 (Data.Awards)
        public static IReadOnlyList<(string art, string name, bool champion)> SeasonTrophies(CareerSeasonLine line, IEnumerable<string> awards)
        {
            var list = new List<(string, string, bool)>();
            if (line == null) return list;
            if (line.Champion) list.Add((ChampionArt, "우승", true));
            var won = new HashSet<string>((awards ?? Enumerable.Empty<string>())
                .Select(CareerEvaluation.ParseAward).Where(a => a.season == line.SeasonNumber).Select(a => a.name));
            foreach ((string award, string art, string name) in TrophyKinds)
            {
                if (won.Contains(award)) list.Add((art, name, false));
            }
            return list;
        }

        // 트로피 그림 (Resources/Trophies). 없으면 null (그림 자리는 비워 둔다)
        public static Sprite TrophySprite(string art)
        {
            if (string.IsNullOrEmpty(art)) return null;
            if (TrophySprites.TryGetValue(art, out Sprite s) && s != null) return s;
            s = Resources.Load<Sprite>($"Trophies/{art}");
            if (s == null) Debug.LogWarning($"[RetirementCeremony] trophy art missing: Trophies/{art}");
            TrophySprites[art] = s;
            return s;
        }

        // 카드 아래쪽에 작은 동그라미 한 줄 (여섯 개까지, 일곱 개 이상이면 다섯 개 + "+N")
        private void Trophies(Transform card, CareerSeasonLine l)
        {
            IReadOnlyList<(string art, string name, bool champion)> list = SeasonTrophies(l, _p.Data.Awards);
            if (list.Count == 0) return;
            int shown = list.Count <= TrophiesPerRow ? list.Count : TrophiesPerRow - 1;
            float gap = list.Count >= TrophiesPerRow ? 5f : 6f;   // 여섯 개 이상이면 카드 안쪽 폭에 맞게 사이를 줄인다
            float x = MiniX;
            for (int i = 0; i < shown; i++)
            {
                MiniTrophy(card, $"Trophy {i}", list[i].art, list[i].champion, x);
                x += MiniSize + gap;
            }
            if (shown == list.Count) return;
            Image more = Ui.Circle(card, "TrophyMore", x, MiniY, MiniSize, TrophyPlate, $"+{list.Count - shown}", 16, TrophyPale);
            foreach (Graphic g in more.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
        }

        // 작은 동그라미 하나: 먹색 원 안에 트로피 그림. 우승만 바깥에 금색 테두리
        private static void MiniTrophy(Transform card, string name, string art, bool champion, float x)
        {
            Image circle = Ui.Circle(card, name, x, MiniY, MiniSize, TrophyPlate, "", 1);
            if (champion)
            {
                // 금색 원(지름 + 4)을 맨 뒤에 깔고, 그 위에 먹색 원을 다시 덮는다
                Image ring = Ui.Circle(circle.transform, "TrophyGoldRing", -ChampionRing, -ChampionRing, MiniSize + ChampionRing * 2f, HallGold, "", 1);
                ring.transform.SetAsFirstSibling();
                Ui.Circle(circle.transform, "TrophyGoldRingCover", 0f, 0f, MiniSize, TrophyPlate, "", 1).transform.SetSiblingIndex(1);
            }
            Art(circle.transform, (MiniSize - MiniArt) / 2f, (MiniSize - MiniArt) / 2f, MiniArt, art);
            foreach (Graphic g in circle.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
        }

        private static Image Art(Transform parent, float x, float y, float size, string art)
        {
            Image img = Ui.Rect(parent, "TrophyArt", x, y, size, size, Color.white);
            img.sprite = TrophySprite(art);
            img.preserveAspect = true;
            img.raycastTarget = false;
            if (img.sprite == null) img.color = Color.clear;
            return img;
        }

        // 필름 아래 선반: 상을 받은 시즌마다 한 묶음 (가운데 온 시즌 것만 보인다). 상이 없는 시즌은 묶음도 없어 선반이 빈다
        private List<(int season, CanvasGroup g)> Shelves(Transform b, IReadOnlyList<CareerSeasonLine> seasons, out CanvasGroup all)
        {
            all = CeremonyMotion.Layer(b, "FilmShelf");
            var shelves = new List<(int, CanvasGroup)>();
            for (int s = 0; s < seasons.Count; s++)
            {
                IReadOnlyList<(string art, string name, bool champion)> list = SeasonTrophies(seasons[s], _p.Data.Awards);
                if (list.Count == 0) continue;
                CanvasGroup g = CeremonyMotion.Layer(all.transform, $"Shelf {s}");
                g.alpha = 0f;
                ShelfRow(g.transform, seasons[s].SeasonNumber, list);
                shelves.Add((s, g));
            }
            return shelves;
        }

        // 선반 한 줄: "시즌 N 수상" + 알약들(트로피 그림 56 + 이름), 화면 가운데 정렬. 화면 폭을 넘으면 줄 전체를 줄인다
        private static void ShelfRow(Transform parent, int seasonNumber, IReadOnlyList<(string art, string name, bool champion)> list)
        {
            string head = $"시즌 {seasonNumber} 수상";
            float headW = Kit.TextWidth(head, ShelfHeadFont, FontStyle.Bold) + 4f;
            float[] widths = list.Select(t => 12f + ShelfArt + 10f + Kit.TextWidth(t.name, ShelfFont, FontStyle.Bold) + 4f + 20f).ToArray();
            float total = headW + 6f + widths.Sum() + ShelfGap * list.Count;
            float scale = total > ShelfMaxW ? ShelfMaxW / total : 1f;
            RectTransform row = Ui.Box(parent, "ShelfRow", 0f, 0f, total, ShelfH);
            row.pivot = new Vector2(0.5f, 1f);
            row.anchoredPosition = new Vector2(Ui.Reference.x / 2f, -ShelfY);
            row.localScale = new Vector3(scale, scale, 1f);

            Ui.Label(row, "ShelfHead", head, 0f, 0f, headW, ShelfH, ShelfHeadFont, ShelfHead, TextAnchor.MiddleLeft, FontStyle.Bold);
            float x = headW + 6f + ShelfGap;
            for (int i = 0; i < list.Count; i++)
            {
                ShelfPill(row, i, list[i], x, widths[i]);
                x += widths[i] + ShelfGap;
            }
            foreach (Graphic g in row.GetComponentsInChildren<Graphic>()) g.raycastTarget = false;
        }

        // 알약: 금색 안쪽 테두리(우승 3 불투명, 나머지 2 · 45%) 안에 먹색 바탕, 트로피 그림 + 이름 (우승 금색, 나머지 옅은 금색)
        private static void ShelfPill(Transform row, int i, (string art, string name, bool champion) t, float x, float w)
        {
            const int radius = 14;
            float edge = t.champion ? 3f : 2f;
            Color edgeColor = t.champion ? HallGold : Color.Lerp(TrophyPlate, HallGold, ShelfEdgeAlpha);
            Image pill = Ui.Rect(row, $"ShelfPill {i}", x, 0f, w, ShelfH, edgeColor, radius);
            Ui.Rect(pill.transform, "PillFill", edge, edge, w - edge * 2f, ShelfH - edge * 2f, TrophyPlate, radius - 2);
            Art(pill.transform, 12f, (ShelfH - ShelfArt) / 2f, ShelfArt, t.art);
            const float tx = 12f + ShelfArt + 10f;
            Ui.Label(pill.transform, "PillName", t.name, tx, 0f, w - tx - 16f, ShelfH, ShelfFont, t.champion ? HallGold : TrophyPale,
                TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 가운데 아래 안내 알약 두 개 (시즌 필름): 시즌이 지나가는 중 어두운 알약(y 1004), 최종 성적에 금색 알약(y 968, 아래 그림자)
        private void FilmHintPills(Transform root)
        {
            _skipPill = HintPill(root, "FilmSkipPill", FilmSkipHint, 1004f, 44f, 22, 20, 24f, SkipPillFill, Color.white, 0f);
            _waitPill = HintPill(root, "FilmWaitPill", FilmWaitHint, 968f, 64f, 32, 26, 40f, HallGold, TrophyPlate, 5f);
            _waitPill.alpha = 0f;
        }

        private static CanvasGroup HintPill(Transform root, string name, string text, float y, float h, int radius, int font, float pad,
            Color fill, Color ink, float drop)
        {
            float w = Kit.TextWidth(text, font, FontStyle.Bold) + pad * 2f;
            RectTransform box = Ui.Box(root, name, (Ui.Reference.x - w) / 2f, y, w, h + drop);
            CanvasGroup g = box.gameObject.AddComponent<CanvasGroup>();
            g.blocksRaycasts = false;
            g.interactable = false;
            if (drop > 0f) Ui.Rect(box, "PillShadow", 0f, drop, w, h, new Color(0f, 0f, 0f, 0.3f), radius);
            Ui.Rect(box, "Pill", 0f, 0f, w, h, fill, radius);
            Ui.Label(box, "PillText", text, 0f, 0f, w, h, font, ink, TextAnchor.MiddleCenter, FontStyle.Bold);
            foreach (Graphic gr in box.GetComponentsInChildren<Graphic>()) gr.raycastTarget = false;
            return g;
        }
    }
}
