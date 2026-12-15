using System;
using System.Collections.Generic;
using System.Linq;

namespace Sectorum.Services
{
    /// <summary>
    /// Defines a subscription plan that may grant one or more entitlements.
    /// All plan validation is server-side; clients provide only the PlanKey.
    /// </summary>
    public class PlanDefinition
    {
        public string PlanKey { get; private set; }

        /// <summary>
        /// The ServerProperties key used to resolve the Stripe Price ID for this plan.
        /// Example: "Stripe_PriceId_PrivateGalaxyBasic"
        /// </summary>
        public string StripePricePropertyKey { get; private set; }

        /// <summary>
        /// The entitlement keys this plan grants when purchased.
        /// A bundle plan grants multiple entitlements.
        /// </summary>
        public string[] EntitlementKeys { get; private set; }

        public string DisplayName { get; private set; }

        /// <summary>
        /// Billing family groups plans that should not overlap.
        /// A user should not have multiple active subscriptions in the same family.
        /// </summary>
        public string BillingFamily { get; private set; }

        /// <summary>
        /// True for recurring Stripe subscriptions; false for one-time payments.
        /// </summary>
        public bool IsRecurring { get; private set; }

        /// <summary>
        /// True if the entitlement is scoped to a specific galaxy rather than account-wide.
        /// </summary>
        public bool IsGalaxyScoped { get; private set; }

        public PlanDefinition(string planKey, string stripePricePropertyKey, string[] entitlementKeys, string displayName, string billingFamily, bool isRecurring = true, bool isGalaxyScoped = false)
        {
            PlanKey = planKey;
            StripePricePropertyKey = stripePricePropertyKey;
            EntitlementKeys = entitlementKeys;
            DisplayName = displayName;
            BillingFamily = billingFamily;
            IsRecurring = isRecurring;
            IsGalaxyScoped = isGalaxyScoped;
        }

