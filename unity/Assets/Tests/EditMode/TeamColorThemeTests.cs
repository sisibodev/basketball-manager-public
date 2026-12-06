using System.Linq;
using Basketball.Sim.Model;
using Basketball.Unity.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.UI;

namespace Basketball.Unity.Tests
{
    // 팀 색 테마: 바탕 · 메뉴 판은 G안(2026-11-15) 그대로 주 색 밝기를 따라가고, 흰 칸 위 줄만 팀 보조 색.
    // 팀 색 최소 규칙(2026-11-16): 버튼 · 고른 것 · 내 선수 표시 · 강조 숫자 · 짙은 칸 · 글자는 모든 팀이 같은 고정 색(FixedPalette)
    public sealed class TeamColorThemeTests
    {
        private const string Gold = "#F2C14E";
        private const float Tolerance = 0.006f;   // HLS 왕복 오차

        // 실제 리그 팀 색 몇 가지 (data/packs/real.json에서 옮긴 값)
        private static readonly (string abbr, string primary, string secondary)[] Teams =
        {
            ("IND", "#1F2F5A", "#E6B23A"),   // 남색 + 금색
            ("DET", "#1F4E9A", "#C8323A"),   // 파랑 + 빨강
            ("CHI", "#B21E35", "#1A1A1A"),   // 빨강 + 검정 (보조 색이 검정)
            ("ATL", "#A8323A", "#C9C9C9"),   // 빨강 + 은색 (보조 색이 밝다)
            ("BOS", "#1E6B3C", "#D8C28C"),
            ("CHA", "#2A8E9A", "#3B2A6B"),
            ("CLE", "#7A2335", "#E0A93C"),
            ("BKN", "#1A1A1A", "#9A9A9A"),   // 검정 팀
        };

        private GameObject _camera;
        private Canvas _canvas;

        [SetUp]
        public void SetUp()
        {
            _camera = new GameObject("Camera", typeof(Camera));
            _canvas = Ui.Root("Canvas", _camera.GetComponent<Camera>());
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(_canvas.gameObject);
            Object.DestroyImmediate(_camera);
        }

        private static TeamIdentity Team(string primary, string secondary, string abbr = "TST") =>
            new TeamIdentity(abbr, "Test", "Testers", Conference.East, null, null, primary, secondary);

        private static Theme TeamTheme(TeamIdentity team) => ThemeSettings.Resolve(TeamColorTheme.Name, true, team);

        private static Color Hex(string hex) => ThemeCatalog.Hex(hex);

        private static float Lightness(Color c)
        {
            TeamColorTheme.RgbToHls(c, out _, out float l, out _);
            return l;
        }

        // ── 팀 색이 남는 곳: 바탕 · 메뉴 판 · 흰 칸 위 줄 · 팀 주 색 ──

        [Test]
        public void Background_FollowsThePrimaryLightness_WithinTheRange()
        {
            foreach ((string abbr, string primary, string secondary) in Teams.Where(x => x.abbr != "BKN"))
            {
                Theme t = TeamTheme(Team(primary, secondary, abbr));
                float expected = Mathf.Clamp(Lightness(Hex(primary)) * 0.9f, TeamColorTheme.BgMinLightness, TeamColorTheme.BgMaxLightness);

                Assert.That(Lightness(t.Bg), Is.EqualTo(expected).Within(Tolerance), abbr);
                Assert.That(Lightness(t.Bg), Is.InRange(TeamColorTheme.BgMinLightness - Tolerance, TeamColorTheme.BgMaxLightness + Tolerance), abbr);
                Assert.That(Lightness(t.Side), Is.EqualTo(expected * 0.68f).Within(Tolerance), $"{abbr}: menu panel is 0.68 of the background");
            }
        }

        [Test]
        public void NavyAndBlueTeams_NoLongerShareOneBackground()
        {
            Theme navy = TeamTheme(Team("#1F2F5A", "#E6B23A"));
            Theme blue = TeamTheme(Team("#1F4E9A", "#C8323A"));

            Assert.That(Lightness(blue.Bg) - Lightness(navy.Bg), Is.GreaterThan(0.08f), "a navy team gets a darker background than a blue team");
        }

