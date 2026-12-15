using System.Collections.Generic;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class MapRoutePolicyTests
    {
        private static Dictionary<int, List<SectorOps.AdjWarp>> CreateGraph()
        {
            return new Dictionary<int, List<SectorOps.AdjWarp>>
            {
                { 1, new List<SectorOps.AdjWarp> { new SectorOps.AdjWarp(2, 0), new SectorOps.AdjWarp(3, 0) } },
                { 2, new List<SectorOps.AdjWarp> { new SectorOps.AdjWarp(4, 0) } },
                { 3, new List<SectorOps.AdjWarp> { new SectorOps.AdjWarp(4, 0) } },
            };
        }

        [Test]
        public void DefaultRoutingAvoidsRedIntermediateSector()
        {
            List<int> path = SectorOps.FindShortestPath(
                CreateGraph(), 1, 4, false, new HashSet<int> { 2 });

            Assert.That(path, Is.EqualTo(new[] { 1, 3, 4 }));
        }

        [Test]
        public void ExplicitPermissionAllowsRedIntermediateSector()
        {
            List<int> path = SectorOps.FindShortestPath(CreateGraph(), 1, 4, false, null);

            Assert.That(path, Is.EqualTo(new[] { 1, 2, 4 }));
        }

        [Test]
        public void SelectedRedEndpointRemainsRoutable()
        {
            List<int> path = SectorOps.FindShortestPath(
                CreateGraph(), 1, 2, false, new HashSet<int> { 2 });

            Assert.That(path, Is.EqualTo(new[] { 1, 2 }));
        }

        [Test]
        public void LastPathItemDoesNotApproveAnUnrequestedRedSector()
        {
            Assert.That(MapRoutePolicy.IsRedSectorBlocked(9, 1, 42, false), Is.True);
            Assert.That(MapRoutePolicy.IsRedSectorBlocked(9, 1, 42, true), Is.True);
            Assert.That(MapRoutePolicy.IsRedSectorBlocked(9, 1, 9, false), Is.False);
            Assert.That(MapRoutePolicy.IsRedSectorBlocked(9, 2, 42, false), Is.True);
            Assert.That(MapRoutePolicy.IsRedSectorBlocked(9, 2, 42, true), Is.False);
        }

        [Test]
        public void AlteredAutopilotPathDoesNotMatchOriginalDestination()
        {
            Assert.That(MapRoutePolicy.DoesPathTerminateAtRequestedDestination(new[] { 2, 9 }, 42), Is.False);
            Assert.That(MapRoutePolicy.DoesPathTerminateAtRequestedDestination(new[] { 2, 42 }, 42), Is.True);
        }
    }
}
