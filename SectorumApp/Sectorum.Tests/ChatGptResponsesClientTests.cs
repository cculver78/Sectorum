using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ChatGptResponsesClientTests
    {
        private sealed class MockHttpMessageHandler : HttpMessageHandler
        {
            public Func<HttpRequestMessage, HttpResponseMessage> Handler { get; set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                if (Handler == null)
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
                }
                return Task.FromResult(Handler(request));
            }
        }

        [Test]
        public async Task GenerateResponseAccumulatesDeltasAndSucceedsOnCompletedEvent()
        {
            string sseBody = "event: response.output_text.delta\n"
                           + "data: {\"type\":\"response.output_text.delta\",\"delta\":\"Greetings, \"}\n\n"
                           + "event: response.output_text.delta\n"
                           + "data: {\"type\":\"response.output_text.delta\",\"delta\":\"Commander.\"} \n\n"
                           + "event: response.completed\n"
                           + "data: {\"type\":\"response.completed\"}\n\n";

            string requestJson = null;
            string authorization = null;
            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req =>
                {
                    requestJson = req.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    authorization = req.Headers.Authorization?.ToString();
                    var response = new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(sseBody, Encoding.UTF8, "text/event-stream")
                    };
                    return response;
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var responsesClient = new ChatGptResponsesClient(client);
                var turns = new[] { new KeyValuePair<string, string>("user", "Hailing ship.") };

                string reply = await responsesClient.GenerateResponseAsync(
                    accessToken: "test_token",
                    model: "gpt-5.6-luna",
                    reasoningEffort: "none",
                    instructions: "Stay in character.",
                    turns: turns);

                Assert.AreEqual("Greetings, Commander.", reply);
                var requestBody = Newtonsoft.Json.Linq.JObject.Parse(requestJson);
                Assert.AreEqual("gpt-5.6-luna", (string)requestBody["model"]);
                Assert.AreEqual("none", (string)requestBody["reasoning"]["effort"]);
                Assert.AreEqual("Bearer test_token", authorization);
            }
        }

        [Test]
        public async Task GenerateResponseSendsMediumReasoningForDirectorRequest()
        {
            string requestJson = null;
            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req =>
                {
                    requestJson = req.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent("event: response.completed\ndata: {\"type\":\"response.completed\"}\n\n", Encoding.UTF8, "text/event-stream")
                    };
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                await new ChatGptResponsesClient(client).GenerateResponseAsync(
                    "director_token", "gpt-5.6-luna", "medium", "Director instructions.",
                    new[] { new KeyValuePair<string, string>("user", "snapshot") });
            }

            var requestBody = Newtonsoft.Json.Linq.JObject.Parse(requestJson);
            Assert.AreEqual("gpt-5.6-luna", (string)requestBody["model"]);
            Assert.AreEqual("medium", (string)requestBody["reasoning"]["effort"]);
        }

        [Test]
        public async Task GenerateResponsePreservesLongDirectorProposalOutput()
        {
            string proposal = new string('x', 900);
            string sseBody = "event: response.output_text.delta\ndata: {\"type\":\"response.output_text.delta\",\"delta\":\"" + proposal + "\"}\n\n"
                           + "event: response.completed\ndata: {\"type\":\"response.completed\"}\n\n";
            var mockHandler = new MockHttpMessageHandler
            {
                Handler = _ => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(sseBody, Encoding.UTF8, "text/event-stream")
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                string output = await new ChatGptResponsesClient(client).GenerateResponseAsync(
                    "director_token", "gpt-5.6-luna", "medium", "Director instructions.",
                    new[] { new KeyValuePair<string, string>("user", "snapshot") });
                Assert.AreEqual(proposal, output);
            }
        }

        [Test]
        public void GenerateResponseRejectsUnknownReasoningInsteadOfSilentlyDowngrading()
        {
            Assert.ThrowsAsync<ChatGptResponsesException>(async () =>
                await new ChatGptResponsesClient().GenerateResponseAsync(
                    "token", "gpt-5.6-luna", "unsupported", "instructions", new KeyValuePair<string, string>[0]));
        }

        [Test]
        public void GenerateResponseThrowsWhenStreamEndsBeforeCompletedEvent()
        {
            // Stream closes with only deltas, NO response.completed
            string sseBody = "event: response.output_text.delta\n"
                           + "data: {\"type\":\"response.output_text.delta\",\"delta\":\"Incomplete transmission...\"}\n\n";

            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(sseBody, Encoding.UTF8, "text/event-stream")
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var responsesClient = new ChatGptResponsesClient(client);

                var ex = Assert.ThrowsAsync<ChatGptResponsesException>(async () =>
                {
                    await responsesClient.GenerateResponseAsync(
                        "test_token",
                        "gpt-6-luna",
                        "none",
                        "instructions",
                        new List<KeyValuePair<string, string>>());
                });

                Assert.IsTrue(ex.Message.Contains("closed prematurely before 'response.completed'"),
                    "Exception must flag premature EOF before response.completed: " + ex.Message);
            }
        }

        [Test]
        public void GenerateResponseThrowsWhenStreamReportsFailedEvent()
        {
            string sseBody = "event: response.failed\n"
                           + "data: {\"type\":\"response.failed\",\"error\":{\"message\":\"Rate limit exceeded\"}}\n\n";

            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req => new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = new StringContent(sseBody, Encoding.UTF8, "text/event-stream")
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var responsesClient = new ChatGptResponsesClient(client);

                var ex = Assert.ThrowsAsync<ChatGptResponsesException>(async () =>
                {
                    await responsesClient.GenerateResponseAsync(
                        "test_token",
                        "gpt-6-luna",
                        "none",
                        "instructions",
                        new List<KeyValuePair<string, string>>());
                });

                Assert.IsTrue(ex.Message.Contains("response.failed"),
                    "Exception must capture response.failed: " + ex.Message);
            }
        }

        [Test]
        public void SanitizeReplyStripsExcessWhitespaceAndClampsTo300Characters()
        {
            string longReply = new string('A', 350);
            string sanitized = ChatGptResponsesClient.SanitizeReply(longReply);
            Assert.AreEqual(300, sanitized.Length);

            string messyReply = "  \"Line 1 \r\n\t Line 2 \"  ";
            Assert.AreEqual("Line 1 Line 2", ChatGptResponsesClient.SanitizeReply(messyReply));
        }
    }
}