        [TestCase("#1A1A1A", "#9A9A9A")]   // 검정 + 회색 (회색 팀 계산)
        [TestCase("#555555", "#C8102E")]   // 회색 주 색 + 빨간 보조 색 (보조 색상을 빌리는 팀)
        public void GreyAndBlackTeams_KeepTodaysBackground(string primary, string secondary)
        {
            Theme t = TeamTheme(Team(primary, secondary));

            if (primary == "#1A1A1A")
            {
                Assert.That(t.Bg, Is.EqualTo(Hex("#3A3A3A")));
                Assert.That(t.Side, Is.EqualTo(Hex("#141414")));
                return;
            }
            Assert.That(Lightness(t.Bg), Is.EqualTo(0.31f).Within(Tolerance));
            Assert.That(Lightness(t.Side), Is.EqualTo(0.22f).Within(Tolerance));
        }

        [Test]
        public void CardShadow_IsTheFixedBlack35()
        {
            foreach ((string abbr, string primary, string secondary) in Teams)
            {
                Theme t = TeamTheme(Team(primary, secondary, abbr));
                Assert.That(t.ShadowColor, Is.EqualTo(new Color(0f, 0f, 0f, 0.35f)), $"{abbr}: mockup shadow rgba(0,0,0,.35)");
            }
        }

        [Test]
        public void Stripe_IsTheSecondaryColor_ReachingContrastOnTheBackground()
        {
            foreach ((string abbr, string primary, string secondary) in Teams)
            {
                Theme t = TeamTheme(Team(primary, secondary, abbr));
                Color sec = Hex(secondary);

                Assert.That(TeamColorTheme.Contrast(t.Edge, t.Bg), Is.GreaterThanOrEqualTo(TeamColorTheme.ReachContrast), abbr);
                if (TeamColorTheme.Contrast(sec, t.Bg) >= TeamColorTheme.ReachContrast) Assert.That(t.Edge, Is.EqualTo(sec), $"{abbr}: kept as is when it already shows");
                Assert.That(t.Edge, Is.EqualTo(TeamColorTheme.Reach(sec, t.Bg, TeamColorTheme.ReachContrast)), abbr);
            }
        }

        [Test]
        public void TeamMain_KeepsTheTeamsOwnColor_ForBandsAndTheNumberRing()
        {
            foreach ((string abbr, string primary, string secondary) in Teams)
            {
                TeamIdentity team = Team(primary, secondary, abbr);
                Theme t = TeamTheme(team);
                (Color deep, Color main) = ScoreBand.TeamColors(team, t);

                Assert.That(t.TeamMain, Is.EqualTo(main), $"{abbr}: the score band reads the team main color");
                Assert.That(t.TeamDeep, Is.EqualTo(deep), abbr);
            }
            Theme det = TeamTheme(Team("#1F4E9A", "#C8323A"));
            Assert.That(det.TeamMain, Is.Not.EqualTo(Hex(Gold)), "the team main color is not the fixed gold");
            Assert.That(TeamColorTheme.Contrast(det.TeamMain, Color.white), Is.GreaterThanOrEqualTo(4.5f), "white text on the band still reads");
        }

        // ── 고정 색: 모든 팀이 같다 ──

        [Test]
        public void Accents_AreTheFixedGold_ForEveryTeam()
        {
            foreach ((string abbr, string primary, string secondary) in Teams)
            {
                Theme t = TeamTheme(Team(primary, secondary, abbr));

                foreach ((string name, Color c) in new[] { ("Accent", t.Accent), ("Me", t.Me), ("SideSel", t.SideSel), ("MeHi", t.MeHi), ("SideAccent", t.SideAccent), ("Gold", t.Gold) })
                {
                    Assert.That(c, Is.EqualTo(FixedPalette.Gold), $"{abbr}: {name}");
                }
                foreach ((string name, Color c) in new[] { ("OnAccent", t.OnAccent), ("MeOn", t.MeOn), ("SideSelOn", t.SideSelOn), ("OnGold", t.OnGold) })
                {
                    Assert.That(c, Is.EqualTo(FixedPalette.OnGold), $"{abbr}: {name}");
                }
                Assert.That(t.AccentDeep, Is.EqualTo(FixedPalette.GoldShadow), $"{abbr}: main button shadow");
                Assert.That(t.MeHiOn, Is.EqualTo(FixedPalette.Text), $"{abbr}: badge text");
            }
        }

