using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Sectorum.Services;

namespace Sectorum.Tests
{
    [TestFixture]
    public class ChatGptModelDiscoveryTests
    {
        private string _testDir;
        private byte[] _testAesKey;
        private IChatGptCredentialEncryptor _encryptor;

        private sealed class MockHttpMessageHandler : HttpMessageHandler
        {
            public Func<HttpRequestMessage, HttpResponseMessage> Handler { get; set; }
            public int RequestCount { get; private set; }

            protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                RequestCount++;
                if (Handler == null)
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
                }
                return Task.FromResult(Handler(request));
            }
        }

        [SetUp]
        public void SetUp()
        {
            _testDir = Path.Combine(Path.GetTempPath(), "Sectorum_Test_Discovery_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_testDir);

            using (var rng = new RNGCryptoServiceProvider())
            {
                _testAesKey = new byte[32];
                rng.GetBytes(_testAesKey);
            }
            _encryptor = new AesCredentialEncryptor(_testAesKey);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_testDir))
            {
                try { Directory.Delete(_testDir, true); } catch { }
            }
        }

        [Test]
        public async Task IsModelAvailableReturnsTrueWhenLunaInModelsList()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);
            var metadata = store.GetOrCreateInstallationMetadata();

            store.SaveCredentials(
                metadata,
                accessToken: "test_valid_token",
                refreshToken: "refresh",
                idToken: null,
                expiresAtUtc: DateTime.UtcNow.AddHours(1),
                earliestRefreshAtUtc: null);

            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req =>
                {
                    string body = @"{
                        ""models"": [
                            { ""slug"": ""gpt-5.6-luna"", ""visibility"": ""list"" },
                            { ""slug"": ""gpt-6-luna"", ""visibility"": ""list"" }
                        ]
                    }";
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(body, Encoding.UTF8, "application/json")
                    };
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var tokenManager = new ChatGptTokenRefreshManager(store, httpClient: client);
                var discovery = new ChatGptModelDiscoveryService(tokenManager, httpClient: client);

                bool available = await discovery.IsModelAvailableAsync("gpt-6-luna");
                Assert.IsTrue(available, "gpt-6-luna should be found in model list");

                // Second check should use cached models
                bool cached = await discovery.IsModelAvailableAsync("gpt-6-luna");
                Assert.IsTrue(cached);
                Assert.AreEqual(1, mockHandler.RequestCount, "Second call should use cached models without extra network request");
            }
        }

        [Test]
        public void EnsureModelAvailableThrowsWhenModelNotFoundWithoutEscalation()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);
            var metadata = store.GetOrCreateInstallationMetadata();

            store.SaveCredentials(
                metadata,
                accessToken: "test_valid_token",
                refreshToken: "refresh",
                idToken: null,
                expiresAtUtc: DateTime.UtcNow.AddHours(1),
                earliestRefreshAtUtc: null);

            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req =>
                {
                    string body = @"{
                        ""models"": [
                            { ""slug"": ""some-other-model"", ""visibility"": ""list"" }
                        ]
                    }";
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(body, Encoding.UTF8, "application/json")
                    };
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var tokenManager = new ChatGptTokenRefreshManager(store, httpClient: client);
                var discovery = new ChatGptModelDiscoveryService(tokenManager, httpClient: client);

                var ex = Assert.ThrowsAsync<ChatGptModelUnavailableException>(async () =>
                {
                    await discovery.EnsureModelAvailableAsync("gpt-6-luna");
                });

                Assert.IsTrue(ex.Message.Contains("prohibits auto-escalating to heavier models"),
                    "Exception must explicitly document no auto-escalation policy: " + ex.Message);
            }
        }
    }
}
