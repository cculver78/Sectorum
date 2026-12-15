using System;
using System.IO;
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
    public class ChatGptAuthServiceTests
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
        public void Base64UrlEncodeAndDecodeRoundTrip()
        {
            byte[] original = Encoding.UTF8.GetBytes("Test bytes for base64url encoding with + / = characters >?!");
            string encoded = ChatGptAuthService.Base64UrlEncode(original);

            Assert.IsFalse(encoded.Contains("+"), "Base64Url must not contain +");
            Assert.IsFalse(encoded.Contains("/"), "Base64Url must not contain /");
            Assert.IsFalse(encoded.Contains("="), "Base64Url must not contain = padding");

            byte[] decoded = ChatGptAuthService.Base64UrlDecode(encoded);
            Assert.AreEqual(original, decoded);
        }

        [Test]
        public void GenerateCodeChallengeComputesRfc7636Vector()
        {
            // Standard RFC 7636 Appendix B test vector
            string verifier = "dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk";
            string expectedChallenge = "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM";

            string challenge = ChatGptAuthService.GenerateCodeChallenge(verifier);
            Assert.AreEqual(expectedChallenge, challenge);
        }

        [Test]
        public void BuildAuthorizationUrlIncludesRequiredParametersAndScopes()
        {
            var store = new ChatGptCredentialStore(Path.GetTempPath());
            var service = new ChatGptAuthService(store);
            var endpoints = new ChatGptOidcEndpoints();

            string url = service.BuildAuthorizationUrl(
                endpoints,
                extAgentHostId: "urn:uuid:12345678-1234-1234-1234-123456789abc",
                clientId: null,
                redirectUri: "http://127.0.0.1:14551/auth/callback",
                state: "state123",
                nonce: "nonce456",
                codeChallenge: "challenge789",
                idTokenHint: "sample.id.token");

            Assert.IsTrue(url.StartsWith("https://auth.openai.com/oauth/authorize?"));
            Assert.IsTrue(url.Contains("client_id=dynamic_agent_client"));
            Assert.IsTrue(url.Contains("ext_agent_host_id=urn%3Auuid%3A12345678-1234-1234-1234-123456789abc"));
            Assert.IsTrue(url.Contains("scope=openid%20profile%20email%20offline_access%20resource.invoke%20chatgpt.tokens.use.direct"));
            Assert.IsTrue(url.Contains("resource=https%3A%2F%2Fapi.openai.com%2Fv1"));
            Assert.IsTrue(url.Contains("agent_name_hint=Sectorum"));
            Assert.IsTrue(url.Contains("state=state123"));
            Assert.IsTrue(url.Contains("nonce=nonce456"));
            Assert.IsTrue(url.Contains("code_challenge=challenge789"));
            Assert.IsTrue(url.Contains("code_challenge_method=S256"));
            Assert.IsTrue(url.Contains("id_token_hint=sample.id.token"));
        }

        [Test]
        public void BuildAuthorizationUrlUsesIssuedClientIdWhenPresent()
        {
            var store = new ChatGptCredentialStore(Path.GetTempPath());
            var service = new ChatGptAuthService(store);
            var endpoints = new ChatGptOidcEndpoints();

            string url = service.BuildAuthorizationUrl(
                endpoints,
                extAgentHostId: "urn:uuid:test",
                clientId: "oaiapp_existing_client_99",
                redirectUri: "http://127.0.0.1:14551/auth/callback",
                state: "state",
                nonce: "nonce",
                codeChallenge: "challenge");

            Assert.IsTrue(url.Contains("client_id=oaiapp_existing_client_99"));
            Assert.IsFalse(url.Contains("client_id=dynamic_agent_client"));
            Assert.IsTrue(url.Contains("resource=https%3A%2F%2Fapi.openai.com%2Fv1"));
            Assert.IsFalse(url.Contains("agent_name_hint="));
        }

        [Test]
        public void ParseIdTokenExtractsSubjectAndEmailClaims()
        {
            string headerJson = "{\"alg\":\"none\"}";
            string payloadJson = "{\"sub\":\"user-12345\",\"email\":\"pilot@sectorum.net\",\"email_verified\":true,\"nonce\":\"my_nonce\"}";

            string headerB64 = ChatGptAuthService.Base64UrlEncode(Encoding.UTF8.GetBytes(headerJson));
            string payloadB64 = ChatGptAuthService.Base64UrlEncode(Encoding.UTF8.GetBytes(payloadJson));
            string dummyJwt = headerB64 + "." + payloadB64 + ".dummy_signature";

            var claims = ChatGptAuthService.ParseIdToken(dummyJwt);
            Assert.IsNotNull(claims);
            Assert.AreEqual("user-12345", claims.Subject);
            Assert.AreEqual("pilot@sectorum.net", claims.Email);
            Assert.IsTrue(claims.EmailVerified);
            Assert.AreEqual("my_nonce", claims.Nonce);
        }

        [Test]
        public async Task ExchangeCodeForTokensParsesSuccessfulResponse()
        {
            string capturedForm = null;
            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req =>
                {
                    capturedForm = req.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    string body = @"{
                        ""access_token"": ""mock_access_token"",
                        ""refresh_token"": ""mock_refresh_token"",
                        ""id_token"": ""mock_id_token"",
                        ""expires_in"": 3600,
                        ""client_id"": ""oaiapp_returned_client_id"",
                        ""scope"": ""openid profile email offline_access resource.invoke chatgpt.tokens.use.direct""
                    }";
                    return new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = new StringContent(body, Encoding.UTF8, "application/json")
                    };
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var store = new ChatGptCredentialStore(Path.GetTempPath());
                var service = new ChatGptAuthService(store, client);

                var response = await service.ExchangeCodeForTokensAsync(
                    "https://auth.openai.com/oauth/token",
                    "oaiapp_123",
                    "auth_code_xyz",
                    "http://127.0.0.1:14551/auth/callback",
                    "verifier_abc");

                Assert.IsNotNull(response);
                Assert.AreEqual("mock_access_token", response.AccessToken);
                Assert.AreEqual("mock_refresh_token", response.RefreshToken);
                Assert.AreEqual("mock_id_token", response.IdToken);
                Assert.AreEqual("oaiapp_returned_client_id", response.ClientId);
                Assert.AreEqual(3600, response.ExpiresInSeconds);
                Assert.IsTrue(capturedForm.Contains("resource=https%3A%2F%2Fapi.openai.com%2Fv1"));
            }
        }

        [Test]
        public void ExchangeCodeForTokensThrowsOnHttpError()
        {
            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req => new HttpResponseMessage(HttpStatusCode.BadRequest)
                {
                    Content = new StringContent("{\"error\":\"invalid_grant\"}", Encoding.UTF8, "application/json")
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var store = new ChatGptCredentialStore(Path.GetTempPath());
                var service = new ChatGptAuthService(store, client);

                var ex = Assert.ThrowsAsync<HttpRequestException>(async () =>
                {
                    await service.ExchangeCodeForTokensAsync(
                        "https://auth.openai.com/oauth/token",
                        "oaiapp_123",
                        "bad_code",
                        "http://127.0.0.1:14551/auth/callback",
                        "verifier");
                });

                Assert.IsTrue(ex.Message.Contains("HTTP 400"));
            }
        }

        [Test]
        public async Task RevokeRefreshTokenSendsProperParameters()
        {
            string capturedBody = null;
            var mockHandler = new MockHttpMessageHandler
            {
                Handler = req =>
                {
                    capturedBody = req.Content.ReadAsStringAsync().GetAwaiter().GetResult();
                    return new HttpResponseMessage(HttpStatusCode.OK);
                }
            };

            using (var client = new HttpClient(mockHandler))
            {
                var store = new ChatGptCredentialStore(Path.GetTempPath());
                var service = new ChatGptAuthService(store, client);

                bool success = await service.RevokeRefreshTokenAsync(
                    "https://auth.openai.com/oauth/revoke",
                    "test_refresh_token_to_revoke",
                    "oaiapp_client_456");

                Assert.IsTrue(success);
                Assert.IsNotNull(capturedBody);
                Assert.IsTrue(capturedBody.Contains("token=test_refresh_token_to_revoke"));
                Assert.IsTrue(capturedBody.Contains("client_id=oaiapp_client_456"));
                Assert.IsTrue(capturedBody.Contains("token_type_hint=refresh_token"));
            }
        }
    }
}