        [Test]
        public void DarkPanels_TextAndRows_AreFixed_ForEveryTeam()
        {
            foreach ((string abbr, string primary, string secondary) in Teams)
            {
                Theme t = TeamTheme(Team(primary, secondary, abbr));

                Assert.That(t.Dark, Is.EqualTo(FixedPalette.Ink), $"{abbr}: dark panels are ink");
                Assert.That(t.DarkCell, Is.EqualTo(FixedPalette.InkCell2), abbr);
                Assert.That(t.SideCard, Is.EqualTo(FixedPalette.Ink), $"{abbr}: money card on the menu is ink");
                Assert.That(t.SideCardLine.a, Is.GreaterThan(0f), abbr);
                Assert.That(t.MeRow, Is.EqualTo(FixedPalette.PickedRow), $"{abbr}: picked / my rows");
                Assert.That(t.Panel, Is.EqualTo(Color.white), abbr);
                Assert.That(t.Panel2, Is.EqualTo(FixedPalette.Soft), abbr);
                Assert.That(t.Line, Is.EqualTo(FixedPalette.SoftLine), abbr);
                Assert.That(t.Line2, Is.EqualTo(FixedPalette.ChipLine), $"{abbr}: unpicked chip border");
                Assert.That(t.Text, Is.EqualTo(FixedPalette.Text), abbr);
                Assert.That(t.Sub, Is.EqualTo(FixedPalette.SubText), abbr);
                Assert.That(t.Good, Is.EqualTo(FixedPalette.Good), abbr);
                Assert.That(t.Bad, Is.EqualTo(FixedPalette.Bad), abbr);
                Assert.That(t.AccentText, Is.EqualTo(FixedPalette.Ink), $"{abbr}: secondary button text");
                Assert.That(t.SecondaryLine, Is.EqualTo(FixedPalette.Ink), $"{abbr}: secondary button border");
                Assert.That(t.Marker, Is.EqualTo(FixedPalette.Ink), abbr);
                Assert.That(t.Disabled, Is.EqualTo(FixedPalette.Disabled), abbr);
                Assert.That(t.OnDisabled, Is.EqualTo(FixedPalette.OnDisabled), abbr);
                Assert.That(t.DisabledShadow, Is.EqualTo(FixedPalette.DisabledShadow), abbr);
                Assert.That(t.TeamMinimal, Is.True, abbr);
            }
        }

        [Test]
        public void Reach_MovesOnlyTheLightness()
        {
            Color bg = Hex("#1F3A70");
            Color c = Hex("#1F4E9A");   // 바탕과 거의 같은 파랑
            Color reached = TeamColorTheme.Reach(c, bg, 2.2f);
            TeamColorTheme.RgbToHls(c, out float h0, out _, out float s0);
            TeamColorTheme.RgbToHls(reached, out float h1, out _, out float s1);

            Assert.That(TeamColorTheme.Contrast(reached, bg), Is.GreaterThanOrEqualTo(2.2f));
            Assert.That(h1, Is.EqualTo(h0).Within(Tolerance));
            Assert.That(s1, Is.EqualTo(s0).Within(Tolerance));
            Assert.That(TeamColorTheme.Reach(Color.white, bg, 2.2f), Is.EqualTo(Color.white), "already visible: unchanged");
        }

        // ── 다른 테마는 예전 그대로 ──

        [TestCase("코트 우드")]
        [TestCase("다크")]
        [TestCase("레트로 중계")]
        public void ThemesWithoutTeamColors_LookAsBefore(string name)
        {
            Theme catalog = ThemeCatalog.Get(name);
            Theme t = ThemeSettings.Resolve(name, true, Team("#1F4E9A", "#C8323A"));

            Assert.That(t.Bg, Is.EqualTo(catalog.Bg));
            Assert.That(t.Side, Is.EqualTo(catalog.Side));
            Assert.That(t.Accent, Is.EqualTo(catalog.Accent));
            Assert.That(t.Me, Is.EqualTo(catalog.Me));
            Assert.That(t.MeOn, Is.EqualTo(catalog.MeOn));
            Assert.That(t.Edge.a, Is.Zero, "no secondary stripes");
            Assert.That(t.SideSel, Is.EqualTo(catalog.Accent), "picked menu keeps the accent");
            Assert.That(t.SideSelOn, Is.EqualTo(catalog.OnAccent));
            Assert.That(t.MeHi, Is.EqualTo(catalog.Me), "badges and money keep gold");
            Assert.That(t.MeHiOn, Is.EqualTo(catalog.MeOn));
            // 새 토큰은 예전에 그 자리에 쓰던 값
            Assert.That(t.TeamMain, Is.EqualTo(catalog.Accent));
            Assert.That(t.TeamDeep, Is.EqualTo(catalog.AccentDeep));
            Assert.That(t.Dark, Is.EqualTo(catalog.Side), "dark panels keep the menu color");
            Assert.That(t.DarkCell, Is.EqualTo(catalog.SideActive));
            Assert.That(t.SideCard, Is.EqualTo(catalog.SideActive));
            Assert.That(t.SideCardLine.a, Is.Zero);
            Assert.That(t.SecondaryLine, Is.EqualTo(catalog.Accent));
            Assert.That(t.Marker, Is.EqualTo(catalog.Accent));
            Assert.That(t.Disabled.a, Is.Zero, "disabled buttons keep the faded look");
            Assert.That(t.TeamMinimal, Is.False);
        }

