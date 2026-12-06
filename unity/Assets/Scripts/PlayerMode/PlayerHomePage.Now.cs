using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 내 선수 홈 첫째 줄 "지금 할 일": 다음 경기(진한 칸 + 팀명 줄 두 팀 색 띠) · 추천 · 최근 경기
    public sealed partial class PlayerHomePage
    {
        private const float NextPad = 20f;
        private const float TodoRowH = 46f;
        private const float InjuryBandH = 46f;
        private const float MatchHeadH = 46f;      // 제목 줄
        private const float MatchBandH = 168f;     // 팀명 줄 색 띠 (판 35: 홈/원정 전적 한 줄을 더해 150 → 168, 확정 시안 P61Cards A안)
        private const float NextTileH = 57f;       // 내 역할 · 평균 출전 · 컨디션 칸 (띠가 늘어난 만큼 75 → 57로 줄여 카드 높이를 지킨다)
        private const float HomeAwayLineH = 22f;   // 팀 띠 안 "홈 17승 3패 .850 [강세 +3%]" 줄
        private const float MatchSeam = 36f;       // 가운데 사선이 위아래로 벌어지는 폭 (점수판 머리띠와 같은 기울기, 방향은 반대)
        private const float MatchTeamW = 250f;     // 마크 · 이름 · 전적이 놓이는 바깥쪽 폭
        public const int MatchBandRadius = 12;     // 팀 띠 모서리 (확정 시안 P54Home*)
        private static readonly Color MatchTextShadow = new Color(0f, 0f, 0f, 0.45f);

        private void NowColumn()
        {
            ColumnHead("NowHead", "지금 할 일", null, Col1X, Col1W);
            float y = NextCard(CardTop);
            y = TodoCard(y + CardGap);
            RecentCard(y + CardGap, Bottom - y - CardGap);
        }

        // ── 다음 경기 ──

        private float NextCard(float y)
        {
            int hurt = InjuryGames();
            bool band = hurt > 0 && !NextGames.Eliminated(P);   // 부상 중: 붉은 띠 + 완치까지 넘기기 (확정 시안 D11S06)
            int pain = hurt > 0 ? 0 : PainGames();
            bool painBand = pain > 0 && !NextGames.Eliminated(P);   // 판 35 통증: 같은 자리에 주황 띠 (경기는 뛴다, 확정 시안 P61Pain ③)
            float h = MatchHeadH + MatchBandH + 12f + NextTileH + 12f + (band || painBand ? InjuryBandH + 12f : 0f) + 81f + 12f + 50f + 18f;
            Image card = Ui.Card(_content, "Next", Col1X, y, Col1W, h, _t, _t.Dark, edge: false);   // 짙은 칸 (팀 색 테마는 먹색). 위쪽 보조 색 줄 없음 (확정 시안 P54Home*)
            Transform c = card.transform;
            NextGameInfo info = NextGames.Of(P);

            float w = Col1W - NextPad * 2f, cy = (MatchHeadH - 26f) / 2f;
            CardHead(c, info.Title, info.Right, NextPad, cy, w, _t.SideTitle, _t.SideText);
            cy = MatchHeadH;
            if (info.Opp != null) Matchup(c, info, cy);
            else Ui.Label(c, "Opp", info.Message, NextPad, cy, w, MatchBandH, 20, _t.SideText, TextAnchor.MiddleCenter, FontStyle.Bold);
            cy += MatchBandH + 12f;
            NextTiles(c, cy, w, hurt, pain);
            cy += NextTileH + 12f;
            if (band)
            {
                InjuryBand(c, cy, w, hurt);
                cy += InjuryBandH + 12f;
            }
            else if (painBand)
            {
                PainBand(c, cy, w, pain);
                cy += InjuryBandH + 12f;
            }
            NextButtons(c, cy, w, band ? hurt : 0);
            return y + h;
        }

        // 붉은 띠: ! · "부상 중 · 6경기 결장 · 복귀 예정 10번째 경기"
        private void InjuryBand(Transform c, float y, float w, int hurt)
        {
            Transform b = Ui.Rect(c, "InjuryBand", NextPad, y, w, InjuryBandH, _t.BadBg, 12).transform;
            Ui.Circle(b, "Mark", 14f, (InjuryBandH - 26f) / 2f, 26f, _t.BadText, "!", 15, Color.white);
            string text = NextGames.InjuryBand(P, hurt);
            Ui.Label(b, "Text", text, 50f, 0f, w - 64f, InjuryBandH, FitSize(text, 16, 12, w - 64f, FontStyle.Bold), _t.BadText, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // 주황 띠: ! · "통증 · 2경기 남음 · 능력치 −5%" · 오른쪽 "결장 없음 · 경기는 그대로 뛴다"
        private void PainBand(Transform c, float y, float w, int pain)
        {
            Color fg = HomeAwayText.PainBandText;
            Transform b = Ui.Rect(c, "PainBand", NextPad, y, w, InjuryBandH, HomeAwayText.PainOnDark, 10).transform;
            Ui.Circle(b, "Mark", 14f, (InjuryBandH - 26f) / 2f, 26f, fg, "!", 17, HomeAwayText.PainOnDark);
            const string sub = "결장 없음 · 경기는 그대로 뜁니다";
            float subW = Kit.TextWidth(sub, 14) + 4f;
            string text = $"통증 · {pain}경기 남음 · 능력치 {HomeAwayText.Minus}{HomeAwayText.PainPct}%";
            float textW = w - 50f - subW - 24f;
            Ui.Label(b, "Text", text, 50f, 0f, textW, InjuryBandH, FitSize(text, 17, 12, textW, FontStyle.Bold), fg, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(b, "Sub", sub, w - 14f - subW, 0f, subW, InjuryBandH, 14, fg, TextAnchor.MiddleRight);
        }

        // 팀명 줄 색 띠 (확정 시안 P54Home* · P56BandAB 2안): 아래 숫자 칸 · 버튼과 왼쪽 오른쪽 끝을 맞춘 둥근 띠 (모서리 12), 높이 150.
        // 왼쪽 반 = 내 팀 (왼쪽 끝 주 색 → 가운데 보조 색), 오른쪽 반 = 상대 팀 (오른쪽 끝 주 색 → 가운데 보조 색).
        // 두 반은 가운데서 "/" 사선으로 맞닿는다 (위가 오른쪽으로 기운다). "@" · "vs" 글자와 사선 줄 장식은 없다.
        // 사선 두 반은 둥근 띠 모양 마스크(MatchBand) 안에 그려 모서리가 둥글게 잘린다
        private void Matchup(Transform c, NextGameInfo info, float y)
        {
            float w = Col1W - NextPad * 2f, mid = w / 2f;
            (Color mineMain, Color mineSecond) = TeamAccents.Pair(P.Team?.Identity, _t);
            (Color oppMain, Color oppSecond) = TeamAccents.Pair(info.Opp.Identity, _t);
            Image band = Ui.Rect(c, "MatchBand", NextPad, y, w, MatchBandH, Color.white, MatchBandRadius);
            band.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            SeamGraphic.Add(band.transform, "MatchMine", 0f, 0f, w, MatchBandH, mineMain, mineSecond, mid + MatchSeam, mid - MatchSeam, false);
            SeamGraphic.Add(band.transform, "MatchTheirs", 0f, 0f, w, MatchBandH, oppMain, oppSecond, mid + MatchSeam, mid - MatchSeam, true);
            TeamColumn(c, "Mine", P.Team, NextPad, y, MatchTeamW, info.Home);
            TeamColumn(c, "Their", info.Opp, NextPad + w - MatchTeamW, y, MatchTeamW, !info.Home);
        }

        // 각 반 바깥쪽 250 안에 가운데 정렬: 흰 원 마크 64, 도시 이름 22 굵게, 전적 14, 오늘 해당하는 홈/원정 전적 한 줄. 흰 글자 + 옅은 그림자
        private void TeamColumn(Transform c, string name, Team team, float x, float y, float w, bool atHome)
        {
            if (team == null) return;
            const float mark = 64f, nameH = 30f, recordH = 20f, gap = 4f;
            float top = y + (MatchBandH - mark - gap - nameH - gap - recordH - gap - HomeAwayLineH) / 2f;
            Kit.Mark(c, name + " Mark", team.Identity, x + (w - mark) / 2f, top, mark);
            string label = ShortName(team.Identity);
            Text title = Ui.Label(c, name + " Name", label, x, top + mark + gap, w, nameH, FitSize(label, 22, 15, w, FontStyle.Bold), Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Kit.Drop(title, MatchTextShadow, 1f);
            Text record = Ui.Label(c, name + " Record", RecordLine(team), x, top + mark + gap + nameH + gap, w, recordH, 14, new Color(1f, 1f, 1f, 0.92f), TextAnchor.MiddleCenter);
            Kit.Drop(record, MatchTextShadow, 1f);
            HomeAwayLine(c, name, team, x, top + mark + gap + nameH + gap + recordH + gap, w, atHome);
        }

        // "홈 17승 3패 .850" (승률은 숫자 글꼴 16) + 효과가 있으면 꼬리표 "강세 +3%" / "약세 −3%" (확정 시안 P61Cards A안).
        // 강세는 정규 시즌 순위표 전적으로 판정하므로 플레이오프에서도 정규 시즌 전적을 적는다
        private void HomeAwayLine(Transform c, string name, Team team, float x, float y, float w, bool atHome)
        {
            TeamRecord r = P.Season.Standings.Of(team.Id);
            string rec = atHome ? $"홈 {r.HomeWins}승 {r.HomeLosses}패" : $"원정 {r.AwayWins}승 {r.AwayLosses}패";
            string pct = HomeAwayText.Pct(atHome ? HomeAwayForm.HomePermille(r) : HomeAwayForm.AwayPermille(r));
            HomeAwayStrength s = P.Season.StrengthOf(team.Id);
            string tag = HomeAwayText.ShortTag(s, atHome);
            const int recSize = 13, pctSize = 16, tagSize = 13;
            const float gap = 6f;
            float recW = Kit.TextWidth(rec, recSize) + 2f, pctW = Kit.TextWidth(pct, pctSize, FontStyle.Bold, Ui.Num) + 2f;
            float tagW = tag == null ? 0f : Kit.TextWidth(tag, tagSize, FontStyle.Bold) + 14f;
            float total = recW + gap + pctW + (tag == null ? 0f : gap + tagW);
            float lx = x + (w - total) / 2f;
            Text recLabel = Ui.Label(c, name + " HomeAway", rec, lx, y, recW, HomeAwayLineH, recSize, new Color(1f, 1f, 1f, 0.92f), TextAnchor.MiddleLeft);
            Kit.Drop(recLabel, MatchTextShadow, 1f);
            lx += recW + gap;
            Text pctLabel = Ui.Label(c, name + " HomeAwayPct", pct, lx, y, pctW, HomeAwayLineH, pctSize, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Kit.Drop(pctLabel, MatchTextShadow, 1f);
            if (tag == null) return;
            lx += pctW + gap;
            Image box = Ui.Rect(c, name + " HomeAwayTag", lx, y, tagW, HomeAwayLineH, HomeAwayText.EffectTagFill, 6);
            box.raycastTarget = false;
            bool up = HomeAwayText.DeltaPct(s, atHome) > 0;
            Ui.Label(box.transform, "Text", tag, 0f, 0f, tagW, HomeAwayLineH, tagSize, up ? HomeAwayText.UpOnDark : HomeAwayText.DownOnDark, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        // 내 역할 · 평균 출전 · 컨디션 (부상 중이면 결장 경기, 통증이면 "몸 상태 / 통증 · N경기")
        private void NextTiles(Transform c, float y, float w, int hurt, int pain)
        {
            const int size = 26;
            float tw = (w - 16f) / 3f;
            // 다음 경기에 제 포지션이 아닌 자리로 선발이면 "주전 · SF" + "원래 PF" (2026-11-18 사용자)
            Position? slot = TodaySlot();
            bool moved = slot.HasValue && P.Me != null && slot.Value != P.Me.Primary;
            string role = Role(P.Me == null ? null : P.MySeasonLine);
            Kit.Tile(c, "Role", moved ? $"내 역할 · 원래 {P.Me.Primary}" : "내 역할", moved ? $"{role} · {slot.Value}" : role, NextPad, y, tw, NextTileH, _t, size, true);
            Kit.Tile(c, "Minutes", "평균 출전", $"{MinutesPerGame():0.0}분", NextPad + tw + 8f, y, tw, NextTileH, _t, size, true);
            float x3 = NextPad + (tw + 8f) * 2f;
            if (hurt > 0)
            {
                bool seasonOut = P.Team != null && Labels.SeasonOut(hurt, Labels.GamesLeft(P.Season, P.Team.Id));
                Kit.Tile(c, "Injury", "부상", seasonOut ? "시즌 아웃" : $"{hurt}경기 결장", x3, y, tw, NextTileH, _t, size, true, _t.Bad);
                return;
            }
            if (pain > 0)
            {
                Kit.Tile(c, "Pain", "몸 상태", $"통증 · {pain}경기", x3, y, tw, NextTileH, _t, size, true, HomeAwayText.PainOnDark);
                return;
            }
            Kit.Tile(c, "Condition", "컨디션", $"{P.Season.ConditionOf(P.MyId) / 100}%", x3, y, tw, NextTileH, _t, size, true);
        }

        // 진행 버튼(보조 강조색) + 아래 하루 진행. 부상 중(hurt > 0)이면 진행 버튼 자리에 완치까지 넘기기
        private void NextButtons(Transform c, float y, float w, int hurt)
        {
            float by = y + 81f + 12f;
            if (hurt > 0)
            {
                BigButton(c, "SkipInjury", "완치까지 넘기기 ▶▶", y, w, _shell.PlayerSkipInjury);
                LineButton(c, "SimDay", "하루 진행", NextPad, by, w, _shell.PlayerSimulateDay);
                return;
            }
            if (P.IsFinished)
            {
                BigButton(c, "FinishSeason", "시즌 마무리 · 오프시즌 진행 ▶", y, w, P.CanFinishSeason ? (UnityAction)_shell.PlayerFinishSeason : null);
                return;
            }
            if (P.AtWinterCamp) BigButton(c, "WinterCamp", $"겨울 훈련 캠프 · {P.CampDaysLeft}일 ▶", y, w, () => _shell.Navigate(Page.WinterCamp));
            else
            {
                bool done = NextGames.Eliminated(P);   // 탈락: 남은 플레이오프를 한 번에 진행
                BigButton(c, "NextGame", done ? "시즌 끝까지 진행 ▶" : "다음 경기 진행 ▶", y, w, () => _shell.PlayerPlayNextGame());
            }
            LineButton(c, "SimDay", "하루 진행", NextPad, by, w, _shell.PlayerSimulateDay);
        }

        private void BigButton(Transform c, string name, string label, float y, float w, UnityAction onClick)
        {
            Button b = Ui.Button(c, name, label, NextPad, y, w, 76f, _t.Me, _t.MeOn, 12, onClick, fontSize: 26);
            Kit.Drop(b.targetGraphic, new Color(0f, 0f, 0f, 0.35f), 5f);
        }

        // 짙은 칸 위 테두리 버튼 (팀 색 테마는 흰 테두리 + 흰 글자)
        private void LineButton(Transform c, string name, string label, float x, float y, float w, UnityAction onClick) =>
            Kit.OnDark(c, name, label, x, y, w, 50f, _t, onClick);

        // ── 추천: 집 안내 · 노화 관리 · 무료 스킬 칸 · 새 리그 소식 ──

        private float TodoCard(float y)
        {
            var rows = new List<System.Action<Transform, float, float>>();
            string starter = P.StarterHint;
            if (starter != null) rows.Add((c, ry, w) => TodoRow(c, "StarterHint", starter, "내 집 ▶", ry, w, () => _shell.Navigate(Page.MyHouse)));
            if (P.RehabOpen) rows.Add((c, ry, w) => TodoRow(c, "Rehab", P.RehabTaken ? $"부상 재활 받는 중 · 결장 {P.MyInjuryGames}경기 남음" : $"부상 재활 · 결장 {P.MyInjuryGames}경기를 줄일 수 있습니다",
                "부상 재활 ▶", ry, w, () => _shell.Navigate(Page.Rehab)));   // 2026-11-19 사용자: 돈 쓸 곳 (다쳤을 때만)
            if (P.AgingCareOpen) rows.Add(AgingRow);
            int free = P.FreeSkillPicks;
            if (free > 0) rows.Add((c, ry, w) => TodoRow(c, "FreeSkills", $"스킬 칸 {free}개를 무료로 고를 수 있습니다", "내 스킬 ▶", ry, w, () => _shell.Navigate(Page.MySkills)));
            rows.Add(NewsRow);

            float h = 14f + 34f + rows.Count * TodoRowH + 8f;
            Transform card = Ui.Card(_content, "Todo", Col1X, y, Col1W, h, _t).transform;
            Ui.Label(card, "Head", "추천", 20f, 14f, 200f, 26f, 18, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            for (int i = 0; i < rows.Count; i++) rows[i](card, 48f + i * TodoRowH, Col1W - 40f);
            return y + h;
        }

        // 한 줄: 위 구분선, 점, 글, 오른쪽 굵은 이동 글자. 줄 전체가 버튼
        private Transform TodoRow(Transform c, string name, string text, string go, float y, float w, UnityAction onClick, bool on = true)
        {
            Kit.Divider(c, name + " Line", 20f, y, w, _t);
            Transform row = onClick == null ? Ui.Box(c, name, 20f, y, w, TodoRowH) : Ui.Button(c, name, "", 20f, y, w, TodoRowH, Clear, _t.Text, 6, onClick).transform;
            Ui.Circle(row, "Dot", 0f, (TodoRowH - 10f) / 2f, 10f, on ? _t.Marker : _t.Line2, "", 1);
            float goW = string.IsNullOrEmpty(go) ? 0f : Kit.TextWidth(go, 16, FontStyle.Bold) + 4f;
            Ui.Label(row, "Text", text, 20f, 0f, w - 30f - goW, TodoRowH, FitSize(text, 16, 12, w - 30f - goW), on ? _t.Text : _t.Sub, TextAnchor.MiddleLeft);
            if (goW > 0f) Ui.Label(row, "Go", go, w - goW, 0f, goW, TodoRowH, 16, _t.AccentText, TextAnchor.MiddleRight, FontStyle.Bold);
            return row;
        }

        // 노화 관리: 시즌이 끝날 때까지. 샀으면 적용 중인 아이템을 보여 준다
        private void AgingRow(Transform c, float y, float w)
        {
            AgingCareTier active = P.ActiveAgingCare;
            string text = active == AgingCareTier.None
                ? $"노화 관리 · 시즌 끝까지 효과 · {Labels.Money(P.AgingCarePrice(AgingCareTier.Recovery))}부터"
                : $"노화 관리 중 · {AgingCare.Name(active)} (다음 오프시즌 하락 ×{AgingCare.DeclinePct(active)}%)";
            TodoRow(c, "AgingCare", text, "노화 관리 ▶", y, w, () => AgingCarePage.Open(_shell, Page.PlayerHome));
        }

        // 아직 안 본 리그 소식: 그중 가장 큰 소식 한 줄. 누르면 리그 소식으로
        private void NewsRow(Transform c, float y, float w)
        {
            IReadOnlyList<LeagueNewsItem> unseen = P.UnseenNews;
            if (unseen.Count == 0)
            {
                TodoRow(c, "NoNews", "새 리그 소식 0건", "", y, w, null, false);
                return;
            }
            LeagueNewsItem top = unseen.OrderByDescending(n => n.Big).ThenByDescending(n => n.TopOvr).ThenByDescending(n => n.Day).First();
            Transform row = TodoRow(c, "NewsStrip", "", "소식 보기 ▶", y, w, () => _shell.Navigate(Page.LeagueNews));
            float x = 20f;
            x += Kit.Tag(row, "Count", $"새 소식 {unseen.Count}", x, 11f, _t.Me, _t.MeOn) + 6f;
            bool trade = top.Kind == NewsKind.Trade;
            x += Kit.Tag(row, "Kind", NewsText.Kind(top.Kind), x, 11f, trade ? _t.Accent : _t.GoodBg, trade ? _t.OnAccent : _t.GoodText) + 8f;
            float goW = Kit.TextWidth("소식 보기 ▶", 16, FontStyle.Bold) + 12f;
            string title = NewsText.Title(P.League, top);
            Ui.Label(row, "Headline", title, x, 0f, w - x - goW, TodoRowH, FitSize(title, 16, 12, w - x - goW, FontStyle.Bold), _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
        }

        // ── 최근 경기 ──

        private void RecentCard(float y, float h)
        {
            Transform c = Ui.Card(_content, "Games", Col1X, y, Col1W, h, _t).transform;
            float w = Col1W - 40f;
            CardHead(c, "최근 경기", "최근 것이 위", 20f, 14f, w, _t.Text, _t.Sub);
            IReadOnlyList<GameResult> recent = P.RecentGames;
            if (recent.Count == 0)
            {
                Ui.Label(c, "NoRecent", "아직 이번 세션에 치른 경기가 없습니다", 20f, 52f, w, 24f, 15, _t.Sub);
                return;
            }
            // 플레이오프 경기가 있으면 줄마다 "1라운드 2차전"을 상대 밑에 적으므로 줄을 높인다
            float rowH = recent.Any(r => PlayoffGameName(r) != null) ? 62f : 50f;
            RectTransform list = Kit.Scroll(c, "RecentList", 20f, 48f, w, h - 48f - 8f, recent.Count * rowH, _t);
            for (int i = 0; i < recent.Count; i++) RecentRow(list, recent[i], i * rowH, list.sizeDelta.x);
        }

        // 플레이오프 경기 이름 ("플레이오프 1라운드 2차전", "컨퍼런스 결승 3차전"). 정규 시즌 경기면 null
        private string PlayoffGameName(GameResult r)
        {
            foreach (PlayoffGame g in P.Season.PlayoffGames)
            {
                if (g.HomeId != r.Home.Team.Id || g.AwayId != r.Away.Team.Id || g.HomeScore != r.HomeScore || g.AwayScore != r.AwayScore) continue;
                if (g.Round == 0) return $"플레이인 {Labels.PlayInName((PlayInKind)g.GameNumber)}";
                return NextGames.GameName(P.Season.Playoffs, g.Round - 1, g.GameNumber);   // Round는 1부터
            }
            return null;
        }

        // 한 줄: 승패 · 상대 · 점수 · 내 기록 · +/−
        private void RecentRow(Transform c, GameResult r, float y, float w)
        {
            Kit.Divider(c, $"RecentDivider {y}", 0f, y, w, _t);
            int team = r.Home.Lines.Any(l => l.Player.Id == P.MyId) ? r.Home.Team.Id : r.Away.Lines.Any(l => l.Player.Id == P.MyId) ? r.Away.Team.Id : P.TeamId;
            bool home = r.Home.Team.Id == team;
            bool won = home ? r.HomeScore > r.AwayScore : r.AwayScore > r.HomeScore;
            const float mid = 25f;   // 줄 위쪽 50의 가운데
            Ui.Circle(c, $"WL {y}", 0f, y + mid - 15f, 30f, won ? _t.Good : _t.Bad, won ? "승" : "패", 14);
            TeamBox opp = home ? r.Away : r.Home;
            Ui.Label(c, $"RecentOpp {y}", $"{(home ? "vs" : "@")} {opp.Team.Identity.Abbr}", 42f, y, 78f, 50f, 16, _t.Text, TextAnchor.MiddleLeft);
            string game = PlayoffGameName(r);
            if (game != null) Ui.Label(c, $"RecentGame {y}", game, 42f, y + 42f, 260f, 18f, 12, _t.Sub, TextAnchor.UpperLeft);
            int us = home ? r.HomeScore : r.AwayScore, them = home ? r.AwayScore : r.HomeScore;
            Ui.Label(c, $"RecentScore {y}", $"{us}-{them}", 128f, y, 100f, 50f, 19, _t.Text, TextAnchor.MiddleLeft, FontStyle.Bold);
            PlayerLine me = (home ? r.Home : r.Away).Lines.FirstOrDefault(l => l.Player.Id == P.MyId);
            string line = me == null || !me.Played ? "결장" : $"{me.Points}점 · 3점 {me.Tpm}/{me.Tpa} · {me.TimeDs / 600}분";
            Ui.Label(c, $"RecentLine {y}", line, 236f, y, w - 236f - 52f, 50f, 16, _t.Sub, TextAnchor.MiddleLeft);
            string pm = me == null || !me.Played ? "" : me.PlusMinus > 0 ? $"+{me.PlusMinus}" : me.PlusMinus < 0 ? $"−{-me.PlusMinus}" : "0";
            Ui.Label(c, $"RecentPm {y}", pm, w - 44f, y, 44f, 50f, 16, _t.Text, TextAnchor.MiddleRight, FontStyle.Bold);
        }
    }
}
