using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 올스타전 관전 (확정 시안 P60GameIn · P60GameOut, 인계 문서 allstar-ui-handover-2026-11-16 2장): 지금 경기 화면을 그대로 쓰고 바뀌는 것만.
    // 바탕은 고정 먹색 + 흰 칸 위 금색 줄, 코트는 올해 개최 팀 코트, 유니폼은 동부 파랑 / 서부 빨강, 머리띠 아랫줄 "올스타전 · 개최 OO".
    // 내 선수가 없으면(관전) 내 기록 칸 자리에 "관전 중" + 올스타 MVP 경쟁 3명 칸, 내 장면 탭 · 내 플레이 보기는 없다
    public sealed partial class MyGameScreen
    {
        private const float SpectatorLeftW = 360f, SpectatorCellGap = 10f;
        private const int SpectatorTop = 3;

        public bool AllStar => AllStarStyle.IsAllStar(Result);

        // 올스타전인데 내 선수가 명단에 없다
        public bool Spectating => AllStar && !Result.Home.Lines.Concat(Result.Away.Lines).Any(l => l.Player.Id == MyId);

        private Text[] _spectatorNames, _spectatorLines, _spectatorScores;
        private Transform[] _spectatorMarks;
        private Transform _spectatorCard;

        // 이 화면에서 쓰는 테마: 올스타전이면 바탕 먹색 · 칸 위 금색 줄 (팀 색과 상관없다)
        private Theme ScreenTheme(Theme t)
        {
            if (!AllStar) return t;
            Theme s = t.Copy();
            s.Bg = AllStarStyle.Ink;
            s.Edge = AllStarStyle.Gold;
            return s;
        }

        // 코트: 올스타전이면 올해 개최 팀 코트
        private TeamIdentity CourtTeam()
        {
            if (!AllStar) return Result.Home.Team.Identity;
            int host = _player.AllStarHostId;
            return host >= 0 && host < _player.League.Teams.Count ? _player.League.Teams[host].Identity : Result.Home.Team.Identity;
        }

        private string HostName()
        {
            int host = _player.AllStarHostId;
            return host >= 0 && host < _player.League.Teams.Count ? _player.League.Teams[host].Identity.KoreanName : "";
        }

        // 머리띠 팀 이름 아랫줄: 올스타전이면 전적 대신 "올스타전 · 개최 OO" (왼쪽만)
        private string AllStarBandLine(int side) => side == _mySide ? $"올스타전 · 개최 {HostName()}" : "올스타전";

        // 관전 칸 (P60GameOut): 내 기록 칸과 같은 자리 · 크기의 먹색 칸. 왼쪽 안내, 오른쪽 공헌도 상위 3명
        private void SpectatorCard(Transform parent, Theme t)
        {
            Transform card = Ui.Card(parent, "Spectator", CourtX, MyStripY, CourtW, MyStripH, t, FixedPalette.Ink, edge: false).transform;
            Ui.Label(card, "Watching", "관전 중", 24f, 12f, SpectatorLeftW, 26f, 20, AllStarStyle.Gold, TextAnchor.MiddleLeft, FontStyle.Bold);
            Ui.Label(card, "NotIn", "내 선수는 이번 올스타에 없습니다", 24f, 40f, SpectatorLeftW, 22f, 15, Color.white, TextAnchor.MiddleLeft);
            Ui.Label(card, "Race", "올스타 MVP 경쟁 · 공헌도 순", 24f, 64f, SpectatorLeftW, 20f, 13, FixedPalette.Disabled, TextAnchor.MiddleLeft);

            float x0 = 24f + SpectatorLeftW, w = (CourtW - x0 - 20f - SpectatorCellGap * (SpectatorTop - 1)) / SpectatorTop;
            _spectatorNames = new Text[SpectatorTop];
            _spectatorLines = new Text[SpectatorTop];
            _spectatorScores = new Text[SpectatorTop];
            _spectatorMarks = new Transform[SpectatorTop];
            for (int i = 0; i < SpectatorTop; i++)
            {
                float x = x0 + i * (w + SpectatorCellGap);
                Transform cell = Ui.Rect(card, $"Top {i + 1}", x, 12f, w, MyStripH - 24f, FixedPalette.InkCell, 10).transform;
                _spectatorMarks[i] = cell;
                _spectatorNames[i] = Ui.Label(cell, "Name", "", 46f, 8f, w - 46f - 70f, 24f, 16, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
                _spectatorLines[i] = Ui.Label(cell, "Line", "", 46f, 34f, w - 46f - 70f, 22f, 13, FixedPalette.Disabled, TextAnchor.MiddleLeft);
                _spectatorScores[i] = Ui.Label(cell, "Score", "", w - 76f, 0f, 64f, MyStripH - 24f, 26, AllStarStyle.Gold, TextAnchor.MiddleRight, FontStyle.Bold, Ui.Num);
            }
            _spectatorCard = card;
        }

        // 지금까지의 공헌도 상위 3명 (득점 + 리바 1.2 + 어시 1.5 + 스틸 · 블록 2 − 턴오버, 시즌 상 · 경기 MVP와 같은 식)
        private void SpectatorValues(Dictionary<int, LiveLine> live)
        {
            if (_spectatorCard == null) return;
            var top = live.Where(kv => kv.Value.TimeDs > 0).Select(kv => (id: kv.Key, line: kv.Value, score: Contribution(kv.Value)))
                .OrderByDescending(x => x.score).ThenBy(x => x.id).Take(SpectatorTop).ToList();
            for (int i = 0; i < SpectatorTop; i++)
            {
                bool has = i < top.Count;
                _spectatorNames[i].text = has ? NameOf(top[i].id) : "";
                _spectatorLines[i].text = has ? $"{top[i].line.Points}점 · {top[i].line.Reb}리바 · {top[i].line.Ast}어시" : "";
                _spectatorScores[i].text = has ? (top[i].score / 10f).ToString("0.0") : "";
                Transform old = _spectatorMarks[i].Find("Mark");
                if (old != null)
                {
                    old.name = "MarkGone";   // Destroy는 프레임 끝에 일어나 다음 Find가 옛 마크를 찾지 않게
                    Clear((RectTransform)old);
                }
                if (has) Kit.Mark(_spectatorMarks[i], "Mark", SideOf(top[i].id), 10f, (MyStripH - 24f - 28f) / 2f, 28f);
            }
        }

        private static int Contribution(LiveLine l) => l.Points * 10 + l.Reb * 12 + l.Ast * 15 + (l.Stl + l.Blk) * 20 - l.Tov * 10;

        private string NameOf(int playerId) =>
            Result.Home.Lines.Concat(Result.Away.Lines).FirstOrDefault(l => l.Player.Id == playerId)?.Player.KoreanName ?? "";

        private TeamIdentity SideOf(int playerId) =>
            Result.Home.Lines.Any(l => l.Player.Id == playerId) ? Result.Home.Team.Identity : Result.Away.Team.Identity;
    }
}
