using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class PlayerPictureTests
    {
        [Test]
        public void PlanRegistry_CustomPlayerPicture_IsAccountScopedOneTimeCosmetic()
        {
            PlanDefinition plan = PlanRegistry.GetPlan(PlanRegistry.PLAN_CUSTOM_PLAYER_PICTURE);

            Assert.That(plan, Is.Not.Null);
            Assert.That(plan.PlanKey, Is.EqualTo(PlanRegistry.PLAN_CUSTOM_PLAYER_PICTURE));
            Assert.That(plan.BillingFamily, Is.EqualTo(PlanRegistry.BILLING_FAMILY_CUSTOM_PLAYER_PICTURE));
            Assert.That(plan.IsRecurring, Is.False);
            Assert.That(plan.IsGalaxyScoped, Is.False);
            Assert.That(plan.EntitlementKeys, Is.EqualTo(new[] { PlanRegistry.COSMETIC_CUSTOM_PLAYER_PICTURE }));
            Assert.That(PlanRegistry.IsValidPlanKey(PlanRegistry.PLAN_CUSTOM_PLAYER_PICTURE), Is.True);
        }
    }
}
