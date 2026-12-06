using System.Collections.Generic;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Unity.Share;
using Basketball.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.PlayerMode
{
    // 은퇴 화면의 서버에 올리기 (작업 69, 시안 P69All ①②): 아래 줄 "메인 메뉴" 바로 왼쪽 버튼 + 그 왼쪽 안내 글, 누르면 올리기 창.
    // 상태: 아직 안 올렸다 [서버에 올리기 ↑] / 올렸다 · 이미 올림 "✓ 서버에 올렸다"(누를 수 없음) / 실패한 뒤 [다시 올리기 ↑].
    // 설정 파일이 없는 빌드(내 빌드 · 공개판)는 아무것도 그리지 않는다
    public sealed partial class CareerRecordPage
    {
        public const string ShareButtonName = "ShareOpen", ShareDoneMarkName = "ShareDoneMark", ShareNoteName = "ShareNote";
        private const int ShareFont = 20;
        private static readonly Color FailNote = Theme.Hex("#FFB4AB");   // 짙은 바탕 위 옅은 붉은 글

        private bool _shareOpen, _shareDoneNotice;
        private string _shareDraft = "";

        public bool ShareDialogOpen => _shareOpen;
        public bool ShareDoneNoticeOpen => _shareDoneNotice;

        // 이 커리어 선수의 키 (리그 시드 · 팩 · 선수 Id): 다시 열어도, 다시 올려도 같은 선수
        public static string CareerKey(PlayerCareerSession p) => $"{p.Seed}:{p.PackId}:{p.MyId}";

        public void OpenShareDialog()
        {
            if (!RetireeShare.Enabled || RetireeShare.StateOf(CareerKey(_shell.Player)) == ShareUploadState.Done) return;
            _shareOpen = true;
            _shell.Rebuild();
        }

        public void CloseShareDialog()
        {
            if (RetireeShare.StateOf(CareerKey(_shell.Player)) == ShareUploadState.Uploading) return;
            _shareOpen = false;
            _shell.Rebuild();
        }

        // 입력 칸 글 (다시 그리지 않는다: 입력 칸의 초점을 지킨다)
        public void SetShareNickname(string text) => _shareDraft = text ?? "";

        public void SubmitShare()
        {
            PlayerCareerSession p = _shell.Player;
            string key = CareerKey(p);
            string nickname = RetireeShareStore.Nickname ?? _shareDraft.Trim();
            if (p.Me == null || RetireeShareJson.NicknameError(nickname) != null) return;
            SharedRetiree retiree = Retiree(p, RetireeShare.IdFor(key), nickname);
            if (!RetireeShareJson.IsUploadable(retiree))
            {
                Debug.LogWarning($"retiree {retiree.Name} cannot be uploaded (name or height outside the server rules)");
                return;
            }
            Shell shell = _shell;
            RetireeShare.Upload(key, retiree, () =>
            {
                if (RetireeShare.StateOf(key) == ShareUploadState.Done && _shareOpen)
                {
                    _shareOpen = false;
                    _shareDoneNotice = true;
                }
                if (shell != null) shell.Rebuild();
            });
            if (RetireeShare.StateOf(key) == ShareUploadState.Uploading) shell.Rebuild();
        }

        public void CloseShareDone()
        {
            _shareDoneNotice = false;
            _shell.Rebuild();
        }

        // 올릴 내용: 이름 · 포지션 · 키 · 주특기(지금 높은 능력치 3개) · 전성기 스킬(가장 많았던 때) · 전성기 종합 · 시즌 · MVP · 우승
        public static SharedRetiree Retiree(PlayerCareerSession p, string id, string nickname)
        {
            CareerEvaluation e = RetirementCeremony.Evaluate(p);
            IReadOnlyList<SkillId> skills = p.Me.Skills;
            if (p.League.Careers.TryGetValue(p.MyId, out CareerPeak peak) && peak.BestSkills.Length > skills.Count) skills = peak.BestSkills;
            return SharedRetiree.FromPlayer(p.Me, id, nickname, skills, e.PeakOvr, e.SeasonCount, e.Mvps, e.Titles);
        }

        // 아래 줄: 버튼은 rightX(메인 메뉴 왼쪽 끝) 바로 왼쪽, 안내 글은 그 왼쪽. 창은 화면 위에
        private void ShareFoot(Transform content, PlayerCareerSession p, CareerEvaluation e, float rightX, float footY)
        {
            if (!RetireeShare.Enabled || p.Me == null) return;
            string key = CareerKey(p);
            ShareUploadState state = RetireeShare.StateOf(key);
            float bx;
            string note;
            Color noteColor = _t.BgText;
            if (state == ShareUploadState.Done)
            {
                bx = DoneMark(content, rightX, footY);
                RetireeUpload up = RetireeShareStore.UploadOf(key);
                note = up == null ? "" : $"닉네임 {up.Nickname} · {up.Date}에 올렸습니다";
            }
            else
            {
                string label = state == ShareUploadState.Failed ? "다시 올리기 ↑" : "서버에 올리기 ↑";
                float w = Kit.TextWidth(label, ShareFont, FontStyle.Bold) + 40f;
                bx = rightX - 12f - w;
                Kit.Secondary(content, ShareButtonName, label, bx, footY, w, RetFootH, _t, OpenShareDialog, ShareFont);
                bool failed = state == ShareUploadState.Failed;
                note = failed ? "올리지 못했습니다 · 다시 눌러 올릴 수 있습니다" : "다른 사람의 드래프트에 신인으로 나올 수 있습니다";
                if (failed) noteColor = FailNote;
            }
            float nx = RetLeft + ReplayW + 16f;
            Ui.Label(content, ShareNoteName, note, nx, footY, Mathf.Max(0f, bx - 16f - nx), RetFootH, 16, noteColor, TextAnchor.MiddleRight);

            if (_shareOpen && state != ShareUploadState.Done) ShareWindow(content, p, e, state);
            if (_shareDoneNotice) RetireeUploadDialog.DrawDone(content, RetireeShareStore.UploadOf(key)?.Nickname ?? "", CloseShareDone);
        }

        // "✓ 서버에 올렸다": 반투명 흰 바탕 + 흰 테두리, 초록 동그라미 ✓ (누를 수 없다). 왼쪽 x를 돌려준다
        private float DoneMark(Transform content, float rightX, float footY)
        {
            const string text = "서버에 올렸다";
            const float dot = 30f;
            float w = 18f + dot + 10f + Kit.TextWidth(text, ShareFont, FontStyle.Bold) + 22f, x = rightX - 12f - w;
            Image box = Ui.Rect(content, ShareDoneMarkName, x, footY, w, RetFootH, new Color(1f, 1f, 1f, 0.12f), Kit.ButtonRadius);
            Ui.Border(box, new Color(1f, 1f, 1f, 0.85f), 2f);
            Ui.Circle(box.transform, "Check", 18f, (RetFootH - dot) / 2f, dot, FixedPalette.Good, "✓", 18, Color.white);
            Ui.Label(box.transform, "Label", text, 18f + dot + 10f, 0f, w - dot - 28f, RetFootH, ShareFont, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            return x;
        }

        private void ShareWindow(Transform content, PlayerCareerSession p, CareerEvaluation e, ShareUploadState state)
        {
            Player me = p.Me;
            var view = new RetireeUploadDialog.View
            {
                PlayerName = me.KoreanName,
                GradeName = e.GradeName,
                Summary = $"{PlayerLabels.PositionName(me.Primary)} · 프로 {e.SeasonCount}년 · 최고 종합 {e.PeakOvr} · MVP {e.Mvps}회 · 우승 {e.Titles}회",
                Jersey = p.Jersey,
                FixedNickname = RetireeShareStore.Nickname,
                Draft = _shareDraft,
                State = state,
                DraftChanged = SetShareNickname,
                Submit = SubmitShare,
                Cancel = CloseShareDialog,
            };
            RetireeUploadDialog.Draw(content, view);
        }
    }
}
