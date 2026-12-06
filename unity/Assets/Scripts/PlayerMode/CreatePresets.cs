using System;
using System.Collections.Generic;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using UnityEngine;

namespace Basketball.Unity.PlayerMode
{
    // 선수 만들기 프리셋 5칸 (2026-11-15): 포지션 · 키 · 능력치 분배를 저장해 다음 커리어에서 그대로 불러온다.
    // PlayerPrefs "create.preset.{칸}" = "SG|195|0,20,…" (능력치 19개 포인트, RatingId 순서). 읽을 수 없는 값은 빈 칸으로 본다
    public static class CreatePresets
    {
        public const int Slots = 5;
        private const string KeyPrefix = "create.preset.";

        public sealed class Preset
        {
            public Preset(Position position, int heightCm, IReadOnlyList<int> points)
            {
                Position = position;
                HeightCm = heightCm;
                Points = points;
            }

            public Position Position { get; }
            public int HeightCm { get; }
            public IReadOnlyList<int> Points { get; }
            public int Total => Points.Sum();
        }

        public static string Key(int slot) => KeyPrefix + slot;

        public static Preset Get(int slot)
        {
            if (slot < 0 || slot >= Slots) return null;
            return Parse(PlayerPrefs.GetString(Key(slot), ""));
        }

        public static void Set(int slot, Position position, int heightCm, IReadOnlyList<int> points)
        {
            if (slot < 0 || slot >= Slots) throw new ArgumentOutOfRangeException(nameof(slot), slot, $"must be 0-{Slots - 1}");
            PlayerPrefs.SetString(Key(slot), Format(new Preset(position, heightCm, points.ToArray())));
            PlayerPrefs.Save();
        }

        public static void Clear(int slot)
        {
            PlayerPrefs.DeleteKey(Key(slot));
            PlayerPrefs.Save();
        }

        public static string Format(Preset p) => $"{p.Position}|{p.HeightCm}|{string.Join(",", p.Points)}";

        // 잘못된 값(옛 형식, 범위 밖)은 null: 불러와도 드래프트 검사에서 걸리지 않게 PlayerCareer와 같은 범위로 확인한다
        public static Preset Parse(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string[] parts = text.Split('|');
            if (parts.Length != 3) return null;
            if (!Enum.TryParse(parts[0], out Position position) || !Enum.IsDefined(typeof(Position), position)) return null;
            if (!int.TryParse(parts[1], out int height) || height < PlayerCareer.MinHeightCm || height > PlayerCareer.MaxHeightCm) return null;
            string[] cells = parts[2].Split(',');
            if (cells.Length != RatingIds.Count) return null;
            var points = new int[RatingIds.Count];
            for (int i = 0; i < cells.Length; i++)
            {
                if (!int.TryParse(cells[i], out points[i]) || points[i] < 0 || points[i] > PlayerCareer.MaxPointsPerRating) return null;
            }
            if (points.Sum() > PlayerCareer.StartPoints) return null;
            return new Preset(position, height, Array.AsReadOnly(points));
        }
    }
}
