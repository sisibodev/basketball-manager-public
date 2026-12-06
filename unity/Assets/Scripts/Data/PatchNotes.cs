using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Basketball.Unity.Data
{
    // 패치노트 한 편: 배포판 하나에서 바뀐 점. Id는 파일 이름 (2026-11-08, 2026-11-07-3 — 글자 순서가 곧 버전 순서)
    public sealed class PatchNote
    {
        public PatchNote(string id, string title, IReadOnlyList<PatchSection> sections)
        {
            Id = id;
            Title = title;
            Sections = sections;
        }

        public string Id { get; }
        public string Title { get; }
        public IReadOnlyList<PatchSection> Sections { get; }

        // 목록에 한 줄로 보여 줄 요약: 첫 묶음의 제목
        public string Summary => Sections.Count == 0 ? "" : Sections[0].Heading.Length > 0 ? Sections[0].Heading : Sections[0].Tag;
    }

    // "[새 기능] 제목" 아래 "- 항목"들
    public sealed class PatchSection
    {
        public PatchSection(string tag, string heading, IReadOnlyList<string> items)
        {
            Tag = tag;
            Heading = heading;
            Items = items;
        }

        public string Tag { get; }       // 새 기능 · 바뀜 · 고침 · 알려진 문제
        public string Heading { get; }   // 없을 수 있다 ("[알려진 문제]")
        public IReadOnlyList<string> Items { get; }
    }

    // StreamingAssets/data/patchnotes/*.txt (원본은 저장소 data/patchnotes, 배포 zip의 패치노트.txt와 같은 글).
    // 글 모양: 첫 줄 제목 → "[태그] 제목" → "- 항목" → 두 칸 들여 쓴 이어지는 줄 ("·"로 시작하면 줄을 바꾼다). "설치"부터는 게임에서 보이지 않는다
    public static class PatchNotes
    {
        public const string SeenKey = "PatchNotesSeen";
        private const string InstallHeading = "설치";

        public static string Folder => Path.Combine(UnityPackLoader.DataRoot, "patchnotes");

        // 최신부터. 폴더가 없거나 읽지 못한 글은 건너뛴다 (패치노트가 없어도 게임은 돈다)
        public static IReadOnlyList<PatchNote> LoadAll(string folder = null)
        {
            folder = folder ?? Folder;
            if (!Directory.Exists(folder)) return Array.Empty<PatchNote>();
            var notes = new List<PatchNote>();
            foreach (string path in Directory.GetFiles(folder, "*.txt"))
            {
                try
                {
                    notes.Add(Parse(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path)));
                }
                catch (IOException ex)
                {
                    Debug.LogWarning($"PatchNotes: {path} not read: {ex.Message}");
                }
            }
            return notes.OrderByDescending(n => n.Id, Comparer<string>.Create(CompareIds)).ToList();
        }

        // 버전 id 비교: 날짜, 그다음 끝 번호를 숫자로 (2026-11-09-10 > 2026-11-09-2 > 2026-11-09).
        // 형식이 아닌 id는 글자 순서로 비교한다 (빈 값 = 가장 오래된 것)
        public static int CompareIds(string a, string b)
        {
            a = a ?? "";
            b = b ?? "";
            if (!TrySplitId(a, out string dateA, out int buildA) || !TrySplitId(b, out string dateB, out int buildB)) return string.CompareOrdinal(a, b);
            int byDate = string.CompareOrdinal(dateA, dateB);
            return byDate != 0 ? byDate : buildA.CompareTo(buildB);
        }

        private static bool TrySplitId(string id, out string date, out int build)
        {
            string[] parts = id.Split('-');
            date = parts.Length >= 3 ? $"{parts[0]}-{parts[1]}-{parts[2]}" : "";
            build = 1;
            if (parts.Length != 3 && parts.Length != 4) return false;
            if (parts[0].Length != 4 || parts[1].Length != 2 || parts[2].Length != 2 || !date.Replace("-", "").All(c => c >= '0' && c <= '9')) return false;
            return parts.Length == 3 || (int.TryParse(parts[3], out build) && build >= 2);
        }

        // 게임에 보이는 버전 이름: 파일 이름 그대로, 같은 날 두 번째부터는 괄호 (2026-11-07-3 → 2026-11-07 (3))
        public static string VersionLabel(string id)
        {
            string[] parts = id.Split('-');
            return parts.Length == 4 ? $"{parts[0]}-{parts[1]}-{parts[2]} ({parts[3]})" : id;
        }

        // 패치노트에서 실제 리그 등 비공개판에만 있는 칸 · 항목 끝에 붙이는 표시 (tools/export-public.ps1)
        public const string PrivateMark = "{비공개}";

        // 글의 첫 줄(배포판 제목)은 zip용이라 게임에서는 쓰지 않고 버전 이름만 보인다
        public static PatchNote Parse(string id, string text)
        {
            string[] lines = text.Replace("\r", "").Split('\n');
            string title = VersionLabel(id);

            var sections = new List<PatchSection>();
            string tag = null, heading = null;
            var items = new List<string>();
            void Close()
            {
                if (tag != null) sections.Add(new PatchSection(tag, heading, items.ToList()));
                items.Clear();
            }

            foreach (string raw in lines)
            {
                string line = raw.Replace(PrivateMark, "").TrimEnd();   // 비공개판에서는 표시만 지운다 (공개판 내보내기는 그 칸 · 항목을 뺀다)
                string trimmed = line.Trim();
                if (trimmed.Length == 0) continue;
                bool indented = line[0] == ' ' || line[0] == '\t';
                if (!indented && trimmed.StartsWith("[", StringComparison.Ordinal) && trimmed.IndexOf(']') > 0)
                {
                    Close();
                    int end = trimmed.IndexOf(']');
                    tag = trimmed.Substring(1, end - 1).Trim();
                    heading = trimmed.Substring(end + 1).Trim();
                }
                else if (tag == null) continue;   // 제목·구분선·머리말
                else if (!indented && trimmed == InstallHeading) break;
                else if (trimmed.StartsWith("- ", StringComparison.Ordinal)) items.Add(trimmed.Substring(2).Trim());
                else if (items.Count > 0)
                {
                    string sep = trimmed.StartsWith("·", StringComparison.Ordinal) ? "\n" : " ";
                    items[items.Count - 1] += sep + trimmed;
                }
                else heading = heading.Length == 0 ? trimmed : heading + " " + trimmed;
            }
            Close();
            return new PatchNote(id, title, sections);
        }

        // 마지막으로 본 패치노트 (이 컴퓨터에 남는다)
        public static string Seen
        {
            get => PlayerPrefs.GetString(SeenKey, "");
            set
            {
                PlayerPrefs.SetString(SeenKey, value ?? "");
                PlayerPrefs.Save();
            }
        }

        // 아직 안 본 새 패치노트가 있나 (가장 최신 것이 본 것보다 뒤)
        public static bool HasUnseen(IReadOnlyList<PatchNote> notes, string seen) =>
            notes.Count > 0 && CompareIds(notes[0].Id, seen) > 0;
    }
}