        /// <summary>
        /// Returns true if this plan grants the specified entitlement key.
        /// </summary>
        public bool GrantsEntitlement(string entitlementKey)
        {
            return EntitlementKeys != null && EntitlementKeys.Any(k => k.Equals(entitlementKey, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>
    /// Server-side registry of all subscription plans.
    /// This is the single source of truth for plan → entitlement mapping,
    /// Stripe price resolution, and billing family membership.
    /// </summary>
    public static class PlanRegistry
    {
        public const string BILLING_FAMILY_SECTORUM = "sectorum_subscription";
        public const string BILLING_FAMILY_CUSTOM_LOGO = "custom_logo";
        public const string BILLING_FAMILY_CUSTOM_PLAYER_PICTURE = "custom_player_picture";

        public const string PLAN_PRIVATE_GALAXY_BASIC = "private_galaxy_basic";
        public const string PLAN_SWARM_ACCESS = "swarm_access";
        public const string PLAN_SECTORUM_BUNDLE = "sectorum_bundle";
        public const string PLAN_CUSTOM_CORPORATION_LOGO = "custom_corporation_logo";
        public const string PLAN_CUSTOM_PLAYER_PICTURE = "custom_player_picture";

        public const string ENTITLEMENT_PRIVATE_GALAXY_BASIC = "private_galaxy_basic";
        public const string ENTITLEMENT_COMMAND_INTERFACE = "command_interface";
        public const string COSMETIC_CUSTOM_CORPORATION_LOGO = "custom_corporation_logo";
        public const string COSMETIC_CUSTOM_PLAYER_PICTURE = "custom_player_picture";
        public const string BILLING_FAMILY_STAR_NAMING = "star_naming";
        public const string PLAN_STAR_NAMING_1 = "star_naming_1";
        public const string PLAN_STAR_NAMING_5 = "star_naming_5";
        public const string ENTITLEMENT_STAR_NAMING_CREDIT = "star_naming_credit";

        public const string THEME_DARK_ELECTRIC = "dark_electric";
        public const string PLAN_THEME_AMBER_TERMINAL = "theme_amber_terminal";
        public const string PLAN_THEME_GREEN_PHOSPHOR = "theme_green_phosphor";
        public const string PLAN_THEME_FEDERATION_BLUE = "theme_federation_blue";
        public const string PLAN_THEME_NEBULA_PURPLE = "theme_nebula_purple";
        public const string PLAN_THEME_CRIMSON_PIRATE = "theme_crimson_pirate";
        public const string PLAN_THEME_RETRO_BBS = "theme_retro_bbs";

        public static readonly string[] PremiumThemeKeys = new[]
        {
            PLAN_THEME_AMBER_TERMINAL,
            PLAN_THEME_GREEN_PHOSPHOR,
            PLAN_THEME_FEDERATION_BLUE,
            PLAN_THEME_NEBULA_PURPLE,
            PLAN_THEME_CRIMSON_PIRATE,
            PLAN_THEME_RETRO_BBS
        };

        public static readonly string[] AllThemeKeys = new[]
        {
            THEME_DARK_ELECTRIC,
            PLAN_THEME_AMBER_TERMINAL,
            PLAN_THEME_GREEN_PHOSPHOR,
            PLAN_THEME_FEDERATION_BLUE,
            PLAN_THEME_NEBULA_PURPLE,
            PLAN_THEME_CRIMSON_PIRATE,
            PLAN_THEME_RETRO_BBS
        };

        private static readonly Dictionary<string, PlanDefinition> Plans = new Dictionary<string, PlanDefinition>(StringComparer.OrdinalIgnoreCase)
        {
            {
                PLAN_PRIVATE_GALAXY_BASIC,
                new PlanDefinition(
                    PLAN_PRIVATE_GALAXY_BASIC,
                    "Stripe_PriceId_PrivateGalaxyBasic",
                    new[] { ENTITLEMENT_PRIVATE_GALAXY_BASIC },
                    "Sectorum Private Galaxy Hosting - Basic",
                    BILLING_FAMILY_SECTORUM)
            },
            {
                PLAN_SWARM_ACCESS,
                new PlanDefinition(
                    PLAN_SWARM_ACCESS,
                    "Stripe_PriceId_SwarmAccess",
                    new[] { ENTITLEMENT_COMMAND_INTERFACE },
                    "Sectorum SWARM Access",
                    BILLING_FAMILY_SECTORUM)
            },
            {
                PLAN_SECTORUM_BUNDLE,
                new PlanDefinition(
                    PLAN_SECTORUM_BUNDLE,
                    "Stripe_PriceId_SectorumBundle",
                    new[] { ENTITLEMENT_PRIVATE_GALAXY_BASIC, ENTITLEMENT_COMMAND_INTERFACE },
                    "Sectorum Bundle",
                    BILLING_FAMILY_SECTORUM)
            },
            {
                PLAN_CUSTOM_CORPORATION_LOGO,
                new PlanDefinition(
                    PLAN_CUSTOM_CORPORATION_LOGO,
                    "Stripe_PriceId_CustomCorporationLogo",
                    new[] { COSMETIC_CUSTOM_CORPORATION_LOGO },
                    "Custom Corporation Logo",
                    BILLING_FAMILY_CUSTOM_LOGO,
                    isRecurring: false,
                    isGalaxyScoped: true)
            },
            {
                PLAN_CUSTOM_PLAYER_PICTURE,
                new PlanDefinition(
                    PLAN_CUSTOM_PLAYER_PICTURE,
                    "Stripe_PriceId_CustomPlayerPicture",
                    new[] { COSMETIC_CUSTOM_PLAYER_PICTURE },
                    "Custom Player Picture",
                    BILLING_FAMILY_CUSTOM_PLAYER_PICTURE,
                    isRecurring: false,
                    isGalaxyScoped: false)
            },
            {
                PLAN_STAR_NAMING_1,
                new PlanDefinition(
                    PLAN_STAR_NAMING_1,
                    "Stripe_PriceId_StarNaming1",
                    new[] { ENTITLEMENT_STAR_NAMING_CREDIT },
                    "1 Star Naming Credit",
                    BILLING_FAMILY_STAR_NAMING,
                    isRecurring: false,
                    isGalaxyScoped: true)
            },
            {
                PLAN_STAR_NAMING_5,
                new PlanDefinition(
                    PLAN_STAR_NAMING_5,
                    "Stripe_PriceId_StarNaming5",
                    new[] { ENTITLEMENT_STAR_NAMING_CREDIT },
                    "5 Star Naming Credits",
                    BILLING_FAMILY_STAR_NAMING,
                    isRecurring: false,
                    isGalaxyScoped: true)
            },
            {
                PLAN_THEME_AMBER_TERMINAL,
                new PlanDefinition(
                    PLAN_THEME_AMBER_TERMINAL,
                    "Stripe_PriceId_Theme_AmberTerminal",
                    new[] { PLAN_THEME_AMBER_TERMINAL },
                    "Theme — Amber Terminal",
                    PLAN_THEME_AMBER_TERMINAL,
                    isRecurring: false,
                    isGalaxyScoped: false)
            },
            {
                PLAN_THEME_GREEN_PHOSPHOR,
                new PlanDefinition(
                    PLAN_THEME_GREEN_PHOSPHOR,
                    "Stripe_PriceId_Theme_GreenPhosphor",
                    new[] { PLAN_THEME_GREEN_PHOSPHOR },
                    "Theme — Green Phosphor",
                    PLAN_THEME_GREEN_PHOSPHOR,
                    isRecurring: false,
                    isGalaxyScoped: false)
            },
            {
                PLAN_THEME_FEDERATION_BLUE,
                new PlanDefinition(
                    PLAN_THEME_FEDERATION_BLUE,
                    "Stripe_PriceId_Theme_FederationBlue",
                    new[] { PLAN_THEME_FEDERATION_BLUE },
                    "Theme — Federation Blue",
                    PLAN_THEME_FEDERATION_BLUE,
                    isRecurring: false,
                    isGalaxyScoped: false)
            },
            {
                PLAN_THEME_NEBULA_PURPLE,
                new PlanDefinition(
                    PLAN_THEME_NEBULA_PURPLE,
                    "Stripe_PriceId_Theme_NebulaPurple",
                    new[] { PLAN_THEME_NEBULA_PURPLE },
                    "Theme — Nebula Purple",
                    PLAN_THEME_NEBULA_PURPLE,
                    isRecurring: false,
                    isGalaxyScoped: false)
            },
            {
                PLAN_THEME_CRIMSON_PIRATE,
                new PlanDefinition(
                    PLAN_THEME_CRIMSON_PIRATE,
                    "Stripe_PriceId_Theme_CrimsonPirate",
                    new[] { PLAN_THEME_CRIMSON_PIRATE },
                    "Theme — Crimson / Pirate",
                    PLAN_THEME_CRIMSON_PIRATE,
                    isRecurring: false,
                    isGalaxyScoped: false)
            },
            {
                PLAN_THEME_RETRO_BBS,
                new PlanDefinition(
                    PLAN_THEME_RETRO_BBS,
                    "Stripe_PriceId_Theme_RetroBbs",
                    new[] { PLAN_THEME_RETRO_BBS },
                    "Theme — Retro BBS",
                    PLAN_THEME_RETRO_BBS,
                    isRecurring: false,
                    isGalaxyScoped: false)
            }
        };

        /// <summary>
        /// Returns the PlanDefinition for the given planKey, or null if unknown.
        /// </summary>
        public static PlanDefinition GetPlan(string planKey)
        {
            if (string.IsNullOrEmpty(planKey))
                return null;

            PlanDefinition plan;
            Plans.TryGetValue(planKey, out plan);
            return plan;
        }

        /// <summary>
        /// Returns true if the planKey is a recognized plan.
        /// </summary>
        public static bool IsValidPlanKey(string planKey)
        {
            return !string.IsNullOrEmpty(planKey) && Plans.ContainsKey(planKey);
        }

        /// <summary>
        /// Returns all registered plan definitions.
        /// </summary>
        public static IReadOnlyList<PlanDefinition> GetAllPlans()
        {
            return Plans.Values.ToList().AsReadOnly();
        }

        /// <summary>
        /// Returns all plans belonging to the specified billing family.
        /// </summary>
        public static IReadOnlyList<PlanDefinition> GetPlansByBillingFamily(string billingFamily)
        {
            return Plans.Values
                .Where(p => p.BillingFamily.Equals(billingFamily, StringComparison.OrdinalIgnoreCase))
                .ToList()
                .AsReadOnly();
        }

        /// <summary>
        /// Returns all recognized entitlement keys across all plans.
        /// </summary>
        public static HashSet<string> GetAllEntitlementKeys()
        {
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var plan in Plans.Values)
            {
                foreach (var ek in plan.EntitlementKeys)
                {
                    keys.Add(ek);
                }
            }
            return keys;
        }

        /// <summary>
        /// Given an entitlement key, returns all plans that grant it.
        /// Useful for determining which plans could have produced a given entitlement row.
        /// </summary>
        public static IReadOnlyList<PlanDefinition> GetPlansGrantingEntitlement(string entitlementKey)
        {
            return Plans.Values
                .Where(p => p.GrantsEntitlement(entitlementKey))
                .ToList()
                .AsReadOnly();
        }

        /// <summary>
        /// Normalizes a theme key (accepts keys with or without "theme_" prefix).
        /// Returns canonical machine key (e.g. "dark_electric", "theme_amber_terminal"), or null if unrecognized.
        /// </summary>
        public static string NormalizeThemeKey(string themeKey)
        {
            if (string.IsNullOrWhiteSpace(themeKey)) return null;
            string trimmed = themeKey.Trim().ToLowerInvariant();
            if (trimmed == THEME_DARK_ELECTRIC) return THEME_DARK_ELECTRIC;
            if (!trimmed.StartsWith("theme_")) trimmed = "theme_" + trimmed;
            return PremiumThemeKeys.Contains(trimmed, StringComparer.OrdinalIgnoreCase) ? trimmed : null;
        }

        /// <summary>
        /// Returns true if the key represents a recognized theme (free or premium).
        /// </summary>
        public static bool IsValidThemeKey(string themeKey)
        {
            return NormalizeThemeKey(themeKey) != null;
        }
    }
}
