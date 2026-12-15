using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sectorum.Services
{
    public sealed class ChatGptIdTokenClaims
    {
        [JsonProperty("iss")]
        public string Issuer { get; set; }

        [JsonProperty("aud")]
        public JToken Audience { get; set; }

        [JsonProperty("azp")]
        public string AuthorizedParty { get; set; }

        [JsonProperty("sub")]
        public string Subject { get; set; }

        [JsonProperty("email")]
        public string Email { get; set; }

        [JsonProperty("email_verified")]
        public bool EmailVerified { get; set; }

        [JsonProperty("nonce")]
        public string Nonce { get; set; }

        [JsonProperty("exp")]
        public long? ExpirationEpochSeconds { get; set; }

        [JsonProperty("iat")]
        public long? IssuedAtEpochSeconds { get; set; }

        [JsonProperty("nbf")]
        public long? NotBeforeEpochSeconds { get; set; }
    }

    public sealed class ChatGptTokenResponse
    {
        [JsonProperty("access_token")]
        public string AccessToken { get; set; }

        [JsonProperty("refresh_token")]
        public string RefreshToken { get; set; }

        [JsonProperty("id_token")]
        public string IdToken { get; set; }

        [JsonProperty("expires_in")]
        public int ExpiresInSeconds { get; set; } = 3600;

        [JsonProperty("client_id")]
        public string ClientId { get; set; }

        [JsonProperty("scope")]
        public string Scope { get; set; }

        [JsonProperty("earliest_refresh_at")]
        public long? EarliestRefreshAtEpochSeconds { get; set; }
    }

    public sealed class ChatGptOidcEndpoints
    {
        public string Issuer { get; set; } = "https://auth.openai.com";
        public string JwksUri { get; set; } = "https://auth.openai.com/.well-known/jwks.json";
        public string AuthorizationEndpoint { get; set; } = "https://auth.openai.com/api/accounts/authorize";
        public string TokenEndpoint { get; set; } = "https://auth.openai.com/api/accounts/oauth/token";
        public string RevocationEndpoint { get; set; } = "https://auth.openai.com/api/accounts/oauth/revoke";
    }

    public sealed class ChatGptAuthService
    {
        public const string DefaultRedirectUri = "http://127.0.0.1:14551/auth/callback";
        public const string DynamicAgentClientId = "dynamic_agent_client";
        public const string DefaultScopes = "openid profile email offline_access resource.invoke chatgpt.tokens.use.direct";
        public const string RequiredTokenSharingScope = "chatgpt.tokens.use.direct";
        public const string Resource = "https://api.openai.com/v1";
        public const string OidcDiscoveryUrl = "https://auth.openai.com/.well-known/openid-configuration";

        private readonly HttpClient _httpClient;
        private readonly ChatGptCredentialStore _credentialStore;

        public ChatGptAuthService(ChatGptCredentialStore credentialStore, HttpClient httpClient = null)
        {
            _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
            _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        }

        public ChatGptCredentialStore CredentialStore => _credentialStore;

        public static string Base64UrlEncode(byte[] input)
        {
            if (input == null || input.Length == 0) return string.Empty;
            string base64 = Convert.ToBase64String(input);
            return base64.Replace("+", "-").Replace("/", "_").TrimEnd('=');
        }

        public static byte[] Base64UrlDecode(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return new byte[0];
            string base64 = input.Replace("-", "+").Replace("_", "/");
            switch (base64.Length % 4)
            {
                case 2: base64 += "=="; break;
                case 3: base64 += "="; break;
            }
            return Convert.FromBase64String(base64);
        }

        public static string GenerateRandomString(int byteCount = 32)
        {
            byte[] bytes = new byte[byteCount];
            using (var rng = new RNGCryptoServiceProvider())
            {
                rng.GetBytes(bytes);
            }
            return Base64UrlEncode(bytes);
        }

        public static string GenerateCodeChallenge(string codeVerifier)
        {
            if (string.IsNullOrWhiteSpace(codeVerifier))
            {
                throw new ArgumentException("Code verifier cannot be empty.", nameof(codeVerifier));
            }
            using (var sha256 = SHA256.Create())
            {
                byte[] hash = sha256.ComputeHash(Encoding.ASCII.GetBytes(codeVerifier));
                return Base64UrlEncode(hash);
            }
        }

        public async Task<ChatGptOidcEndpoints> DiscoverEndpointsAsync(CancellationToken cancellationToken = default)
        {
            var endpoints = new ChatGptOidcEndpoints();
            try
            {
                using (var response = await _httpClient.GetAsync(OidcDiscoveryUrl, cancellationToken).ConfigureAwait(false))
                {
                    if (response.IsSuccessStatusCode)
                    {
                        string json = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        JObject doc = JObject.Parse(json);
                        endpoints.Issuer = (string)doc["issuer"] ?? endpoints.Issuer;
                        endpoints.JwksUri = (string)doc["jwks_uri"] ?? endpoints.JwksUri;
                        endpoints.AuthorizationEndpoint = (string)doc["authorization_endpoint"] ?? endpoints.AuthorizationEndpoint;
                        endpoints.TokenEndpoint = (string)doc["token_endpoint"] ?? endpoints.TokenEndpoint;
                        endpoints.RevocationEndpoint = (string)doc["revocation_endpoint"] ?? endpoints.RevocationEndpoint;
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                // Fall back to defaults on discovery failure
            }
            return endpoints;
        }

        public string BuildAuthorizationUrl(
            ChatGptOidcEndpoints endpoints,
            string extAgentHostId,
            string clientId,
            string redirectUri,
            string state,
            string nonce,
            string codeChallenge,
            string idTokenHint = null)
        {
            if (string.IsNullOrWhiteSpace(extAgentHostId)) throw new ArgumentNullException(nameof(extAgentHostId));
            if (string.IsNullOrWhiteSpace(state)) throw new ArgumentNullException(nameof(state));
            if (string.IsNullOrWhiteSpace(codeChallenge)) throw new ArgumentNullException(nameof(codeChallenge));

            string effectiveClientId = !string.IsNullOrWhiteSpace(clientId) ? clientId : DynamicAgentClientId;
            string effectiveRedirectUri = !string.IsNullOrWhiteSpace(redirectUri) ? redirectUri : DefaultRedirectUri;
            string baseUrl = endpoints?.AuthorizationEndpoint ?? "https://auth.openai.com/api/accounts/authorize";

            var queryParams = new List<string>
            {
                "response_type=code",
                "client_id=" + Uri.EscapeDataString(effectiveClientId),
                "redirect_uri=" + Uri.EscapeDataString(effectiveRedirectUri),
                "scope=" + Uri.EscapeDataString(DefaultScopes),
                "resource=" + Uri.EscapeDataString(Resource),
                "state=" + Uri.EscapeDataString(state),
                "nonce=" + Uri.EscapeDataString(nonce ?? ""),
                "code_challenge=" + Uri.EscapeDataString(codeChallenge),
                "code_challenge_method=S256",
                "ext_agent_host_id=" + Uri.EscapeDataString(extAgentHostId)
            };

            if (string.Equals(effectiveClientId, DynamicAgentClientId, StringComparison.Ordinal))
            {
                queryParams.Add("agent_name_hint=" + Uri.EscapeDataString("Sectorum"));
            }

            if (!string.IsNullOrWhiteSpace(idTokenHint))
            {
                queryParams.Add("id_token_hint=" + Uri.EscapeDataString(idTokenHint));
            }

            return baseUrl + "?" + string.Join("&", queryParams);
        }

        public async Task<ChatGptTokenResponse> ExchangeCodeForTokensAsync(
            string tokenEndpoint,
            string clientId,
            string code,
            string redirectUri,
            string codeVerifier,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(tokenEndpoint)) throw new ArgumentNullException(nameof(tokenEndpoint));
            if (string.IsNullOrWhiteSpace(clientId))
            {
                throw new ArgumentException("An issued ChatGPT client ID is required for token exchange.", nameof(clientId));
            }
            if (string.IsNullOrWhiteSpace(code)) throw new ArgumentNullException(nameof(code));
            if (string.IsNullOrWhiteSpace(codeVerifier)) throw new ArgumentNullException(nameof(codeVerifier));

            string effectiveRedirectUri = !string.IsNullOrWhiteSpace(redirectUri) ? redirectUri : DefaultRedirectUri;

            var postData = new Dictionary<string, string>
            {
                { "grant_type", "authorization_code" },
                { "client_id", clientId },
                { "code", code },
                { "redirect_uri", effectiveRedirectUri },
                { "code_verifier", codeVerifier },
                { "resource", Resource }
            };

            using (var request = new HttpRequestMessage(HttpMethod.Post, tokenEndpoint))
            {
                request.Content = new FormUrlEncodedContent(postData);
                using (var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    string responseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            "OpenAI token exchange failed HTTP " + (int)response.StatusCode + ": " + responseBody);
                    }

                    var tokenResponse = JsonConvert.DeserializeObject<ChatGptTokenResponse>(responseBody);
                    if (tokenResponse == null || string.IsNullOrWhiteSpace(tokenResponse.AccessToken))
                    {
                        throw new InvalidOperationException("OpenAI token response did not contain a valid access token.");
                    }

                    return tokenResponse;
                }
            }
        }

        public static ChatGptIdTokenClaims ParseIdToken(string idToken)
        {
            if (string.IsNullOrWhiteSpace(idToken))
            {
                throw new ArgumentException("ID token cannot be empty.", nameof(idToken));
            }

            string[] parts = idToken.Split('.');
            if (parts.Length < 2)
            {
                throw new FormatException("Invalid JWT format for ID token.");
            }

            byte[] payloadBytes = Base64UrlDecode(parts[1]);
            string payloadJson = Encoding.UTF8.GetString(payloadBytes);
            var claims = JsonConvert.DeserializeObject<ChatGptIdTokenClaims>(payloadJson);
            if (claims == null)
            {
                throw new InvalidOperationException("Failed to deserialize ID token claims.");
            }

            return claims;
        }

        public async Task<ChatGptIdTokenClaims> ValidateIdTokenAsync(
            string idToken,
            string expectedNonce,
            string expectedClientId,
            ChatGptOidcEndpoints endpoints,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(idToken)) throw new ArgumentException("ID token cannot be empty.", nameof(idToken));
            if (string.IsNullOrWhiteSpace(expectedNonce)) throw new ArgumentException("Expected nonce cannot be empty.", nameof(expectedNonce));
            if (string.IsNullOrWhiteSpace(expectedClientId)) throw new ArgumentException("Expected client ID cannot be empty.", nameof(expectedClientId));

            string[] parts = idToken.Split('.');
            if (parts.Length != 3)
            {
                throw new FormatException("Invalid JWT format for ID token.");
            }

            JObject header = JObject.Parse(Encoding.UTF8.GetString(Base64UrlDecode(parts[0])));
            if (!string.Equals((string)header["alg"], "RS256", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("OpenAI ID token used an unsupported signing algorithm.");
            }

            string keyId = (string)header["kid"];
            if (string.IsNullOrWhiteSpace(keyId))
            {
                throw new InvalidOperationException("OpenAI ID token did not identify its signing key.");
            }

            string jwksUri = endpoints?.JwksUri ?? "https://auth.openai.com/.well-known/jwks.json";
            Uri jwksAddress;
            if (!Uri.TryCreate(jwksUri, UriKind.Absolute, out jwksAddress)
                || jwksAddress.Scheme != Uri.UriSchemeHttps
                || !string.Equals(jwksAddress.Host, "auth.openai.com", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("OpenAI OIDC discovery returned an untrusted JWKS address.");
            }

            using (var response = await _httpClient.GetAsync(jwksAddress, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                string jwksJson = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                JObject jwks = JObject.Parse(jwksJson);
                JArray keys = jwks["keys"] as JArray;
                JObject signingKey = keys?.OfType<JObject>().FirstOrDefault(key =>
                    string.Equals((string)key["kid"], keyId, StringComparison.Ordinal)
                    && string.Equals((string)key["kty"], "RSA", StringComparison.Ordinal)
                    && (string.IsNullOrWhiteSpace((string)key["use"]) || string.Equals((string)key["use"], "sig", StringComparison.Ordinal)));

                if (signingKey == null)
                {
                    throw new InvalidOperationException("OpenAI ID token signing key was not found in the published JWKS.");
                }

                byte[] modulus = Base64UrlDecode((string)signingKey["n"]);
                byte[] exponent = Base64UrlDecode((string)signingKey["e"]);
                if (modulus.Length < 256 || exponent.Length == 0)
                {
                    throw new InvalidOperationException("OpenAI published an invalid RSA signing key.");
                }

                using (var rsa = new RSACryptoServiceProvider())
                using (var sha256 = SHA256.Create())
                {
                    rsa.ImportParameters(new RSAParameters { Modulus = modulus, Exponent = exponent });
                    byte[] signedData = Encoding.ASCII.GetBytes(parts[0] + "." + parts[1]);
                    if (!rsa.VerifyData(signedData, sha256, Base64UrlDecode(parts[2])))
                    {
                        throw new InvalidOperationException("OpenAI ID token signature is invalid.");
                    }
                }
            }

            ChatGptIdTokenClaims claims = ParseIdToken(idToken);
            if (!string.Equals(claims.Issuer, endpoints?.Issuer ?? "https://auth.openai.com", StringComparison.Ordinal))
            {
                throw new InvalidOperationException("OpenAI ID token issuer did not match the discovered issuer.");
            }

            bool audienceMatches = claims.Audience != null
                && (claims.Audience.Type == JTokenType.String
                    ? string.Equals((string)claims.Audience, expectedClientId, StringComparison.Ordinal)
                    : claims.Audience.Type == JTokenType.Array
                        && ((JArray)claims.Audience).Values<string>().Contains(expectedClientId, StringComparer.Ordinal));
            bool hasMultipleAudiences = claims.Audience is JArray && ((JArray)claims.Audience).Count > 1;
            if (!audienceMatches)
            {
                throw new InvalidOperationException("OpenAI ID token audience did not match the issued client ID.");
            }
            if ((!string.IsNullOrWhiteSpace(claims.AuthorizedParty)
                    && !string.Equals(claims.AuthorizedParty, expectedClientId, StringComparison.Ordinal))
                || (hasMultipleAudiences && string.IsNullOrWhiteSpace(claims.AuthorizedParty)))
            {
                throw new InvalidOperationException("OpenAI ID token authorized party did not match the issued client ID.");
            }

            if (string.IsNullOrWhiteSpace(claims.Subject)
                || !claims.ExpirationEpochSeconds.HasValue
                || !claims.IssuedAtEpochSeconds.HasValue
                || !string.Equals(claims.Nonce, expectedNonce, StringComparison.Ordinal))
            {
                throw new InvalidOperationException("OpenAI ID token is missing required identity claims or has a mismatched nonce.");
            }

            DateTime nowUtc = DateTime.UtcNow;
            DateTime expirationUtc = DateTimeOffset.FromUnixTimeSeconds(claims.ExpirationEpochSeconds.Value).UtcDateTime;
            DateTime issuedAtUtc = DateTimeOffset.FromUnixTimeSeconds(claims.IssuedAtEpochSeconds.Value).UtcDateTime;
            DateTime? notBeforeUtc = claims.NotBeforeEpochSeconds.HasValue
                ? (DateTime?)DateTimeOffset.FromUnixTimeSeconds(claims.NotBeforeEpochSeconds.Value).UtcDateTime
                : null;
            TimeSpan clockSkew = TimeSpan.FromMinutes(5);
            if (expirationUtc <= nowUtc.Subtract(clockSkew)
                || issuedAtUtc > nowUtc.Add(clockSkew)
                || (notBeforeUtc.HasValue && notBeforeUtc.Value > nowUtc.Add(clockSkew)))
            {
                throw new InvalidOperationException("OpenAI ID token is expired or was issued in the future.");
            }

            return claims;
        }

        public async Task<bool> RevokeRefreshTokenAsync(
            string revocationEndpoint,
            string refreshToken,
            string clientId,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(refreshToken) || string.IsNullOrWhiteSpace(clientId))
            {
                return false;
            }

            string endpoint = !string.IsNullOrWhiteSpace(revocationEndpoint)
                ? revocationEndpoint
                : "https://auth.openai.com/api/accounts/oauth/revoke";

            var postData = new Dictionary<string, string>
            {
                { "token", refreshToken },
                { "client_id", clientId },
                { "token_type_hint", "refresh_token" }
            };

            try
            {
                using (var request = new HttpRequestMessage(HttpMethod.Post, endpoint))
                {
                    request.Content = new FormUrlEncodedContent(postData);
                    using (var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
                    {
                        return response.IsSuccessStatusCode;
                    }
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return false;
            }
        }

        public async Task<ChatGptInstallationMetadata> ConnectInteractiveAsync(
            int port = 14551,
            bool openBrowser = true,
            Action<string> logMessage = null,
            CancellationToken cancellationToken = default)
        {
            logMessage = logMessage ?? (_ => { });

            ChatGptInstallationMetadata metadata;
            ChatGptSecretEnvelope secrets;
            using (_credentialStore.AcquireLock(TimeSpan.FromSeconds(15)))
            {
                metadata = _credentialStore.GetOrCreateInstallationMetadata();
                secrets = _credentialStore.LoadSecrets();
            }

            string requestedClientId = string.Equals(metadata.IssuedClientId, DynamicAgentClientId, StringComparison.Ordinal)
                ? null
                : metadata.IssuedClientId;
            bool isInitialRegistration = string.IsNullOrWhiteSpace(requestedClientId);
            string idTokenHint = isInitialRegistration ? null : secrets?.IdToken;

            var endpoints = await DiscoverEndpointsAsync(cancellationToken).ConfigureAwait(false);

            string state = GenerateRandomString();
            string nonce = GenerateRandomString();
            string verifier = GenerateRandomString();
            string challenge = GenerateCodeChallenge(verifier);

            string redirectUri = "http://127.0.0.1:" + port + "/auth/callback";
            string authUrl = BuildAuthorizationUrl(
                endpoints,
                metadata.ExtAgentHostId,
                requestedClientId,
                redirectUri,
                state,
                nonce,
                challenge,
                idTokenHint);

            string manualAuthUrl = BuildAuthorizationUrl(
                endpoints,
                metadata.ExtAgentHostId,
                requestedClientId,
                redirectUri,
                state,
                nonce,
                challenge);
            logMessage("Opening ChatGPT authorization page. Any manual URL will omit the account hint.");

            string callbackPrefix = "http://127.0.0.1:" + port + "/auth/callback/";
            using (var listener = new HttpListener())
            {
                listener.Prefixes.Add(callbackPrefix);
                listener.Start();

                if (openBrowser)
                {
                    try
                    {
                        Process.Start(new ProcessStartInfo
                        {
                            FileName = authUrl,
                            UseShellExecute = true
                        });
                    }
                    catch
                    {
                        logMessage("Could not launch the browser automatically. Open this URL manually (account selection may be required):");
                        logMessage(manualAuthUrl);
                    }
                }
                else
                {
                    logMessage("Open this URL in a browser to continue:");
                    logMessage(manualAuthUrl);
                }

                logMessage("Waiting for authorization callback on " + redirectUri + " (timeout: 5 minutes)...");

                var getContextTask = listener.GetContextAsync();
                var timeoutTask = Task.Delay(TimeSpan.FromMinutes(5), cancellationToken);

                var completedTask = await Task.WhenAny(getContextTask, timeoutTask).ConfigureAwait(false);
                if (completedTask == timeoutTask)
                {
                    throw new TimeoutException("ChatGPT authorization timed out after 5 minutes.");
                }

                HttpListenerContext context = await getContextTask.ConfigureAwait(false);
                var query = context.Request.QueryString;

                string returnedState = query["state"];
                string returnedCode = query["code"];
                string returnedError = query["error"];
                string returnedErrorDesc = query["error_description"];
                string returnedClientId = query["client_id"];

                if (!string.Equals(state, returnedState, StringComparison.Ordinal))
                {
                    SendBrowserResponse(context, false, "State mismatch during authorization callback.");
                    throw new InvalidOperationException("OAuth state mismatch. The callback may have been replayed or tampered with.");
                }

                if (!string.IsNullOrWhiteSpace(returnedError))
                {
                    SendBrowserResponse(context, false, "Authorization failed: " + returnedError + " (" + returnedErrorDesc + ")");
                    throw new InvalidOperationException("ChatGPT returned error: " + returnedError + ": " + returnedErrorDesc);
                }

                if (string.IsNullOrWhiteSpace(returnedCode))
                {
                    SendBrowserResponse(context, false, "No authorization code was returned.");
                    throw new InvalidOperationException("No authorization code received in callback.");
                }

                logMessage("Authorization code received. Exchanging for tokens...");

                string issuedClientId = requestedClientId;
                if (isInitialRegistration)
                {
                    if (string.IsNullOrWhiteSpace(returnedClientId)
                        || string.Equals(returnedClientId, DynamicAgentClientId, StringComparison.Ordinal))
                    {
                        SendBrowserResponse(context, false, "OpenAI did not return the issued client ID. Restart sign-in to finish registration.");
                        throw new InvalidOperationException("OpenAI did not return an issued client_id for the new registration.");
                    }
                    issuedClientId = returnedClientId;

                    using (_credentialStore.AcquireLock(TimeSpan.FromSeconds(15)))
                    {
                        var latestMetadata = _credentialStore.GetInstallationMetadata();
                        string latestClientId = latestMetadata?.IssuedClientId;
                        if (string.Equals(latestClientId, DynamicAgentClientId, StringComparison.Ordinal))
                        {
                            latestClientId = null;
                        }
                        if (latestMetadata == null
                            || !string.Equals(latestMetadata.ExtAgentHostId, metadata.ExtAgentHostId, StringComparison.Ordinal)
                            || !string.IsNullOrWhiteSpace(latestClientId))
                        {
                            SendBrowserResponse(context, false, "The ChatGPT registration changed during sign-in. Restart authorization and try again.");
                            throw new InvalidOperationException("ChatGPT registration changed before the issued client ID could be saved.");
                        }

                        if (_credentialStore.LoadSecrets() != null)
                        {
                            _credentialStore.Disconnect(preserveRegistration: true);
                            latestMetadata = _credentialStore.GetInstallationMetadata();
                        }
                        latestMetadata.IssuedClientId = issuedClientId;
                        latestMetadata.ConnectionState = "disconnected";
                        latestMetadata.AccessTokenExpiresAtUtc = null;
                        latestMetadata.EarliestRefreshAtUtc = null;
                        _credentialStore.SaveInstallationMetadata(latestMetadata);
                        requestedClientId = issuedClientId;
                    }
                }
                else if (!string.IsNullOrWhiteSpace(returnedClientId)
                    && !string.Equals(returnedClientId, requestedClientId, StringComparison.Ordinal))
                {
                    SendBrowserResponse(context, false, "The authorization response did not match the selected ChatGPT registration.");
                    throw new InvalidOperationException("OpenAI returned a client_id different from the selected registration.");
                }

                try
                {
                    var tokenResponse = await ExchangeCodeForTokensAsync(
                        endpoints.TokenEndpoint,
                        issuedClientId,
                        returnedCode,
                        redirectUri,
                        verifier,
                        cancellationToken).ConfigureAwait(false);

                    if (!string.IsNullOrWhiteSpace(tokenResponse.ClientId)
                        && !string.Equals(tokenResponse.ClientId, issuedClientId, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("OpenAI token response did not match the issued client ID.");
                    }
                    if (string.IsNullOrWhiteSpace(tokenResponse.RefreshToken))
                    {
                        throw new InvalidOperationException("OpenAI did not return a refresh token for the requested offline_access scope.");
                    }

                    var grantedScopes = (tokenResponse.Scope ?? "")
                        .Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)
                        .ToList();

                    if (!grantedScopes.Contains(RequiredTokenSharingScope))
                    {
                        throw new InvalidOperationException(
                            "ChatGPT login succeeded, but token-sharing permission ('" + RequiredTokenSharingScope +
                            "') was not granted. Please ensure your ChatGPT subscription plan is eligible.");
                    }

                    ChatGptIdTokenClaims claims = await ValidateIdTokenAsync(
                        tokenResponse.IdToken,
                        nonce,
                        issuedClientId,
                        endpoints,
                        cancellationToken).ConfigureAwait(false);

                    if (!string.IsNullOrWhiteSpace(metadata.Subject)
                        && !string.IsNullOrWhiteSpace(requestedClientId)
                        && !string.Equals(metadata.Subject, claims.Subject, StringComparison.Ordinal))
                    {
                        throw new InvalidOperationException("The signed-in ChatGPT identity did not match the selected registration.");
                    }

                    DateTime expiresAtUtc = DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresInSeconds);
                    DateTime? earliestRefreshAtUtc = tokenResponse.EarliestRefreshAtEpochSeconds.HasValue
                        ? (DateTime?)DateTimeOffset.FromUnixTimeSeconds(tokenResponse.EarliestRefreshAtEpochSeconds.Value).UtcDateTime
                        : null;

                    using (_credentialStore.AcquireLock(TimeSpan.FromSeconds(15)))
                    {
                        var latestMetadata = _credentialStore.GetInstallationMetadata();
                        string latestClientId = latestMetadata?.IssuedClientId;
                        if (string.Equals(latestClientId, DynamicAgentClientId, StringComparison.Ordinal))
                        {
                            latestClientId = null;
                        }
                        if (latestMetadata == null
                            || !string.Equals(latestMetadata.ExtAgentHostId, metadata.ExtAgentHostId, StringComparison.Ordinal)
                            || !string.Equals(latestClientId, requestedClientId, StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException("ChatGPT registration changed during sign-in. Restart authorization and try again.");
                        }
                        if (!string.IsNullOrWhiteSpace(latestMetadata.Subject)
                            && !string.IsNullOrWhiteSpace(requestedClientId)
                            && !string.Equals(latestMetadata.Subject, claims.Subject, StringComparison.Ordinal))
                        {
                            throw new InvalidOperationException("The signed-in ChatGPT identity did not match the current registration.");
                        }

                        metadata = latestMetadata;
                        metadata.IssuedClientId = issuedClientId;
                        metadata.AccountEmail = claims.Email;
                        metadata.Subject = claims.Subject;
                        metadata.GrantedScopes = grantedScopes;
                        _credentialStore.SaveCredentials(
                            metadata,
                            tokenResponse.AccessToken,
                            tokenResponse.RefreshToken,
                            tokenResponse.IdToken,
                            expiresAtUtc,
                            earliestRefreshAtUtc);
                    }

                    SendBrowserResponse(context, true, "Sectorum ChatGPT authorization succeeded. You may return to the console and close this tab.");
                    logMessage("Successfully connected to ChatGPT account: " + (metadata.AccountEmail ?? metadata.Subject ?? "Authorized"));
                    return metadata;
                }
                catch
                {
                    SendBrowserResponse(context, false, "OpenAI could not complete sign-in. Check the console for the error and restart authorization if needed.");
                    throw;
                }
            }
        }

        public async Task<bool> DisconnectAsync(Action<string> logMessage = null, CancellationToken cancellationToken = default)
        {
            logMessage = logMessage ?? (_ => { });

            ChatGptInstallationMetadata metadata;
            ChatGptSecretEnvelope secrets;
            using (_credentialStore.AcquireLock(TimeSpan.FromSeconds(15)))
            {
                metadata = _credentialStore.GetInstallationMetadata();
                secrets = _credentialStore.LoadSecrets();

                if (secrets == null || string.IsNullOrWhiteSpace(secrets.RefreshToken))
                {
                    logMessage("Already disconnected; no active credentials found.");
                    _credentialStore.Disconnect(preserveRegistration: true);
                    return true;
                }

                logMessage("Discovering revocation endpoint...");
            }

            var endpoints = await DiscoverEndpointsAsync(cancellationToken).ConfigureAwait(false);

            logMessage("Revoking refresh token with OpenAI...");
            bool revoked = false;
            for (int attempt = 0; attempt < 3 && !revoked; attempt++)
            {
                if (attempt > 0)
                {
                    logMessage("Remote revocation was not confirmed; retrying (attempt " + (attempt + 1) + " of 3)...");
                    await Task.Delay(TimeSpan.FromSeconds(attempt), cancellationToken).ConfigureAwait(false);
                }

                revoked = await RevokeRefreshTokenAsync(
                    endpoints.RevocationEndpoint,
                    secrets.RefreshToken,
                    metadata?.IssuedClientId,
                    cancellationToken).ConfigureAwait(false);
            }

            bool localCredentialsCleared = false;
            using (_credentialStore.AcquireLock(TimeSpan.FromSeconds(15)))
            {
                var currentMetadata = _credentialStore.GetInstallationMetadata();
                var currentSecrets = _credentialStore.LoadSecrets();
                bool sameRegistration = string.Equals(currentMetadata?.IssuedClientId, metadata?.IssuedClientId, StringComparison.Ordinal);
                bool sameRefreshToken = string.Equals(currentSecrets?.RefreshToken, secrets.RefreshToken, StringComparison.Ordinal);
                if (sameRegistration && (currentSecrets == null || sameRefreshToken))
                {
                    if (currentSecrets != null)
                    {
                        _credentialStore.Disconnect(preserveRegistration: true);
                    }
                    localCredentialsCleared = true;
                }
            }

            if (revoked)
            {
                logMessage("Remote token revocation confirmed by OpenAI.");
            }
            else
            {
                logMessage("Warning: Remote revocation could not be confirmed (network or server error).");
            }

            if (localCredentialsCleared)
            {
                logMessage("Local credentials cleared. Host identity and registration preserved.");
            }
            else
            {
                logMessage("A newer ChatGPT credential set was saved during disconnect; local credentials were preserved.");
                throw new InvalidOperationException("ChatGPT credentials changed during disconnect; the newer token set was preserved. Run disconnect again if you want to revoke it.");
            }

            return revoked;
        }

        public async Task<bool> SmokeTestModelsAsync(string expectedModel = "gpt-5.6-luna", CancellationToken cancellationToken = default)
        {
            string accessToken = await new ChatGptTokenRefreshManager(_credentialStore, this, _httpClient)
                .GetValidAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            using (var request = new HttpRequestMessage(HttpMethod.Get, "https://api.openai.com/v1/models"))
            {
                request.Headers.Add("Authorization", "Bearer " + accessToken);
                using (var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException("OpenAI /v1/models query failed HTTP " + (int)response.StatusCode + ": " + body);
                    }

                    JObject doc = JObject.Parse(body);
                    JArray models = doc["models"] as JArray;
                    if (models == null)
                    {
                        return false;
                    }

                    foreach (JToken modelItem in models)
                    {
                        string slug = (string)modelItem["slug"];
                        string visibility = (string)modelItem["visibility"];
                        if (string.Equals(visibility, "list", StringComparison.OrdinalIgnoreCase)
                            && string.Equals(slug, expectedModel, StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }

                    return false;
                }
            }
        }

        private static void SendBrowserResponse(HttpListenerContext context, bool success, string message)
        {
            try
            {
                string color = success ? "#28a745" : "#d9534f";
                string title = success ? "Sectorum Authorization Successful" : "Sectorum Authorization Failed";
                string html = @"<!DOCTYPE html>
<html>
<head><meta charset='utf-8'><title>" + title + @"</title></head>
<body style='font-family:-apple-system,BlinkMacSystemFont,""Segoe UI"",Roboto,sans-serif;text-align:center;padding:60px;background:#0d1117;color:#c9d1d9;'>
  <div style='max-width:540px;margin:0 auto;background:#161b22;padding:40px;border-radius:12px;border:1px solid #30363d;'>
    <h2 style='color:" + color + @";margin-top:0;'>" + title + @"</h2>
    <p style='font-size:16px;line-height:1.5;'>" + WebUtility.HtmlEncode(message) + @"</p>
    <p style='color:#8b949e;font-size:13px;margin-top:24px;'>Sectorum Game Server Infrastructure</p>
  </div>
</body>
</html>";
                byte[] bytes = Encoding.UTF8.GetBytes(html);
                context.Response.ContentType = "text/html; charset=utf-8";
                context.Response.ContentLength64 = bytes.Length;
                context.Response.StatusCode = success ? 200 : 400;
                context.Response.OutputStream.Write(bytes, 0, bytes.Length);
                context.Response.OutputStream.Flush();
                context.Response.Close();
            }
            catch
            {
                // Best effort browser response
            }
        }
    }
}
