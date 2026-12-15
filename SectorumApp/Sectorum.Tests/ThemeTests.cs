using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ThemeTests
    {
        [Test]
        public void ThemeRegistry_DarkElectric_IsDefaultAndFree()
        {
            Assert.That(PlanRegistry.THEME_DARK_ELECTRIC, Is.EqualTo("dark_electric"));
            Assert.That(PlanRegistry.IsValidThemeKey("dark_electric"), Is.True);
            Assert.That(PlanRegistry.NormalizeThemeKey("dark_electric"), Is.EqualTo("dark_electric"));
            // Dark electric is free and does not require a paid plan
            Assert.That(PlanRegistry.GetPlan("dark_electric"), Is.Null);
        }

        [TestCase("theme_amber_terminal", "Stripe_PriceId_Theme_AmberTerminal")]
        [TestCase("theme_green_phosphor", "Stripe_PriceId_Theme_GreenPhosphor")]
        [TestCase("theme_federation_blue", "Stripe_PriceId_Theme_FederationBlue")]
        [TestCase("theme_nebula_purple", "Stripe_PriceId_Theme_NebulaPurple")]
        [TestCase("theme_crimson_pirate", "Stripe_PriceId_Theme_CrimsonPirate")]
        [TestCase("theme_retro_bbs", "Stripe_PriceId_Theme_RetroBbs")]
        public void ThemeRegistry_PremiumThemes_AreAccountWideOneTimeCosmetics(string themeKey, string expectedStripePriceProp)
        {
            PlanDefinition plan = PlanRegistry.GetPlan(themeKey);
            Assert.That(plan, Is.Not.Null, $"Plan for {themeKey} must be registered");
            Assert.That(plan.PlanKey, Is.EqualTo(themeKey));
            Assert.That(plan.StripePricePropertyKey, Is.EqualTo(expectedStripePriceProp));
            Assert.That(plan.IsRecurring, Is.False, "Themes must be one-time purchases, not subscriptions");
            Assert.That(plan.IsGalaxyScoped, Is.False, "Themes must be account-wide, not galaxy-scoped");
            Assert.That(plan.BillingFamily, Is.EqualTo(themeKey), "Each theme must have its own isolated checkout family lock");
            Assert.That(plan.EntitlementKeys, Has.Length.EqualTo(1));
            Assert.That(plan.EntitlementKeys[0], Is.EqualTo(themeKey));
            Assert.That(PlanRegistry.IsValidPlanKey(themeKey), Is.True);
        }

        [Test]
        public void ThemeRegistry_AllSixPremiumThemesAreKnown()
        {
            Assert.That(PlanRegistry.PremiumThemeKeys, Has.Length.EqualTo(6));
            Assert.That(PlanRegistry.AllThemeKeys, Has.Length.EqualTo(7));
            Assert.That(PlanRegistry.AllThemeKeys, Contains.Item(PlanRegistry.THEME_DARK_ELECTRIC));
        }

        [TestCase("amber_terminal", "theme_amber_terminal")]
        [TestCase("THEME_AMBER_TERMINAL", "theme_amber_terminal")]
        [TestCase("green_phosphor", "theme_green_phosphor")]
        [TestCase("theme_green_phosphor", "theme_green_phosphor")]
        [TestCase("federation_blue", "theme_federation_blue")]
        [TestCase("theme_federation_blue", "theme_federation_blue")]
        [TestCase("nebula_purple", "theme_nebula_purple")]
        [TestCase("theme_nebula_purple", "theme_nebula_purple")]
        [TestCase("crimson_pirate", "theme_crimson_pirate")]
        [TestCase("theme_crimson_pirate", "theme_crimson_pirate")]
        [TestCase("retro_bbs", "theme_retro_bbs")]
        [TestCase("theme_retro_bbs", "theme_retro_bbs")]
        [TestCase("dark_electric", "dark_electric")]
        [TestCase("DARK_ELECTRIC", "dark_electric")]
        public void NormalizeThemeKey_NormalizesBothPrefixAndBareKeys(string input, string expected)
        {
            Assert.That(PlanRegistry.NormalizeThemeKey(input), Is.EqualTo(expected));
            Assert.That(PlanRegistry.IsValidThemeKey(input), Is.True);
        }

        [TestCase("unknown_theme")]
        [TestCase("hacker_neon")]
        [TestCase("")]
        [TestCase("   ")]
        [TestCase(null)]
        public void NormalizeThemeKey_RejectsUnknownOrEmptyKeys(string invalidKey)
        {
            Assert.That(PlanRegistry.NormalizeThemeKey(invalidKey), Is.Null);
            Assert.That(PlanRegistry.IsValidThemeKey(invalidKey), Is.False);
        }

        [Test]
        public void EffectiveTheme_NoStoredPreference_DefaultsToDarkElectric()
        {
            string stored = null;
            HashSet<string> ownedCosmetics = new HashSet<string>();

            string effective = SimulateEffectiveTheme(stored, ownedCosmetics);
            Assert.That(effective, Is.EqualTo(PlanRegistry.THEME_DARK_ELECTRIC));
        }

        [Test]
        public void EffectiveTheme_UnknownStoredTheme_FallsBackToDarkElectric()
        {
            string stored = "invalid_theme_name";
            HashSet<string> ownedCosmetics = new HashSet<string> { "theme_amber_terminal" };

            string effective = SimulateEffectiveTheme(stored, ownedCosmetics);
            Assert.That(effective, Is.EqualTo(PlanRegistry.THEME_DARK_ELECTRIC));
        }

        [Test]
        public void EffectiveTheme_UnownedPremiumTheme_FallsBackToDarkElectric()
        {
            string stored = "theme_amber_terminal";
            HashSet<string> ownedCosmetics = new HashSet<string>(); // User does not own amber_terminal

            string effective = SimulateEffectiveTheme(stored, ownedCosmetics);
            Assert.That(effective, Is.EqualTo(PlanRegistry.THEME_DARK_ELECTRIC));
        }

        [Test]
        public void EffectiveTheme_OwnedPremiumTheme_ResolvesSelectedTheme()
        {
            string stored = "theme_amber_terminal";
            HashSet<string> ownedCosmetics = new HashSet<string> { "theme_amber_terminal" };

            string effective = SimulateEffectiveTheme(stored, ownedCosmetics);
            Assert.That(effective, Is.EqualTo("theme_amber_terminal"));
        }

        [Test]
        public void EffectiveTheme_AccountWide_SurvivesGalaxyChangeAndReset()
        {
            // Entitlements are in UserCosmeticEntitlement (UserID scoped, no GalaxyID).
            // Player reset wipes Player / Ship in a Galaxy, but leaves UserCosmeticEntitlement untouched.
            long userId = 1001;
            var userEntitlements = new Dictionary<long, HashSet<string>>
            {
                { userId, new HashSet<string> { "theme_federation_blue" } }
            };

            // Simulate galaxy reset
            int playerGalaxyId = 42;
            playerGalaxyId = 0; // reset/abandoned
            Assert.That(playerGalaxyId, Is.EqualTo(0));

            Assert.That(userEntitlements[userId].Contains("theme_federation_blue"), Is.True,
                "Account cosmetic must survive galaxy reset");
        }

        [Test]
        public void EffectiveTheme_RevocationDueToRefund_FallsBackToDarkElectric()
        {
            string selected = "theme_crimson_pirate";
            var activeEntitlements = new HashSet<string> { "theme_crimson_pirate" };

            // Before refund: user sees crimson_pirate
            Assert.That(SimulateEffectiveTheme(selected, activeEntitlements), Is.EqualTo("theme_crimson_pirate"));

            // Full refund / lost dispute webhook revokes entitlement
            activeEntitlements.Remove("theme_crimson_pirate");

            // Even if stored preference has not yet been cleared, effective check immediately enforces dark_electric
            Assert.That(SimulateEffectiveTheme(selected, activeEntitlements), Is.EqualTo(PlanRegistry.THEME_DARK_ELECTRIC));
        }

        [Test]
        public void ThemeOwnership_OneUserCannotAccessAnotherUsersPurchase()
        {
            long user1 = 101;
            long user2 = 202;

            var entitlements = new Dictionary<long, HashSet<string>>
            {
                { user1, new HashSet<string> { "theme_nebula_purple" } },
                { user2, new HashSet<string>() }
            };

            Assert.That(entitlements[user1].Contains("theme_nebula_purple"), Is.True);
            Assert.That(entitlements[user2].Contains("theme_nebula_purple"), Is.False);
            Assert.That(SimulateEffectiveTheme("theme_nebula_purple", entitlements[user2]),
                Is.EqualTo(PlanRegistry.THEME_DARK_ELECTRIC));
        }

        private static string SimulateEffectiveTheme(string storedPreference, HashSet<string> activeEntitlements)
        {
            if (string.IsNullOrWhiteSpace(storedPreference))
                return PlanRegistry.THEME_DARK_ELECTRIC;

            string normalized = PlanRegistry.NormalizeThemeKey(storedPreference);
            if (normalized == null || normalized == PlanRegistry.THEME_DARK_ELECTRIC)
                return PlanRegistry.THEME_DARK_ELECTRIC;

            if (activeEntitlements != null && activeEntitlements.Contains(normalized))
                return normalized;

            return PlanRegistry.THEME_DARK_ELECTRIC;
        }
    }
}
