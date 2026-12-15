using System;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Sectorum.Models;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class AiNpcChatServiceTests
    {
        [Test]
        public void ExtractReplyTextSkipsThoughtsAndCombinesFinalTextParts()
        {
            JObject response = JObject.Parse(@"{
                'candidates': [{
                    'content': {
                        'parts': [
                            { 'thought': true, 'text': 'internal reasoning' },
                            { 'text': 'Greetings,' },
                            { 'text': 'Captain.' }
                        ]
                    }
                }]
            }");

            Assert.AreEqual("Greetings, Captain.", AiNpcChatService.ExtractReplyText(response));
        }

        [Test]
        public void CanDeliverReplyAllowsActiveAlienFleetShipThatIsNotCurrentOrPiloted()
        {
            Player alien = new Player { playerID = 42, isAlien = true, currentShipID = 100 };
            Ship alienFleetShip = new Ship
            {
                shipID = 101,
                owningPlayerID = 42,
                active = true,
                disabled = false,
                piloted = false
            };

            Assert.IsTrue(AiNpcChatService.CanDeliverReply(alien, alienFleetShip, new Ship()));
        }

        [Test]
        public void CanDeliverReplyRejectsShipNoLongerOwnedByNpc()
        {
            Player alien = new Player { playerID = 42, isAlien = true };
            Ship capturedShip = new Ship
            {
                owningPlayerID = 77,
                active = true,
                disabled = false
            };

            Assert.IsFalse(AiNpcChatService.CanDeliverReply(alien, capturedShip, new Ship()));
        }

        [Test]
        public void AdmissionControllerRateLimitsPerPlayerAndCapsGlobalPendingWork()
        {
            AiNpcHailAdmissionController controller = new AiNpcHailAdmissionController();
            DateTime now = new DateTime(2026, 8, 16, 12, 0, 0, DateTimeKind.Utc);

            Assert.AreEqual(
                AiNpcHailQueueResult.Accepted,
                controller.TryAcquire("1:10", now, 3, 2, out DateTime firstAcceptedAt));
            Assert.AreEqual(
                AiNpcHailQueueResult.RateLimited,
                controller.TryAcquire("1:10", now.AddSeconds(1), 3, 2, out _));
            Assert.AreEqual(
                AiNpcHailQueueResult.Accepted,
                controller.TryAcquire("1:11", now, 3, 2, out DateTime secondAcceptedAt));
            Assert.AreEqual(
                AiNpcHailQueueResult.CapacityReached,
                controller.TryAcquire("1:12", now, 3, 2, out _));
            Assert.AreEqual(2, controller.PendingCount);

            controller.Release("1:10", firstAcceptedAt, false);
            Assert.AreEqual(1, controller.PendingCount);
            Assert.AreEqual(
                AiNpcHailQueueResult.Accepted,
                controller.TryAcquire("1:10", now.AddSeconds(3), 3, 2, out _));

            controller.Release("1:11", secondAcceptedAt, false);
        }

        [Test]
        public void AdmissionRollbackAllowsImmediateRetryAfterQueueRejection()
        {
            AiNpcHailAdmissionController controller = new AiNpcHailAdmissionController();
            DateTime now = new DateTime(2026, 8, 16, 12, 0, 0, DateTimeKind.Utc);

            Assert.AreEqual(
                AiNpcHailQueueResult.Accepted,
                controller.TryAcquire("1:10", now, 3, 1, out DateTime acceptedAt));
            controller.Release("1:10", acceptedAt, true);

            Assert.AreEqual(0, controller.PendingCount);
            Assert.AreEqual(
                AiNpcHailQueueResult.Accepted,
                controller.TryAcquire("1:10", now, 3, 1, out _));
        }

        [TestCase(AiNpcHailQueueResult.Accepted, ProtocolCodes.SUCCESS)]
        [TestCase(AiNpcHailQueueResult.Disabled, ProtocolCodes.AI_HAIL_UNAVAILABLE)]
        [TestCase(AiNpcHailQueueResult.RateLimited, ProtocolCodes.AI_HAIL_RATE_LIMITED)]
        [TestCase(AiNpcHailQueueResult.CapacityReached, ProtocolCodes.AI_HAIL_BUSY)]
        [TestCase(AiNpcHailQueueResult.QueueRejected, ProtocolCodes.AI_HAIL_BUSY)]
        [TestCase(AiNpcHailQueueResult.InvalidRequest, ProtocolCodes.FAILURE)]
        public void QueueResultsMapToStableClientProtocolCodes(AiNpcHailQueueResult result, string expected)
        {
            Assert.AreEqual(expected, CommunicationsOps.GetAiHailProtocolCode(result));
        }
    }
}
