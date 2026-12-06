using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Core;
using Basketball.Sim.Model;
using Basketball.Sim.Seasons;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.UI
{
    // 올루키 팀 (작업 목록 68 · 시안 P68StepFirst · P68StepSecond · P68StepNone · P68SummaryA):
    //   단계: 왼쪽 수상 카드 + 오른쪽 투표 대신 화면 폭 카드 한 장 (1군 큰 카드 5장 · 2군 작은 카드 5장, 오른쪽 위 내 선수 상태). 발표 연출 없이 바로 올라온다
    //   모아 보기 A안: MVP 큰 칸 440 · 작은 칸 2 × 2 (폭 402) · 오른쪽 올루키 열 462
    public sealed partial class AwardsCeremony
    {
        private static readonly Color MineCell = Rgb(0x6B, 0x4A, 0x1C);
        private static readonly Color MineGlow = new Color(0xF2 / 255f, 0xC1 / 255f, 0x4E / 255f, 0.22f), MineRow = new Color(0xF2 / 255f, 0xC1 / 255f, 0x4E / 255f, 0.2f);
        private const float RookieCardW = 1760f, RookieCardH = 700f, RookiePad = 32f, RookieGap = 16f;
        private const float SummaryHeroW = 440f, SummarySmallW = 402f, SummaryRookieX = 1378f, SummaryRookieW = 462f;

        // ── 시상식 단계 ──

        private void AllRookieCard(SeasonAward award)
        {
            Image card = Ui.Rect(transform, "AllRookieCard", CardX, CardY, RookieCardW, RookieCardH, CardBg, 20);
            Ui.Border(card, new Color(1f, 1f, 1f, 0.1f));
            _card = card.rectTransform;
            _cardGroup = card.gameObject.AddComponent<CanvasGroup>();
            Transform c = card.transform;
            Ui.Label(c, "Eyebrow", "ALL-ROOKIE TEAM", RookiePad, 26f, 600f, 24f, 19, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(c, "Name", SeasonAwards.Name(AwardKind.AllRookie), RookiePad, 50f, 600f, 60f, 48, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            MyRookieStatus(c, award);

            float iw = RookieCardW - RookiePad * 2f, cw = (iw - RookieGap * 4f) / 5f;
            if (award.Top.Count == 0) Ui.Label(c, "Nobody", "올해는 자격을 채운 신인이 없습니다", RookiePad, 180f, iw, 40f, 28, Muted);
            for (int team = 1; team <= 2; team++)
            {
                IReadOnlyList<AwardVote> five = SeasonAwards.AllRookieTeam(award, team);
                if (five.Count == 0) continue;
                bool first = team == 1;
                TeamHead(c, first ? "1군" : "2군", first ? "FIRST TEAM" : "SECOND TEAM", first ? 128f : 418f);
                for (int i = 0; i < five.Count; i++)
                {
                    float x = RookiePad + i * (cw + RookieGap);
                    int index = (team - 1) * SeasonAwards.AllRookieTeamSize + i;
                    if (first) FirstTeamCard(c, five[i], index, x, 164f, cw, 236f);
                    else SecondTeamCard(c, five[i], index, x, 454f, cw, 150f);
                }
            }
            Ui.Label(c, "Rule", RookieRule(), RookiePad, 628f, iw, 52f, 15, Muted);

            Button next = Ui.Button(transform, "AwardNext", Step + 1 >= _awards.Count ? "모아 보기" : "다음 상", 1840f - 260f, 944f, 260f, 64f, Gold, CardBg, 12, Next, fontSize: 22);
            Kit.Drop(next.targetGraphic, GoldDeep, 5f);
        }

        // 맨 아래 규칙 (SeasonAwards.RookieTest · PlayerCareerSession.IsRookie와 같은 신인)
        private string RookieRule() =>
            "신인 = 이 리그에서 처음 뛰는 시즌인 선수 (리그 첫 시즌은 그해 드래프트 명단, 명단이 없으면 19세 이하)"
            + (_myId >= 0 ? " · 내 선수는 프로 첫 시즌 (환생도 첫 시즌)" : "")
            + " · 팀 경기의 40% 이상 출전 · 활약 점수가 높은 순으로 1군 5명, 2군 5명 (포지션은 따지지 않습니다)";

        private void TeamHead(Transform c, string label, string eyebrow, float y)
        {
            Ui.Label(c, $"Head {label}", label, RookiePad, y, 60f, 30f, 22, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            float x = RookiePad + Kit.TextWidth(label, 22, FontStyle.Bold) + 10f;
            Ui.Label(c, $"HeadEn {label}", eyebrow, x, y + 4f, 200f, 24f, 16, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
        }

        // 오른쪽 위 내 선수 상태: 들었으면 큰 금색 꼬리표 + "…이 1군에 뽑혔다", 순위만 있으면 작은 꼬리표 + "…은 들지 못했다", 순위에 없으면(신인 아님) 없다
        private void MyRookieStatus(Transform c, SeasonAward award)
        {
            int rank = award.Top.TakeWhile(v => v.Player.Id != _myId).Count();
            if (_myId < 0 || rank >= award.Top.Count) return;
            string name = award.Top[rank].Player.KoreanName;
            int team = SeasonAwards.AllRookieTeamOf(award, _myId);
            bool picked = team > 0;
            string tag = picked ? $"내 선수 · {SeasonAwards.AllRookieLabel(team)}" : $"내 선수 {rank + 1}위";
            string line = picked ? $"{Josa.Of(name, "이", "가")} {team}군에 뽑혔습니다" : $"{Josa.Of(name, "은", "는")} 들지 못했습니다";
            int tagSize = picked ? 22 : 16, lineSize = picked ? 20 : 18;
            float tagH = picked ? 44f : 34f, gap = picked ? 14f : 12f;
            FontStyle style = picked ? FontStyle.Bold : FontStyle.Normal;
            float lineW = Kit.TextWidth(line, lineSize, style) + 4f;
            float tagW = Kit.TextWidth(tag, tagSize, FontStyle.Bold) + 16f;
            float right = RookieCardW - RookiePad, x = right - lineW - gap - tagW, y = 46f + (44f - tagH) / 2f;
            Kit.Tag(c, "MyRookieTag", tag, x, y, picked ? Gold : Ring, picked ? CardBg : Gold, tagSize, tagH);
            Text l = Ui.Label(c, "MyRookieLine", line, right - lineW, 46f, lineW, 44f, lineSize, picked ? Pale : Muted, TextAnchor.MiddleRight, style);
            l.horizontalOverflow = HorizontalWrapMode.Overflow;
        }

        // 카드 바탕 (내 선수: 짙은 금색 바탕 + 금색 테두리 3 + 둘레 옅은 금색 빛 6)
        private Transform RookieCell(Transform c, AwardVote v, int index, float x, float y, float w, float h, out bool mine)
        {
            mine = v.Player.Id == _myId;
            if (mine) Ui.Rect(c, "RookieMine", x - 6f, y - 6f, w + 12f, h + 12f, MineGlow, 22).raycastTarget = false;
            Image cell = Ui.Rect(c, $"RookieCard {index}", x, y, w, h, mine ? MineCell : Cell, 16);
            Ui.Border(cell, mine ? Gold : Edge, mine ? 3f : 1f);
            return cell.transform;
        }

        // 1군 카드: 팀 마크 76 · 포지션(금색) · 아래에서부터 기록 / 선수 이름 34 / 팀 이름
        private void FirstTeamCard(Transform c, AwardVote v, int index, float x, float y, float w, float h)
        {
            Transform b = RookieCell(c, v, index, x, y, w, h, out bool mine);
            TeamIdentity club = _season.League.Teams[v.Line.TeamId].Identity;
            Kit.Mark(b, "Mark", club, 22f, 20f, 76f);
            Ui.Label(b, "Pos", v.Player.Primary.ToString(), w - 20f - 80f, 20f, 80f, 24f, 18, Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            if (mine) Kit.Tag(b, "MineTag", "내 선수", w - 20f - (Kit.TextWidth("내 선수", 15, FontStyle.Bold) + 16f), 52f, Gold, CardBg, 15, 28f);
            float tw = w - 22f - 16f, lineY = h - 20f - 24f;
            string line = VoteLine(AwardKind.Rookie, v);
            Ui.Label(b, "Line", line, 22f, lineY, tw, 24f, Kit.FitSize(line, 16, 12, tw, FontStyle.Normal), Muted, TextAnchor.MiddleLeft);
            OneLine(b, "Player", v.Player.KoreanName, 22f, lineY - 42f, tw, 42f, 34, 20, mine ? Pale : Color.white);
            OneLine(b, "Team", club.KoreanName, 22f, lineY - 42f - 22f, tw, 22f, 16, 12, Muted);
        }

        // 2군 카드: 팀 마크 46 · 포지션 · 이름 24 · "도시 · 기록" 14
        private void SecondTeamCard(Transform c, AwardVote v, int index, float x, float y, float w, float h)
        {
            Transform b = RookieCell(c, v, index, x, y, w, h, out bool mine);
            TeamIdentity club = _season.League.Teams[v.Line.TeamId].Identity;
            Kit.Mark(b, "Mark", club, 18f, 18f, 46f);
            Ui.Label(b, "Pos", v.Player.Primary.ToString(), w - 18f - 80f, 16f, 80f, 22f, 16, Gold, TextAnchor.MiddleRight, FontStyle.Bold);
            if (mine) Kit.Tag(b, "MineTag", "내 선수", w - 18f - (Kit.TextWidth("내 선수", 13, FontStyle.Bold) + 16f), 44f, Gold, CardBg, 13, 24f);
            float tw = w - 18f - 12f, lineY = h - 14f - 21f;
            string line = $"{City(club)} · {VoteLine(AwardKind.Rookie, v)}";
            Ui.Label(b, "Line", line, 18f, lineY, tw, 21f, Kit.FitSize(line, 14, 11, tw, FontStyle.Normal), Muted, TextAnchor.MiddleLeft);
            OneLine(b, "Player", v.Player.KoreanName, 18f, lineY - 32f, tw, 32f, 24, 16, mine ? Pale : Color.white);
        }

        private static string City(TeamIdentity t) => t.CityKo.Length > 0 ? t.CityKo : t.City.Length > 0 ? t.City : t.KoreanName;

        // ── 모아 보기 A안 ──

        // 올루키 상이 있으면 MVP 칸을 좁히고(440) 작은 칸 2 × 2(402), 오른쪽에 올루키 열(462). 없으면 false (예전 배치)
        private bool SummaryWithRookies(int hero)
        {
            int rookie = -1;
            for (int i = 0; i < _awards.Count; i++)
            {
                if (_awards[i].Kind == AwardKind.AllRookie) rookie = i;
            }
            if (rookie < 0) return false;
            const float top = 218f, height = 700f, gap = 18f, left = 80f;
            const float ch = (height - gap) / 2f;
            int slot = 0;
            for (int i = 0; i < _awards.Count; i++)
            {
                if (i == rookie) continue;
                if (i == hero)
                {
                    SummaryCard(i, left, top, SummaryHeroW, height, true);
                    continue;
                }
                float x = left + SummaryHeroW + gap + slot % 2 * (SummarySmallW + gap);
                SummaryCard(i, x, top + slot / 2 * (ch + gap), SummarySmallW, ch, false);
                slot++;
            }
            AllRookieColumn(_awards[rookie], SummaryRookieX, top, SummaryRookieW, height);
            DoneButton();
            return true;
        }

        private void AllRookieColumn(SeasonAward award, float x, float y, float w, float h)
        {
            bool mine = _myId >= 0 && SeasonAwards.AllRookieTeamOf(award, _myId) > 0;
            Image col = Ui.Rect(transform, "AllRookieColumn", x, y, w, h, CardBg, 20);
            Ui.Border(col, mine ? Gold : Edge, mine ? 2f : 1f);
            Transform c = col.transform;
            const float pad = 30f, rowX = pad - 10f;
            float rowW = w - rowX * 2f;
            Ui.Label(c, "Eyebrow", "ALL-ROOKIE TEAM", pad, 26f, w - pad * 2f, 24f, 19, Gold, TextAnchor.MiddleLeft, FontStyle.Bold, Ui.Num);
            Ui.Label(c, "Name", SeasonAwards.Name(AwardKind.AllRookie), pad, 50f, w - pad * 2f, 44f, 32, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            if (award.Top.Count == 0)
            {
                Ui.Label(c, "Nobody", "자격을 채운 신인 없음", pad, 120f, w - pad * 2f, 40f, 24, Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
                return;
            }
            Ui.Label(c, "First", "1군", pad, 108f, 80f, 20f, 15, Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            IReadOnlyList<AwardVote> first = SeasonAwards.AllRookieTeam(award, 1), second = SeasonAwards.AllRookieTeam(award, 2);
            for (int i = 0; i < first.Count; i++) RookieRow(c, first[i], i, rowX, 132f + i * 50f, rowW, 50f, true);
            if (second.Count == 0) return;
            Ui.Rect(c, "Divider", pad, 396f, w - pad * 2f, 1f, new Color(1f, 1f, 1f, 0.14f));
            Ui.Label(c, "Second", "2군", pad, 408f, 80f, 20f, 15, Muted, TextAnchor.MiddleLeft, FontStyle.Bold);
            for (int i = 0; i < second.Count; i++) RookieRow(c, second[i], SeasonAwards.AllRookieTeamSize + i, rowX, 432f + i * 42f, rowW, 42f, false);
        }

        // 한 줄: 팀 마크 · 이름(굵게) · [내 선수] · 오른쪽 끝 "도시 · 득점"
        private void RookieRow(Transform c, AwardVote v, int index, float x, float y, float w, float h, bool first)
        {
            bool mine = v.Player.Id == _myId;
            RectTransform row = Ui.Box(c, $"RookieRow {index}", x, y, w, h);
            if (mine)
            {
                Image bg = Ui.Rect(row, "RookieRowMine", 0f, 2f, w, h - 4f, MineRow, 10);
                Ui.Border(bg, Gold, 2f);
            }
            TeamIdentity club = _season.League.Teams[v.Line.TeamId].Identity;
            float mark = first ? 30f : 26f, nx = 10f + mark + 10f;
            Kit.Mark(row, "Mark", club, 10f, (h - mark) / 2f, mark);
            string right = $"{City(club)} · {PerGame(v.Line.Points, v.Line.Games)}점";
            float rw = Kit.TextWidth(right, 14) + 4f;
            Ui.Label(row, "Right", right, w - 10f - rw, 0f, rw, h, 14, Muted, TextAnchor.MiddleRight);
            float tagW = mine ? Kit.TextWidth("내 선수", 12, FontStyle.Bold) + 16f + 8f : 0f;
            float nameW = Mathf.Max(40f, w - 10f - rw - 10f - nx - tagW);
            Text name = OneLine(row, "Player", v.Player.KoreanName, nx, 0f, nameW, h, first ? 20 : 17, 12, mine ? Pale : Color.white);
            if (mine) Kit.Tag(row, "MineTag", "내 선수", nx + Mathf.Min(nameW, name.preferredWidth) + 8f, (h - 22f) / 2f, Gold, CardBg, 12, 22f);
        }
    }
}
