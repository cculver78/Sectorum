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
    public class ChatGptTokenRefreshManagerTests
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
            _testDir = Path.Combine(Path.GetTempPath(), "Sectorum_Test_Refresh_" + Guid.NewGuid().ToString("N"));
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
                try
                {
                    Directory.Delete(_testDir, true);
                }
                catch
                {
                    // Best-effort cleanup
                }
            }
        }

        [Test]
        public async Task GetValidAccessTokenReturnsExistingTokenWhenFreshWithoutNetworkCall()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);
            var metadata = store.GetOrCreateInstallationMetadata();

            store.SaveCredentials(
                metadata,
                accessToken: "current_fresh_access_token",
                refreshToken: "current_refresh_token",
                idToken: "current_id_token",
                expiresAtUtc: DateTime.UtcNow.AddMinutes(45), // Well above 5-min threshold
                earliestRefreshAtUtc: null);

            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req => new HttpResponseMessage(HttpStatusCode.OK)
            };

            using (var client = new HttpClient(mockHandler))
            {
                var manager = new ChatGptTokenRefreshManager(store, httpClient: client);
                string token = await manager.GetValidAccessTokenAsync();

                Assert.AreEqual("current_fresh_access_token", token);
                Assert.AreEqual(0, mockHandler.RequestCount, "No network request should occur when token is fresh");
            }
        }

        [Test]
        public async Task GetValidAccessTokenRefreshesAndRotatesTokensWhenNearExpiry()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);
            var metadata = store.GetOrCreateInstallationMetadata();
            metadata.IssuedClientId = "oaiapp_client_test";

            // Token expiring in 2 minutes (inside 5-minute pre-expiry threshold)
            store.SaveCredentials(
                metadata,
                accessToken: "expiring_access_token",
                refreshToken: "old_refresh_token_to_rotate",
                idToken: "old_id_token",
                expiresAtUtc: DateTime.UtcNow.AddMinutes(2),
                earliestRefreshAtUtc: null);

            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req =>
                {
                    string body = @"{
                        ""access_token"": ""new_rotated_access_token"",
                        ""refresh_token"": ""new_rotated_refresh_token"",
                        ""id_token"": ""new_id_token"",
                        ""expires_in"": 3600,
                        ""client_id"": ""oaiapp_client_test""
                    }";
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(body, Encoding.UTF8, "application/json")
                    };
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var manager = new ChatGptTokenRefreshManager(store, httpClient: client);
                string token = await manager.GetValidAccessTokenAsync();

                Assert.AreEqual("new_rotated_access_token", token);
                Assert.AreEqual(1, mockHandler.RequestCount, "One refresh request should occur");

                // Verify store was updated with new rotated credentials
                var reloadedSecrets = store.LoadSecrets();
                Assert.IsNotNull(reloadedSecrets);
                Assert.AreEqual("new_rotated_access_token", reloadedSecrets.AccessToken);
                Assert.AreEqual("new_rotated_refresh_token", reloadedSecrets.RefreshToken, "Refresh token must be rotated");
                Assert.AreEqual("new_id_token", reloadedSecrets.IdToken);

                var reloadedMetadata = store.GetInstallationMetadata();
                Assert.IsNotNull(reloadedMetadata);
                Assert.AreEqual("connected", reloadedMetadata.ConnectionState);
                Assert.IsTrue(reloadedMetadata.AccessTokenExpiresAtUtc > DateTime.UtcNow.AddMinutes(30));
            }
        }

        [Test]
        public void GetValidAccessTokenThrowsReauthRequiredWhenRefreshTokenRejected()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);
            var metadata = store.GetOrCreateInstallationMetadata();
            metadata.IssuedClientId = "oaiapp_client_test";

            // Expired token
            store.SaveCredentials(
                metadata,
                accessToken: "expired_token",
                refreshToken: "revoked_refresh_token",
                idToken: null,
                expiresAtUtc: DateTime.UtcNow.AddMinutes(-10),
                earliestRefreshAtUtc: null);

            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req => new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent("{\"error\":\"invalid_grant\",\"error_description\":\"Refresh token revoked\"}", Encoding.UTF8, "application/json")
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var manager = new ChatGptTokenRefreshManager(store, httpClient: client);

                var ex = Assert.ThrowsAsync<ChatGptReauthenticationRequiredException>(async () =>
                {
                    await manager.GetValidAccessTokenAsync();
                });

                Assert.IsTrue(ex.Message.Contains("Reauthentication is required"));

                // Verify metadata marked reauthentication_required
                var reloadedMetadata = store.GetInstallationMetadata();
                Assert.AreEqual("reauthentication_required", reloadedMetadata.ConnectionState);
            }
        }

        [Test]
        public async Task GetValidAccessTokenAllowsGraceTokenOnTransientNetworkGlitchBeforeHardExpiry()
        {
            string mutexName = "Local\\Test_Mutex_" + Guid.NewGuid().ToString("N");
            var store = new ChatGptCredentialStore(_testDir, _encryptor, mutexName);
            var metadata = store.GetOrCreateInstallationMetadata();

            // Expiring in 3 minutes (inside 5-min threshold, but before hard expiry)
            store.SaveCredentials(
                metadata,
                accessToken: "grace_window_access_token",
                refreshToken: "refresh_token",
                idToken: null,
                expiresAtUtc: DateTime.UtcNow.AddMinutes(3),
                earliestRefreshAtUtc: null);

            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req =>
                {
                    throw new HttpRequestException("Simulated network timeout/DNS failure");
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var manager = new ChatGptTokenRefreshManager(store, httpClient: client);
                // Should return existing grace token rather than throwing
                string token = await manager.GetValidAccessTokenAsync();

                Assert.AreEqual("grace_window_access_token", token);
            }
        }
    }
}
