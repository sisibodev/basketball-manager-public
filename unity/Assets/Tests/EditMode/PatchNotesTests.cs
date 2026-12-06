using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Saves;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 업데이트 소식: 패치노트 글 읽기, 새 버전 첫 실행에 한 번 뜨기, 타이틀·설정·저장에서 다시 보기
    public sealed class PatchNotesTests
    {
        private const string Sample =
            "농구 선수 매니저 · 지인 배포판 2026-11-08\n" +
            "=========================================\n\n" +
            "지난 배포판 이후 바뀐 점입니다.\n\n\n" +
            "[새 기능] 경기 화면\n\n" +
            "- 작전 타임에는 두 팀이 벤치로 걸어 나갔다가\n" +
            "  작전 카드를 보고 돌아옵니다.\n" +
            "- 남은 시간이 짧으면 마지막 슛 시점을 계산합니다.\n" +
            "  · 1~3쿼터: 보통 1~2초를 남기고 쏩니다.\n\n" +
            "[알려진 문제]\n\n" +
            "- 작전 효과가 조금 큽니다.\n\n\n" +
            "설치\n" +
            "- 압축을 풉니다.\n";

        private string _seen;
        private string _root;

        [SetUp]
        public void SetUp()
        {
            _seen = PlayerPrefs.GetString(PatchNotes.SeenKey, "");
            _root = Path.Combine(Path.GetTempPath(), "bb-notes-" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            PatchNotes.Seen = _seen;
            SaveSlots.Root = null;
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        [Test]
        public void Parse_DropsThePrivateMark_ButKeepsTheSectionAndItem()
        {
            PatchNote note = PatchNotes.Parse("2026-11-15-2", "제목\n\n[새 기능] 시작 연도 {비공개}\n\n- 커리 30번 {비공개}\n- 그 밖\n\n설치\n- 압축");

            Assert.That(note.Sections[0].Heading, Is.EqualTo("시작 연도"));
            Assert.That(note.Sections[0].Items, Is.EqualTo(new[] { "커리 30번", "그 밖" }));
        }

        [Test]
        public void Parse_SplitsTagsHeadingsAndItems_AndStopsBeforeInstall()
        {
            PatchNote note = PatchNotes.Parse("2026-11-08", Sample);

            Assert.That(note.Title, Is.EqualTo("2026-11-08"), "only the version shows in the game");
            Assert.That(PatchNotes.Parse("2026-11-07-3", Sample).Title, Is.EqualTo("2026-11-07 (3)"));
            Assert.That(note.Sections.Select(s => s.Tag), Is.EqualTo(new[] { "새 기능", "알려진 문제" }));
            Assert.That(note.Sections[0].Heading, Is.EqualTo("경기 화면"));
            Assert.That(note.Sections[0].Items[0], Is.EqualTo("작전 타임에는 두 팀이 벤치로 걸어 나갔다가 작전 카드를 보고 돌아옵니다."));
            Assert.That(note.Sections[0].Items[1], Is.EqualTo("남은 시간이 짧으면 마지막 슛 시점을 계산합니다.\n· 1~3쿼터: 보통 1~2초를 남기고 쏩니다."));
            Assert.That(note.Sections[1].Heading, Is.Empty);
            Assert.That(note.Sections[1].Items, Is.EqualTo(new[] { "작전 효과가 조금 큽니다." }), "the install steps stay out of the game");
            Assert.That(note.Summary, Is.EqualTo("경기 화면"));
        }

        [Test]
        public void LoadAll_ListsNewestFirst_AndAMissingFolderIsEmpty()
        {
            Directory.CreateDirectory(_root);
            foreach (string id in new[] { "2026-11-07", "2026-11-08", "2026-11-07-3" }) File.WriteAllText(Path.Combine(_root, id + ".txt"), Sample);

            Assert.That(PatchNotes.LoadAll(_root).Select(n => n.Id), Is.EqualTo(new[] { "2026-11-08", "2026-11-07-3", "2026-11-07" }));
            Assert.That(PatchNotes.LoadAll(Path.Combine(_root, "none")), Is.Empty);
        }

        [Test]
        public void HasUnseen_OnlyWhenTheNewestIsAfterTheSeenOne()
        {
            var notes = new[] { PatchNotes.Parse("2026-11-08", Sample), PatchNotes.Parse("2026-11-07-3", Sample) };

            Assert.That(PatchNotes.HasUnseen(notes, ""), Is.True, "a first install shows the latest notes too");
            Assert.That(PatchNotes.HasUnseen(notes, "2026-11-07-3"), Is.True);
            Assert.That(PatchNotes.HasUnseen(notes, "2026-11-08"), Is.False);
            Assert.That(PatchNotes.HasUnseen(new PatchNote[0], ""), Is.False);
        }

        [Test]
        public void TenthReleaseOfADay_IsNewerThanTheSecond()
        {
            Directory.CreateDirectory(_root);
            foreach (string id in new[] { "2026-11-09-2", "2026-11-09-10", "2026-11-09" }) File.WriteAllText(Path.Combine(_root, id + ".txt"), Sample);

            Assert.That(PatchNotes.LoadAll(_root).Select(n => n.Id), Is.EqualTo(new[] { "2026-11-09-10", "2026-11-09-2", "2026-11-09" }));
            Assert.That(PatchNotes.CompareIds("2026-11-09-10", "2026-11-09-2"), Is.GreaterThan(0));
            Assert.That(PatchNotes.CompareIds("2026-11-10", "2026-11-09-10"), Is.GreaterThan(0));
            Assert.That(PatchNotes.CompareIds("2026-11-09", "2026-11-09"), Is.EqualTo(0));
            Assert.That(PatchNotes.HasUnseen(new[] { PatchNotes.Parse("2026-11-09-10", Sample) }, "2026-11-09-2"), Is.True);
        }

        [Test]
        public void ShippedNotes_AreInTheGameData()
        {
            IReadOnlyList<PatchNote> notes = PatchNotes.LoadAll();

            Assert.That(notes.Select(n => n.Id), Does.Contain("2026-11-08"));
            Assert.That(notes.All(n => n.Sections.Count > 0 && n.Sections.All(s => s.Items.Count > 0 || s.Heading.Length > 0)), Is.True);
        }

        [Test]
        public void FirstRunOfANewVersion_ShowsTheLatestOnce()
        {
            PatchNotes.Seen = "";
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.ShowTitle();
            bootstrap.Title.OpenNotesIfNew();

            Assert.That(bootstrap.Title.NotesFirstRun, Is.True);
            Assert.That(Texts(bootstrap.Title.Canvas), Does.Contain($"{bootstrap.Title.Notes[0].Title} 버전에서 바뀐 점"));
            Assert.That(Texts(bootstrap.Title.Canvas).Any(t => t.Contains("지인")), Is.False);
            Assert.That(Buttons(bootstrap.Title.Canvas).Any(b => b.name.StartsWith("Note ")), Is.False, "the first-run window shows one note");

            Buttons(bootstrap.Title.Canvas).First(b => b.name == "NotesOk").onClick.Invoke();
            Assert.That(bootstrap.Title.NotesOpen, Is.False);
            Assert.That(PatchNotes.Seen, Is.EqualTo(bootstrap.Title.Notes[0].Id));

            bootstrap.Title.OpenNotesIfNew();
            Assert.That(bootstrap.Title.NotesOpen, Is.False, "once seen it does not come back by itself");
        }

        [Test]
        public void TitleButton_OpensEveryVersion()
        {
            PatchNotes.Seen = "9999";
            var bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
            bootstrap.ShowTitle();
            Assert.That(Texts(bootstrap.Title.Canvas), Does.Not.Contain("새 버전"), "no badge once the newest note was seen");

            Buttons(bootstrap.Title.Canvas).First(b => b.name == "Notes").onClick.Invoke();
            Assert.That(bootstrap.Title.NotesOpen, Is.True);
            Assert.That(bootstrap.Title.NotesFirstRun, Is.False);
            // 목록은 최신 8개까지 (PatchNotesWindow)
            Assert.That(Buttons(bootstrap.Title.Canvas).Count(b => b.name.StartsWith("Note ")), Is.EqualTo(System.Math.Min(bootstrap.Title.Notes.Count, 8)));

            Buttons(bootstrap.Title.Canvas).First(b => b.name == "NotesClose").onClick.Invoke();
            Assert.That(bootstrap.Title.NotesOpen, Is.False);
        }

        [Test]
        public void SavePage_OpensTheNotesWithTheVersionList()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-notes-saves-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            var pages = new Dictionary<Page, IPage> { [Page.Home] = new HomePage(), [Page.Saves] = new SavePage() };
            Shell shell = Shell.Build(new GameObject("Camera").AddComponent<Camera>(),
                CareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Default), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 1, 6), pages);
            shell.Navigate(Page.Saves);
            var saves = (SavePage)shell.PageOf(Page.Saves);

            Buttons(shell.Canvas).First(b => b.name == "Notes").onClick.Invoke();
            Assert.That(saves.NotesOpen, Is.True);
            string second = saves.Notes.Count > 1 ? saves.Notes[1].Id : saves.Notes[0].Id;
            Buttons(shell.Canvas).First(b => b.name == $"Note {second}").onClick.Invoke();
            Assert.That(saves.Notes[saves.NoteIndex].Id, Is.EqualTo(second));
            Assert.That(Texts(shell.Canvas), Does.Contain($"{saves.Notes[saves.NoteIndex].Title} 버전"));

            Buttons(shell.Canvas).First(b => b.name == "NotesClose").onClick.Invoke();
            Assert.That(saves.NotesOpen, Is.False);
            Assert.That(Buttons(shell.Canvas).Any(b => b.name == "ToTitle"), Is.True);
        }

        private static IEnumerable<Button> Buttons(Canvas c) => c.GetComponentsInChildren<Button>();

        private static IEnumerable<string> Texts(Canvas c) => c.GetComponentsInChildren<Text>().Select(t => t.text);
    }
}
