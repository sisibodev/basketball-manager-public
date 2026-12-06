using System.Linq;
using Basketball.Sim.Generation;
using Basketball.Sim.Model;
using Basketball.Unity.Career;
using Basketball.Unity.Data;
using Basketball.Unity.Replay;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;

namespace Basketball.Unity.Tests
{
    // 실제 리그 그림은 Resources/RealLeague에서, 패러디 리그 그림은 기존 폴더에서 온다 (실제 리그 팩·그림을 쓰는 테스트는 LeagueArtTests.Real.cs)
    public sealed partial class LeagueArtTests
    {
        private string _before;

        [SetUp]
        public void SetUp() => _before = LeagueArt.Current;

        [TearDown]
        public void TearDown() => LeagueArt.Current = _before;

        [Test]
        public void EveryVirtualTeam_HasItsOwnMarkAndCourt_InTheVirtualLeagueFolder()
        {
            League league = LeagueGenerator.Generate(UnityPackLoader.Load(LeaguePacks.Fictional), new LeagueOptions(0), 1);
            LeagueArt.Current = LeaguePacks.Fictional;
            foreach (Team team in league.Teams)
            {
                string abbr = team.Identity.Abbr;
                Sprite mark = TeamMarks.Of(abbr);
                Sprite court = CourtRenderer.FloorSprite(abbr);
                Assert.That(mark.texture, Is.SameAs(Resources.Load<Texture2D>($"VirtualLeague/TeamMarks/{abbr}")), abbr);
                Assert.That(court.texture, Is.SameAs(Resources.Load<Texture2D>($"VirtualLeague/Courts/{abbr}")), abbr);
                Assert.That(court.rect.width / court.rect.height, Is.EqualTo(CourtLayout.Length / CourtLayout.Width).Within(0.02f), abbr);
            }
        }

        [Test]
        public void RealLeague_WithoutItsArt_FallsBackToTheOtherFolders()
        {
            LeagueArt.Current = LeaguePacks.Real;
            Assert.That(TeamMarks.Of("ZZZ"), Is.Null);
            Assert.That(CourtRenderer.FloorSprite("ZZZ"), Is.Null);
        }

        [TestCase(LeaguePacks.Fictional)]
        [TestCase(LeaguePacks.Parody)]
        public void StartingAVirtualCareer_SelectsThatLeaguesArt(string packId)
        {
            LeagueArt.Current = LeaguePacks.Real;

            CareerSession.NewCareer(UnityPackLoader.Load(packId), UnityRulesLoader.Load(UnityRulesLoader.DefaultRulesId), null, 1, 2, packId);

            Assert.That(LeagueArt.Current, Is.EqualTo(packId));
        }
    }
}