        [Test]
        public void TeamColorWithoutATeam_HasNoStripes()
        {
            Theme t = ThemeSettings.Resolve(TeamColorTheme.Name, true, null);

            Assert.That(t.Edge.a, Is.Zero);
            Assert.That(t.Me, Is.EqualTo(Hex(Gold)));
            Assert.That(t.TeamMinimal, Is.False, "no team: the base wood colors");
        }

        // ── 칸 · 버튼 그리기 ──

        [Test]
        public void Card_DrawsTheTopStripe_OnlyOnLightCardsInTeamThemes()
        {
            Theme team = TeamTheme(Team("#1F4E9A", "#C8323A"));
            Theme wood = ThemeSettings.Resolve("코트 우드", true, Team("#1F4E9A", "#C8323A"));

            Image card = Ui.Card(_canvas.transform, "TeamCard", 0f, 0f, 300f, 200f, team);
            Image plain = Ui.Card(_canvas.transform, "WoodCard", 0f, 0f, 300f, 200f, wood);
            Image band = Ui.Card(_canvas.transform, "BandCard", 0f, 0f, 300f, 96f, team, edge: false);
            Image dark = Ui.Card(_canvas.transform, "DarkCard", 0f, 0f, 300f, 200f, team, team.Dark);

            Image edge = card.transform.Find("Edge").GetComponent<Image>();
            Assert.That(edge.color, Is.EqualTo(team.Edge));
            Assert.That(edge.rectTransform.anchoredPosition.y, Is.Zero, "at the top edge");
            Assert.That(card.transform.Find("EdgeCover").GetComponent<Image>().color, Is.EqualTo(card.color), "covered with the card color 5px below");
            Assert.That(plain.transform.Find("Edge"), Is.Null);
            Assert.That(band.transform.Find("Edge"), Is.Null);
            Assert.That(dark.transform.Find("Edge"), Is.Null, "no stripe on ink panels");
            Assert.That(dark.color, Is.EqualTo(FixedPalette.Ink));
        }

        [Test]
        public void Dialog_HasAnInkHead_AndNoStripe()
        {
            Theme team = TeamTheme(Team("#1F4E9A", "#C8323A"));

            RectTransform body = Kit.Dialog(_canvas.transform, "Dlg", 600f, 400f, "알림", team);
            Transform window = body.parent;

            Assert.That(window.Find("Head").GetComponent<Image>().color, Is.EqualTo(FixedPalette.Ink));
            Assert.That(window.GetComponentsInChildren<Transform>().Any(x => x.name == "Edge"), Is.False);
        }

        [Test]
        public void Tabs_SitInAnInkTray_WithTheGoldPick()
        {
            Theme team = TeamTheme(Team("#1F4E9A", "#C8323A"));

            Kit.Tabs(_canvas.transform, "Tabs", 0f, 0f, new[] { "가", "나" }, 0, team, _ => { });
            Transform bar = _canvas.transform.Find("Tabs");

            Assert.That(bar.GetComponent<Image>().color, Is.EqualTo(FixedPalette.Ink));
            Assert.That(bar.Find("Tab 가").GetComponent<Image>().color, Is.EqualTo(FixedPalette.Gold));
        }

