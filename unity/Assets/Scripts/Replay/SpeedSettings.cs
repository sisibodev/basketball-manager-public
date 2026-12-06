using System.Collections.Generic;
using UnityEngine;

namespace Basketball.Unity.Replay
{
    // 경기 화면 배속. 바꾸면 PlayerPrefs에 남아 다음 경기(다음 실행)에도 그대로다. 화면마다 키가 따로다 (배속 목록이 다르다)
    public static class SpeedSettings
    {
        public const string MyGameKey = "speed.myGame";
        public const string ReplayKey = "speed.replay";

        // 저장된 배속. 없거나 이 화면 목록에 없는 값이면 첫 배속(1x)
        public static float Get(string key, IReadOnlyList<float> allowed)
        {
            float saved = PlayerPrefs.GetFloat(key, allowed[0]);
            foreach (float s in allowed)
            {
                if (Mathf.Approximately(s, saved)) return s;
            }
            return allowed[0];
        }

        public static void Set(string key, float speed)
        {
            if (Mathf.Approximately(PlayerPrefs.GetFloat(key, -1f), speed)) return;
            PlayerPrefs.SetFloat(key, speed);
            PlayerPrefs.Save();
        }
    }
}
