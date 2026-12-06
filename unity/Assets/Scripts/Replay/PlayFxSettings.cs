using System;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 플레이 글자를 누구에게 띄울지 (경기 화면 아래 버튼으로 돌려 고른다). PlayerPrefs에 남아 다음 경기에도 그대로다
    public enum PlayFxShow { All, MyTeam, Me, Off }

    public static class PlayFxSettings
    {
        public const string Key = "replay.playFx";

        public static PlayFxShow Show
        {
            get
            {
                int saved = PlayerPrefs.GetInt(Key, (int)PlayFxShow.All);
                return Enum.IsDefined(typeof(PlayFxShow), saved) ? (PlayFxShow)saved : PlayFxShow.All;
            }
            set
            {
                PlayerPrefs.SetInt(Key, (int)value);
                PlayerPrefs.Save();
            }
        }

        // 모두 → 우리 팀 → 나만 → 끄기 → 모두
        public static PlayFxShow Next(PlayFxShow show) => (PlayFxShow)(((int)show + 1) % 4);

        public static string Label(PlayFxShow show)
        {
            switch (show)
            {
                case PlayFxShow.All: return "글자: 모두";
                case PlayFxShow.MyTeam: return "글자: 우리 팀";
                case PlayFxShow.Me: return "글자: 나만";
                default: return "글자: 끄기";
            }
        }

        // 이 설정으로 글자를 띄울 선수 (끄기면 아무도). mine(id) = 우리 팀 선수인가
        public static Func<int, bool> Who(PlayFxShow show, int myId, Func<int, bool> mine)
        {
            switch (show)
            {
                case PlayFxShow.All: return _ => true;
                case PlayFxShow.MyTeam: return mine;
                case PlayFxShow.Me: return id => id == myId;
                default: return _ => false;
            }
        }

        // 당한 글자(파울 얻음·블록 당함·스틸 당함)를 띄울 선수: 상대 팀 글자가 안 보이는 보기에서만.
        // 우리 팀 보기는 우리 팀 선수, 나만 보기는 나. 모두 보기는 상대의 블록·스틸 글자가 이미 떠서 띄우지 않는다
        public static Func<int, bool> Received(PlayFxShow show, int myId, Func<int, bool> mine)
        {
            switch (show)
            {
                case PlayFxShow.MyTeam: return mine;
                case PlayFxShow.Me: return id => id == myId;
                default: return _ => false;
            }
        }
    }
}