        [Test]
        public void DisabledButton_IsGrey_AndShowsTheShortfallOnHover()
        {
            Theme team = TeamTheme(Team("#1F4E9A", "#C8323A"));

            Button on = Kit.Primary(_canvas.transform, "On", "사기", 0f, 0f, 200f, 50f, team, () => { });
            Button off = Kit.Primary(_canvas.transform, "Off", "사기", 0f, 60f, 200f, 50f, team, () => { }, interactable: false);
            HoverTip tip = Kit.Tip(off.targetGraphic, "$1.00M 부족", team);

            Assert.That(on.targetGraphic.color, Is.EqualTo(FixedPalette.Gold), "main buttons are gold");
            Assert.That(off.interactable, Is.False);
            Assert.That(off.targetGraphic.color, Is.EqualTo(FixedPalette.Disabled), "same shape, grey fill");
            Assert.That(off.colors.disabledColor, Is.EqualTo(Color.white), "not faded on top of the grey");
            Assert.That(off.GetComponentInChildren<Text>().color, Is.EqualTo(FixedPalette.OnDisabled));
            Assert.That(off.targetGraphic.GetComponent<Shadow>().effectColor, Is.EqualTo(FixedPalette.DisabledShadow));
            Assert.That(off.GetComponentInChildren<Text>().text, Is.EqualTo("사기"), "no shortfall text on the button");

            Assert.That(tip.Shown, Is.False, "hidden until hovered");
            tip.OnPointerEnter(null);
            Assert.That(tip.Shown, Is.True);
            Assert.That(tip.Target.GetComponentInChildren<Text>().text, Is.EqualTo("$1.00M 부족"));
            Assert.That(tip.Target.GetComponent<Canvas>().overrideSorting, Is.True, "drawn above the cards next to it");
            RectTransform tipRt = (RectTransform)tip.Target.transform;
            Assert.That(-tipRt.anchoredPosition.y, Is.GreaterThanOrEqualTo(50f), "below the button");
            Assert.That(tipRt.anchoredPosition.x + tipRt.sizeDelta.x, Is.EqualTo(200f).Within(0.01f), "right edges line up");
            tip.OnPointerExit(null);
            Assert.That(tip.Shown, Is.False);
        }

        [Test]
        public void DisabledButton_InOtherThemes_KeepsTheFadedLook()
        {
            Theme wood = ThemeSettings.Resolve("코트 우드", true, Team("#1F4E9A", "#C8323A"));

            Button off = Kit.Primary(_canvas.transform, "Off", "사기", 0f, 0f, 200f, 50f, wood, () => { }, interactable: false);

            Assert.That(off.targetGraphic.color, Is.EqualTo(wood.Accent));
            Assert.That(off.colors.disabledColor.a, Is.LessThan(1f));
        }

        [Test]
        public void ScoreBand_EndsInTheSecondaryColor_AtTheSlant()
        {
            TeamIdentity left = Team("#1F4E9A", "#C8323A", "TSA");
            TeamIdentity right = Team("#B21E35", "#1A1A1A", "TSB");
            Theme t = TeamTheme(left);
            var l = new ScoreBand.Side { Team = left, Name = "디트로이트", Record = "6승 2패", Score = "20" };
            var r = new ScoreBand.Side { Team = right, Name = "시카고", Record = "6승 2패", Score = "28" };

            Image card = ScoreBand.Draw(_canvas.transform, 0f, 0f, 1400f, l, r, "1쿼터 03:03", "공격 제한 23", t);

            foreach ((string side, TeamIdentity team) in new[] { ("Left", left), ("Right", right) })
            {
                (Color deep, Color main) = ScoreBand.TeamColors(team, t);
                Color secondary = Hex(team.SecondaryColor);
                var outer = card.transform.Find($"{side} BandOuter").GetComponent<SlantGraphic>();
                var inner = card.transform.Find($"{side} Band").GetComponent<SlantGraphic>();

                Assert.That(main, Is.Not.EqualTo(FixedPalette.Gold), $"{side}: the band keeps the team color");
                Assert.That(outer.From, Is.EqualTo(deep), $"{side}: outer end deep main color");
                Assert.That(outer.To, Is.EqualTo(main), $"{side}: main color at 55%");
                Assert.That(inner.From, Is.EqualTo(main), side);
                Assert.That(inner.To, Is.EqualTo(secondary), $"{side}: secondary at the slant end");
                Assert.That(inner.Slant, Is.EqualTo(ScoreBand.Slant), side);

                Color s0 = card.transform.Find($"{side} Stripe 0").GetComponent<StripeGraphic>().color;
                Color s1 = card.transform.Find($"{side} Stripe 1").GetComponent<StripeGraphic>().color;
                Assert.That(new Color(s0.r, s0.g, s0.b), Is.EqualTo(secondary), side);
                Assert.That(s0.a, Is.EqualTo(1f), side);
                Assert.That(new Color(s1.r, s1.g, s1.b), Is.EqualTo(secondary), side);
                Assert.That(s1.a, Is.EqualTo(0.5f), side);
            }
            Assert.That(card.transform.Find("Edge"), Is.Null, "no top stripe on the score band");
        }
    }
}
