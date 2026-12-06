using System.Collections.Generic;
using System.IO;
using System.Linq;
using Basketball.Sim.Model;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 올루키 팀 (작업 목록 68, 시안 P68StepFirst · P68StepSecond · P68StepNone · P68SummaryA · P68Career):
    // 시상식 신인상 다음 단계(화면 폭 카드 한 장), 모아 보기 오른쪽 열, 커리어 기록 꼬리표와 기록 · 수상 한 줄. 명예의 전당에는 없다
    public sealed class AllRookieUiTests
    {
        private const int Games = 20;
        private string _root;
        private Camera _camera;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bb-allrookie-" + System.Guid.NewGuid().ToString("N"));
            SaveSlots.Root = _root;
            _camera = new GameObject("Camera").AddComponent<Camera>();
        }

        [TearDown]
        public void TearDown()
        {
            SaveSlots.Root = null;
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
            foreach (GameObject go in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(g => g.transform.parent == null).ToList())
            {
                Object.DestroyImmediate(go);
            }
        }

        private static string[] Names(Component root) => root.GetComponentsInChildren<Transform>(true).Select(t => t.name).ToArray();
        private static string[] Texts(Component root) => root.GetComponentsInChildren<Text>(true).Select(t => t.text).ToArray();

        // 시상식 상 목록에서 올루키 팀의 순위를 바꿔, 내 선수를 rank 자리(0부터)에 넣는다
        private static IReadOnlyList<SeasonAward> WithMeAt(PlayerCareerSession p, int rank)
        {
            IReadOnlyList<SeasonAward> awards = p.PendingAwards;
            SeasonAward all = awards.Single(a => a.Kind == AwardKind.AllRookie);
            PlayerSeasonLine line = p.Season.RegularSeasonStats.All.First(l => l.Player.Id == p.MyId);
            List<AwardVote> top = all.Top.Where(v => v.Player.Id != p.MyId).ToList();
            while (top.Count < rank) top.Add(top[top.Count - 1]);
            top.Insert(rank, new AwardVote(p.Me, line, top.Count > rank ? top[rank].Score : 0, 0));
            return awards.Select(a => a.Kind == AwardKind.AllRookie ? new SeasonAward(AwardKind.AllRookie, top) : a).ToList();
        }

        private AwardsCeremony Open(PlayerCareerSession p, IReadOnlyList<SeasonAward> awards)
        {
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            return AwardsCeremony.Open(shell.Canvas.transform, p.Season, awards, p.MyId, "시즌 1 시상식", "정규 시즌 종료", "확인", () => { });
        }

        [Test]
        public void Ceremony_HasTheAllRookieStep_AfterTheRookieAward_AsOneWideCard()
        {
            PlayerCareerSession p = TestCareers.AtPlayoffs(1, Games);
            Assert.That(p.PendingAwards.Select(a => a.Kind), Is.EqualTo(SeasonAwards.CeremonyKinds));
            AwardsCeremony c = Open(p, p.PendingAwards);
            int step = SeasonAwards.CeremonyKinds.ToList().IndexOf(AwardKind.AllRookie);
            Assert.That(Texts(c), Does.Contain("올루키 팀"), "the pill row has six awards");

            c.Go(step);
            Assert.That(c.InShow, Is.False, "the card shows directly, no spotlight");
            string[] names = Names(c);
            Assert.That(names, Does.Contain("AllRookieCard"));
            Assert.That(names, Does.Not.Contain("Votes"));
            Assert.That(names, Does.Not.Contain("AwardCard"));
            int teams = Mathf.Min(10, p.PendingAwards[step].Top.Count);
            Assert.That(names.Count(n => n.StartsWith("RookieCard ")), Is.EqualTo(teams));
            Assert.That(Texts(c), Does.Contain("ALL-ROOKIE TEAM"));
            Assert.That(Texts(c).Any(t => t.StartsWith("신인 = ")), Is.True, "the rule footnote");
            Button next = c.GetComponentsInChildren<Button>().First(b => b.name == "AwardNext");
            Assert.That(next.GetComponentInChildren<Text>().text, Is.EqualTo("다음 상"));
            c.Advance(5f);
            Assert.That(c.GetComponentsInChildren<CanvasGroup>(true).First(g => g.name == "AllRookieCard").alpha, Is.EqualTo(1f));
        }

        [TestCase(1, "내 선수 · 올루키 1군", "1군에 뽑혔습니다")]
        [TestCase(6, "내 선수 · 올루키 2군", "2군에 뽑혔습니다")]
        [TestCase(11, "내 선수 12위", "들지 못했습니다")]
        public void AllRookieStep_ShowsMyPlayersStatus(int rank, string tag, string line)
        {
            PlayerCareerSession p = TestCareers.AtPlayoffs(1, Games);
            IReadOnlyList<SeasonAward> awards = WithMeAt(p, rank);
            AwardsCeremony c = Open(p, awards);
            c.Go(SeasonAwards.CeremonyKinds.ToList().IndexOf(AwardKind.AllRookie));

            string[] texts = Texts(c);
            Assert.That(texts, Does.Contain(tag));
            Assert.That(texts.Any(t => t.StartsWith(p.Me.KoreanName) && t.EndsWith(line)), Is.True);
            Assert.That(Names(c).Contains("RookieMine"), Is.EqualTo(rank < 10), "my card gets the gold frame");
        }

        [Test]
        public void Summary_PutsTheAllRookieColumnOnTheRight_PlanA()
        {
            PlayerCareerSession p = TestCareers.AtPlayoffs(1, Games);
            AwardsCeremony c = Open(p, WithMeAt(p, 0));
            c.ShowAll();

            RectTransform col = c.GetComponentsInChildren<RectTransform>(true).Single(t => t.name == "AllRookieColumn");
            Assert.That(col.anchoredPosition.x, Is.EqualTo(1378f).Within(0.5f));
            Assert.That(col.sizeDelta.x, Is.EqualTo(462f).Within(0.5f));
            RectTransform[] cards = c.GetComponentsInChildren<RectTransform>(true).Where(t => t.name.StartsWith("Summary ")).ToArray();
            Assert.That(cards.Length, Is.EqualTo(SeasonAwards.RegularKinds.Count), "five award cards plus the column");
            Assert.That(cards.Max(t => t.sizeDelta.x), Is.EqualTo(440f).Within(0.5f), "the MVP column is narrower");
            Assert.That(cards.Min(t => t.sizeDelta.x), Is.EqualTo(402f).Within(0.5f));
            Assert.That(Names(c).Count(n => n.StartsWith("RookieRow ")), Is.EqualTo(Mathf.Min(10, p.PendingAwards.Single(a => a.Kind == AwardKind.AllRookie).Top.Count)));
            Assert.That(Names(c), Does.Contain("RookieRowMine"));
        }

        [Test]
        public void SeeingTheCeremony_KeepsMyAllRookieTeam_NotAsAnAwardWin()
        {
            PlayerCareerSession p = TestCareers.AtPlayoffs(1, Games);
            IReadOnlyList<SeasonAward> awards = WithMeAt(p, 0);
            p.SeeAwards(awards);

            Assert.That(p.Data.Awards, Does.Contain("시즌 1 올루키 1군"));
            Assert.That(p.Data.Awards, Does.Not.Contain("시즌 1 올루키 팀"), "leading the all-rookie list is not an award win");
        }

        [Test]
        public void CareerRecord_ShowsTheTagAndTheAwardLine()
        {
            PlayerCareerSession p = TestCareers.AtPlayoffs(1, Games);
            p.Data.Awards.Add("시즌 1 올루키 2군");
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.CareerRecord);
            ((CareerRecordPage)shell.PageOf(Page.CareerRecord)).PickTab(1);

            string[] names = Names(shell.Canvas), texts = Texts(shell.Canvas);
            Assert.That(names, Does.Contain("AllRookieTag 0"));
            Assert.That(names, Does.Contain("AllRookieAward"));
            Assert.That(texts, Does.Contain("올루키 2군"));
            Assert.That(texts, Does.Contain("2군"));
            Assert.That(texts, Does.Not.Contain("시즌 1 올루키 2군"), "folded into its own row");
        }

        // 긴 이름 · 긴 팀 이름도 한 줄 칸을 넘치지 않는다 (단계 세 경우 · 모아 보기 · 커리어 기록)
        [Test]
        public void AllRookieScreens_HaveNoSpillingText()
        {
            PlayerCareerSession p = TestCareers.AtPlayoffs(1, Games);
            var problems = new List<string>();
            int step = SeasonAwards.CeremonyKinds.ToList().IndexOf(AwardKind.AllRookie);
            foreach (int rank in new[] { 1, 6, 11 })
            {
                AwardsCeremony c = Open(p, WithMeAt(p, rank));
                c.Go(step);
                c.Advance(5f);
                problems.AddRange(TextOverflowTests.Overflows(c, $"step {rank}"));
                c.ShowAll();
                problems.AddRange(TextOverflowTests.Overflows(c, $"summary {rank}"));
                Object.DestroyImmediate(c.gameObject);
            }
            p.Data.Awards.Add("시즌 1 올루키 1군");
            p.Data.Awards.Add("시즌 1 올스타");
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.Navigate(Page.CareerRecord);
            ((CareerRecordPage)shell.PageOf(Page.CareerRecord)).PickTab(1);
            problems.AddRange(TextOverflowTests.Overflows(shell.Canvas, "career"));
            Assert.That(problems, Is.Empty, string.Join("\n", problems));
        }

        [Test]
        public void Marks_ReadTheSeasonLabels()
        {
            string[] awards = { "시즌 1 올루키 1군", "시즌 4 MVP" };
            Assert.That(AllRookieMarks.TeamOf(awards, 1), Is.EqualTo(1));
            Assert.That(AllRookieMarks.TeamOf(awards, 2), Is.EqualTo(0));
            Assert.That(AllRookieMarks.IsAllRookie(awards[0]), Is.True);
            Assert.That(AllRookieMarks.IsAllRookie(awards[1]), Is.False);
            Assert.That(AllRookieMarks.Lines(awards), Is.EqualTo(new[] { "올루키 1군 (시즌 1)" }));
            Assert.That(AllRookieMarks.Label(2, 3), Is.EqualTo("시즌 3 올루키 2군"));
        }
    }
}
