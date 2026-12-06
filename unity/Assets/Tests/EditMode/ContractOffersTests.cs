using System.Linq;
using Basketball.Sim.Finance;
using Basketball.Sim.Game;
using Basketball.Sim.Model;
using Basketball.Sim.Offseasons;
using Basketball.Sim.PlayerMode;
using Basketball.Sim.Seasons;
using Basketball.Unity.Data;
using Basketball.Unity.PlayerMode;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 계약 오퍼 비교: 계약이 끝나는 시즌을 마치면 오퍼 화면이 뜨고, 고른 팀과 계약한다. 보유 자금에 연봉·보너스가 들어온다. 등번호 양보
    public sealed class ContractOffersTests
    {
        private const int Games = 20;
        private Camera _camera;

        [SetUp]
        public void SetUp() => _camera = new GameObject("Camera").AddComponent<Camera>();

        [TearDown]
        public void TearDown()
        {
            JerseyNumbers.ClearPins();
            var roots = Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(g => g.transform.parent == null)
                .ToList();
            foreach (GameObject go in roots) Object.DestroyImmediate(go);
        }

        // 계약이 이번 시즌으로 끝나는 커리어: 2라운드 신인(2년 계약)으로 두 시즌을 끝까지 진행.
        // 여섯 테스트가 똑같이 찾으므로 한 번만 굴리고 복사본을 쓴다 (TestCareers)
        private static PlayerCareerSession EndingCareer() => TestCareers.Get("contract offers ending career", FindEndingCareer);

        private static PlayerCareerSession FindEndingCareer()
        {
            for (ulong seed = 1; seed <= 40; seed++)
            {
                PlayerCareerSession p = PlayerCareerSession.NewCareer(UnityPackLoader.Load(LeaguePacks.Parody), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId),
                    new MyPlayerSpec("", "강도윤", Position.SG, PlayerBuild.Shooter, 195), 7, seed, Games);
                if (p.League.Contracts.Of(p.MyId).YearsRemaining > 2) continue;
                for (int season = 0; season < 3; season++)
                {
                    while (!p.IsFinished) p.SimulateDay();
                    p.SeeAwards(p.PendingAwards);
                    p.SeeAwards(p.PendingAwards);
                    if (p.ContractEnding) return p;
                    if (p.FinishSeason()) break;
                }
            }
            Assert.Inconclusive("no short rookie contract found");
            return null;
        }

        [Test]
        public void EndingContract_OpensTheOfferPage_AndTheChosenTeamSigns()
        {
            PlayerCareerSession p = EndingCareer();
            Assert.That(p.ContractEnding, Is.True);
            Assert.That(p.ContractOffers.Count, Is.EqualTo(1 + MyContractOffers.OtherTeams));
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.PlayerFinishSeason();
            Assert.That(shell.Current, Is.EqualTo(Page.ContractOffers), "offers come before the offseason");
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Count(t => t.name.StartsWith("Offer ")), Is.EqualTo(p.ContractOffers.Count));
            Assert.That(shell.Canvas.GetComponentsInChildren<Text>().Any(t => t.text == "소속팀"), Is.True);

            var page = (ContractOffersPage)shell.PageOf(Page.ContractOffers);
            page.ShowRoster(1);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "OfferRoster"), Is.True);
            Assert.That(shell.Canvas.GetComponentsInChildren<Text>().Any(t => t.text.Contains("내 자리")), Is.True);
            page.ShowRoster(1);
            Assert.That(shell.Canvas.GetComponentsInChildren<Transform>().Any(t => t.name == "OfferRoster"), Is.False);
            MyContractOffer pick = p.ContractOffers[3];
            long before = p.Data.Money;
            (long salary, long bonus) = MyContractOffers.SeasonIncome(p.Season, p.MyId, p.IsRookie);
            page.Pick(3);
            page.Sign(false);

            Assert.That(shell.Current, Is.EqualTo(Page.DraftResults), "the offseason news (draft first) comes before the new season");
            Assert.That(p.TeamId, Is.EqualTo(pick.TeamId));
            Assert.That(p.League.Contracts.Of(p.MyId).CurrentSalary, Is.EqualTo(pick.FirstYear));
            Assert.That(p.Data.Money, Is.EqualTo(before + salary + bonus), "the season's salary and bonuses are paid");
            Assert.That(p.ContractEnding, Is.False);
        }

        [Test]
        public void EveryOffer_ShowsThatTeamsStyle_AndWhatItGrows()
        {
            PlayerCareerSession p = EndingCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.PlayerFinishSeason();

            Text[] texts = shell.Canvas.GetComponentsInChildren<Text>();
            Assert.That(texts.Any(t => t.text == "팀 기조"), Is.True);
            foreach (MyContractOffer offer in p.ContractOffers)
            {
                TacticCardId style = p.Season.StyleOf(offer.TeamId);
                Assert.That(texts.Any(t => t.name == "Style" && t.text == PlayerLabels.StyleName(style)), Is.True, $"team {offer.TeamId}");
                Assert.That(texts.Any(t => t.name == "StyleGrowth" && t.text == $"{ContractOffersPage.StyleGrowth(style)} 성장"), Is.True, $"team {offer.TeamId}");
            }
        }

        // 오퍼 팀 선수단은 다음 시즌 종합으로 보인다 (90이 내년에 88이면 "88 (-2)"). 계약하고 새 시즌이 되면 정말 그 값이다
        [Test]
        public void OfferRoster_ShowsNextSeasonOverall_ThatTheOffseasonMakesTrue()
        {
            PlayerCareerSession p = EndingCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.PlayerFinishSeason();
            var page = (ContractOffersPage)shell.PageOf(Page.ContractOffers);
            Team team = p.League.Teams[p.ContractOffers[1].TeamId];
            var next = team.Roster.Where(x => x.Id != p.MyId).ToDictionary(x => x.Id, x => p.NextSeason(x).DisplayOvr);
            Assert.That(next.Any(kv => kv.Value != p.League.FindPlayer(kv.Key).DisplayOvr), Is.True, "someone grows or declines");

            page.ShowRoster(1);
            Text[] texts = shell.Canvas.GetComponentsInChildren<Text>();
            foreach (int id in next.Keys)
            {
                Text ovr = texts.FirstOrDefault(t => t.name == $"Ovr {id}");
                if (ovr == null) continue;   // 줄 수가 넘친 선수
                Assert.That(ovr.text, Does.StartWith(next[id].ToString()));
                Assert.That(ovr.text.Contains("("), Is.EqualTo(next[id] != p.League.FindPlayer(id).DisplayOvr));
            }

            page.Sign(true);
            foreach (int id in next.Keys)
            {
                Player now = p.League.FindPlayer(id);
                if (now != null) Assert.That(now.DisplayOvr, Is.EqualTo(next[id]), $"player {id}");
            }
        }

        [Test]
        public void ChoosingAnOffer_ShowsThatTeamsStyle_InTheChosenLine()
        {
            PlayerCareerSession p = EndingCareer();
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.PlayerFinishSeason();

            ((ContractOffersPage)shell.PageOf(Page.ContractOffers)).Pick(2);

            string name = PlayerLabels.StyleName(p.Season.StyleOf(p.ContractOffers[2].TeamId));
            Assert.That(shell.Canvas.GetComponentsInChildren<Text>().Single(t => t.name == "ChosenStyle").text, Does.Contain(name));
        }

        [Test]
        public void Staying_SignsWithTheOwnTeam()
        {
            PlayerCareerSession p = EndingCareer();
            int own = p.TeamId;
            Shell shell = Shell.BuildPlayer(_camera, p, PlayerModeTests.Pages());
            shell.PlayerFinishSeason();
            ((ContractOffersPage)shell.PageOf(Page.ContractOffers)).Sign(true);
            Assert.That(p.TeamId, Is.EqualTo(own));
            Assert.That(p.League.Contracts.Of(p.MyId).YearsRemaining, Is.GreaterThan(1));
        }

        // 등번호는 OVR이 아니라 명성(업적)으로 지킨다: OVR이 나보다 높은 동료도 내 업적이 많으면 양보한다 (2026-11-15)
        [Test]
        public void LessDecoratedTeammate_GivesUpMyNumber_EvenWithHigherOvr_MoreDecoratedOneKeepsIt()
        {
            PlayerCareerSession p = EndingCareer();
            Team team = p.Team;
            var others = JerseyNumbers.Assign(team.Roster.Where(x => x.Id != p.MyId));
            Player holder = team.Roster.Where(x => x.Id != p.MyId).OrderByDescending(x => x.Ovr).First();
            p.Data.Jersey = others[holder.Id];

            p.League.Careers[p.MyId] = new CareerPeak { PlayerId = p.MyId, Mvps = 3 };
            p.League.Careers[holder.Id] = new CareerPeak { PlayerId = holder.Id };
            Assert.That(p.JerseyTaken, Is.False, "my MVPs outrank his overall");
            Assert.That(p.JerseyHolderIn(team).Id, Is.EqualTo(holder.Id));
            Assert.That(ContractOffersPage.JerseyNote(p, team, false), Does.Contain("양보"));

            p.League.Careers[holder.Id] = new CareerPeak { PlayerId = holder.Id, Mvps = 3, Titles = 2 };
            Assert.That(p.JerseyTaken, Is.True, "a more decorated teammate keeps it");
            Assert.That(ContractOffersPage.JerseyNote(p, team, false), Is.EqualTo("새 번호 필요"));
        }
    }
}
