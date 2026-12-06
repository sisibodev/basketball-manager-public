using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Home;
using Basketball.Unity.Title;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    public sealed partial class TitleTests
    {
        private string _root;
        private HomeBootstrap _bootstrap;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-title-tests-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _bootstrap = new GameObject("Home").AddComponent<HomeBootstrap>();
        }

        [TearDown]
        public void TearDown()
        {
            BuildEdition.Override = null;
            BuildEdition.PublicOverride = null;
            SaveSlots.Root = null;
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        private TitleScreen Title => _bootstrap.Title;

        private IEnumerable<Button> Buttons() => Title.Canvas.GetComponentsInChildren<Button>();

        private Button Find(string name) => Buttons().First(b => b.name == name);

        private IEnumerable<string> Texts() => Title.Canvas.GetComponentsInChildren<Text>().Select(t => t.text);

        [Test]
        public void Title_ShowsNewCareerAndEmptySlots_InKorean()
        {
            _bootstrap.ShowTitle();
            Title.PickMode(false);   // 기본은 육성 모드

            Assert.That(Texts(), Does.Contain("새 커리어"));
            Assert.That(Texts(), Does.Contain("이어 하기"));
            Assert.That(Texts().Count(t => t == "비어 있음"), Is.EqualTo(SaveSlots.Count));
            Assert.That(Buttons().Count(b => b.name.StartsWith("Team ")), Is.EqualTo(30));
            Assert.That(Find("Start").interactable, Is.False, "a team must be picked first");
            Assert.That(Find("Load 1").interactable, Is.False);
        }

        [Test]
        public void PickTeam_ThenStart_RunsACareerWithThatTeam()
        {
            _bootstrap.ShowTitle();
            Title.PickMode(false);   // 기본은 육성 모드
            string abbr = Buttons().Where(b => b.name.StartsWith("Team ")).Skip(4).First().name.Substring("Team ".Length);

            Find($"Team {abbr}").onClick.Invoke();
            Assert.That(Find("Start").GetComponentInChildren<Text>().text, Does.EndWith("로 시작"));
            Find("Start").onClick.Invoke();

            Assert.That(_bootstrap.Title == null, Is.True);
            Assert.That(_bootstrap.View.Session.Team.Identity.Abbr, Is.EqualTo(abbr));
            Assert.That(_bootstrap.View.Session.PackId, Is.EqualTo(LeaguePacks.Default), "the game starts with the default league (real, or virtual in the public build)");
        }

        // 공개판: 가상 리그만 돈다. 고를 것이 없으니 리그 글·칩을 그리지 않고 시작 연도 칸도 없다 (작업 76 B안)
        [Test]
        public void PublicBuild_RunsOnlyTheVirtualLeague_WithoutLeagueChipsOrStartYear()
        {
            BuildEdition.PublicOverride = true;
            _bootstrap.ShowTitle();
            Assert.That(Title.PackId, Is.EqualTo(LeaguePacks.Fictional));
            Assert.That(Buttons().Any(b => b.name.StartsWith("Pack ")), Is.False, "a single league is not a choice");
            Assert.That(Title.Canvas.GetComponentsInChildren<Text>().Any(t => t.name == "PackTitle"), Is.False);
            Assert.That(Buttons().Any(b => b.name == "YearUp"), Is.False, "the start year is for the real league only");
            Assert.That(UnityHistory.Available, Is.False, "the public build never reads the history data");
        }

        // 작업 76 B안: 리그 시드 칸은 화면에 없다. 시드는 1 고정 (시작 선수단은 늘 같고, 드래프트·트레이드 등은 커리어마다 새로 뽑는다)
        [Test]
        public void Title_HasNoLeagueSeedControl_AndKeepsSeedOne()
        {
            _bootstrap.ShowTitle();

            Assert.That(Buttons().Any(b => b.name == "SeedUp" || b.name == "SeedDown"), Is.False);
            Assert.That(Texts().Any(t => t.Contains("시드")), Is.False);
            Assert.That(Title.Seed, Is.EqualTo(1));
        }

        // 작업 76 B안: 단계 카드 네 장은 2 × 2, 한 장 509 × 259
        [Test]
        public void PlayerSteps_AreLaidOutTwoByTwo()
        {
            _bootstrap.ShowTitle();

            RectTransform[] steps = Enumerable.Range(0, 4)
                .Select(i => Title.Canvas.GetComponentsInChildren<RectTransform>().First(r => r.name == $"Step {i}")).ToArray();
            foreach (RectTransform s in steps)
            {
                Assert.That(s.rect.width, Is.EqualTo(509f).Within(0.5f));
                Assert.That(s.rect.height, Is.EqualTo(259f).Within(0.5f));
            }
            Assert.That(steps[1].anchoredPosition.y, Is.EqualTo(steps[0].anchoredPosition.y).Within(0.5f), "steps 1 and 2 share the top row");
            Assert.That(steps[2].anchoredPosition.x, Is.EqualTo(steps[0].anchoredPosition.x).Within(0.5f), "step 3 sits under step 1");
            Assert.That(steps[0].anchoredPosition.y - steps[2].anchoredPosition.y, Is.EqualTo(259f + 14f).Within(0.5f));
            Assert.That(steps[1].anchoredPosition.x - steps[0].anchoredPosition.x, Is.EqualTo(509f + 14f).Within(0.5f));
        }

        // 작업 76: 타이틀은 육성 모드만 내놓는다 (감독 모드 칸 · 이름 밑 설명 줄 없음). 감독 모드 코드는 남아 PickMode(false)로 열 수 있다
        [Test]
        public void Title_OffersOnlyPlayerMode_WithoutTheTagline()
        {
            _bootstrap.ShowTitle();

            Assert.That(Title.IsPlayerMode, Is.True);
            Assert.That(Buttons().Any(b => b.name == "ModeManager"), Is.False, "manager mode is no longer offered on the title");
            Assert.That(Buttons().Any(b => b.name == "ModePlayer"), Is.False, "with one mode there is nothing to pick");
            Assert.That(Title.Canvas.GetComponentsInChildren<Text>().Any(t => t.name == "Tagline"), Is.False, "no line under the game name");
            Assert.That(Texts().Any(t => t.Contains("감독 모드")), Is.False);
            Assert.That(Find("StartPlayer").interactable, Is.True);
        }

        // 작업 77: 가상 리그는 모두 새로 만든 선수라 시작 연도 칸이 없다. 안에서는 2026 시작
        [Test]
        public void VirtualLeague_HidesTheStartYear_AndStartsIn2026()
        {
            _bootstrap.ShowTitle();
            Assert.That(Buttons().Any(b => b.name == "YearUp"), Is.True, "the real league keeps the start year");

            Find("Pack fictional").onClick.Invoke();

            Assert.That(Buttons().Any(b => b.name == "YearUp" || b.name == "YearDown"), Is.False);
            Assert.That(Texts(), Has.None.EqualTo("시작 연도"));
            Assert.That(Title.StartYear, Is.EqualTo(LeaguePacks.LastYear));
        }

        [Test]
        public void ChangingPack_ClearsTheTeamChoice()
        {
            _bootstrap.ShowTitle();
            Title.PickMode(false);   // 기본은 육성 모드
            Buttons().First(b => b.name.StartsWith("Team ")).onClick.Invoke();
            Assert.That(Title.SelectedTeam, Is.Not.Null);

            Find("Pack fictional").onClick.Invoke();
            Assert.That(Title.PackId, Is.EqualTo("fictional"));
            Assert.That(Title.SelectedTeam, Is.Null);
        }

        [Test]
        public void LoadFromTitle_RestoresTheSavedCareer()
        {
            CareerSession saved = CareerSession.NewCareer(UnityPackLoader.Load("fictional"), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), "", 3, 6);
            for (int i = 0; i < 4; i++) saved.SimulateDay();
            SaveSlots.Save(2, saved);
            _bootstrap.ShowTitle();
            Title.PickMode(false);   // 기본은 육성 모드

            Assert.That(Texts().Any(t => t.StartsWith(saved.Team.Identity.KoreanName)), Is.True, "slot shows the team");
            Find("Load 2").onClick.Invoke();

            Assert.That(_bootstrap.Title == null, Is.True);
            Assert.That(_bootstrap.View.Session.TeamId, Is.EqualTo(saved.TeamId));
            Assert.That(_bootstrap.View.Session.Season.Day, Is.EqualTo(saved.Season.Day));
            Assert.That(_bootstrap.View.Session.Record.Wins, Is.EqualTo(saved.Record.Wins));
        }
    }
}
