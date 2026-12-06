using System.Collections.Generic;
using Basketball.Unity.Data;
using UnityEngine;

namespace Basketball.Unity.UI
{
    // 구단 마크 (실제 리그는 Resources/RealLeague/TeamMarks, 가상 리그는 Resources/VirtualLeague/TeamMarks,
    // 그 외는 Resources/TeamMarks의 {약자}.png). 그림이 없는 팀은 null을 돌려주고 약자 글자로 표시한다
    public static class TeamMarks
    {
        private const string Folder = "TeamMarks/";
        private static readonly Dictionary<string, Sprite> Loaded = new Dictionary<string, Sprite>();

        public static Sprite Of(string abbr)
        {
            if (string.IsNullOrEmpty(abbr)) return null;
            string league = LeagueArt.LeagueMarkPath(abbr);
            return (league == null ? null : Load(league)) ?? Load(Folder + abbr);
        }

        private static Sprite Load(string path)
        {
            if (Loaded.TryGetValue(path, out Sprite cached) && cached != null) return cached;
            Texture2D tex = Resources.Load<Texture2D>(path);
            if (tex == null) return null;
            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width, 0, SpriteMeshType.FullRect);
            Loaded[path] = sprite;
            return sprite;
        }
    }
}
