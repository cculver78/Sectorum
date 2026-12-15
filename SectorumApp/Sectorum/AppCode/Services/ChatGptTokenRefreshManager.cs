using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sectorum.Services
{
    public class ChatGptAuthException : Exception
    {
        public ChatGptAuthException(string message) : base(message) { }
        public ChatGptAuthException(string message, Exception innerException) : base(message, innerException) { }
    }

    public class ChatGptReauthenticationRequiredException : ChatGptAuthException
    {
        public ChatGptReauthenticationRequiredException(string message) : base(message) { }
    }

    public sealed class ChatGptTokenRefreshManager
    {
        public static readonly TimeSpan DefaultPreExpiryThreshold = TimeSpan.FromMinutes(5);
        private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(15);

        private readonly ChatGptCredentialStore _credentialStore;
        private readonly ChatGptAuthService _authService;
        private readonly HttpClient _httpClient;
        private readonly TimeSpan _preExpiryThreshold;

        public ChatGptTokenRefreshManager(
            ChatGptCredentialStore credentialStore,
            ChatGptAuthService authService = null,
            HttpClient httpClient = null,
            TimeSpan? preExpiryThreshold = null)
        {
            _credentialStore = credentialStore ?? throw new ArgumentNullException(nameof(credentialStore));
            _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            _authService = authService ?? new ChatGptAuthService(credentialStore, _httpClient);
            _preExpiryThreshold = preExpiryThreshold ?? DefaultPreExpiryThreshold;
        }

        public ChatGptCredentialStore CredentialStore => _credentialStore;

        public static bool IsTokenFresh(DateTime? expiresAtUtc, DateTime utcNow, TimeSpan threshold)
        {
            if (!expiresAtUtc.HasValue)
            {
                return false;
            }
            return expiresAtUtc.Value > utcNow.Add(threshold);
        }

        public async Task<string> GetValidAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            DateTime now = DateTime.UtcNow;

            // 1. Fast path: check in-memory / stored tokens without acquiring cross-process lock
            var metadata = _credentialStore.GetInstallationMetadata();
            var secrets = _credentialStore.LoadSecrets();

            if (metadata != null && secrets != null && !string.IsNullOrWhiteSpace(secrets.AccessToken))
            {
                if (IsTokenFresh(metadata.AccessTokenExpiresAtUtc, now, _preExpiryThreshold))
                {
                    return secrets.AccessToken;
                }
            }

            // 2. Slow path: acquire the cross-process and in-process semaphores before re-reading
            using (await _credentialStore.AcquireLockAsync(LockTimeout).ConfigureAwait(false))
            {
                now = DateTime.UtcNow;

                // Re-read under lock: another worker process or thread may have refreshed it while we waited
                metadata = _credentialStore.GetInstallationMetadata();
                secrets = _credentialStore.LoadSecrets();

                if (metadata == null || secrets == null || string.IsNullOrWhiteSpace(secrets.RefreshToken))
                {
                    throw new ChatGptReauthenticationRequiredException(
                        "No active ChatGPT credentials found. Please run 'Sectorum.ChatGPTAuth connect' to sign in.");
                }

                if (IsTokenFresh(metadata.AccessTokenExpiresAtUtc, now, _preExpiryThreshold))
                {
                    return secrets.AccessToken;
                }

                // Token is expired or within pre-expiry threshold: perform network refresh
                return await RefreshUnderLockAsync(metadata, secrets, cancellationToken).ConfigureAwait(false);
            }
        }

        public async Task<string> ForceRefreshAsync(CancellationToken cancellationToken = default)
        {
            using (await _credentialStore.AcquireLockAsync(LockTimeout).ConfigureAwait(false))
            {
                var metadata = _credentialStore.GetInstallationMetadata();
                var secrets = _credentialStore.LoadSecrets();

                if (metadata == null || secrets == null || string.IsNullOrWhiteSpace(secrets.RefreshToken))
                {
                    throw new ChatGptReauthenticationRequiredException(
                        "Cannot refresh: no active refresh token found. Please run 'Sectorum.ChatGPTAuth connect'.");
                }

                return await RefreshUnderLockAsync(metadata, secrets, cancellationToken).ConfigureAwait(false);
            }
        }

        private async Task<string> RefreshUnderLockAsync(
            ChatGptInstallationMetadata metadata,
            ChatGptSecretEnvelope secrets,
            CancellationToken cancellationToken)
        {
            var endpoints = await _authService.DiscoverEndpointsAsync(cancellationToken).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(metadata.IssuedClientId)
                || string.Equals(metadata.IssuedClientId, ChatGptAuthService.DynamicAgentClientId, StringComparison.Ordinal))
            {
                throw new ChatGptReauthenticationRequiredException(
                    "No issued ChatGPT client ID is saved for this registration. Run 'Sectorum.ChatGPTAuth connect' again.");
            }

            var postData = new Dictionary<string, string>
            {
                { "grant_type", "refresh_token" },
                { "client_id", metadata.IssuedClientId },
                { "refresh_token", secrets.RefreshToken },
                { "resource", ChatGptAuthService.Resource }
            };

            using (var request = new HttpRequestMessage(HttpMethod.Post, endpoints.TokenEndpoint))
            {
                request.Content = new FormUrlEncodedContent(postData);

                HttpResponseMessage response;
                try
                {
                    response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
                {
                    throw;
                }
                catch (OperationCanceledException ex)
                {
                    if (metadata.AccessTokenExpiresAtUtc.HasValue && metadata.AccessTokenExpiresAtUtc.Value > DateTime.UtcNow)
                    {
                        return secrets.AccessToken;
                    }

                    throw new ChatGptAuthException("OpenAI token refresh timed out: " + ex.Message, ex);
                }
                catch (HttpRequestException ex)
                {
                    // Network or DNS error: if the existing access token has not expired, it remains usable.
                    if (metadata.AccessTokenExpiresAtUtc.HasValue && metadata.AccessTokenExpiresAtUtc.Value > DateTime.UtcNow)
                    {
                        return secrets.AccessToken;
                    }

                    throw new ChatGptAuthException("Failed to reach OpenAI token endpoint during refresh: " + ex.Message, ex);
                }

                using (response)
                {
                    string responseBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);

                    if (!response.IsSuccessStatusCode)
                    {
                        string errorCode = GetOAuthErrorCode(responseBody);
                        if (string.Equals(errorCode, "invalid_client", StringComparison.Ordinal))
                        {
                            throw new ChatGptAuthException(
                                "OpenAI rejected the OAuth client ('invalid_client'). Check the saved issued client ID and token endpoint configuration. Credentials were preserved.");
                        }

                        if (IsInvalidRefreshTokenError(errorCode))
                        {
                            // The registration is still valid; discard only the unusable token set.
                            _credentialStore.Disconnect(preserveRegistration: true);
                            metadata.ConnectionState = "reauthentication_required";
                            metadata.AccessTokenExpiresAtUtc = null;
                            metadata.EarliestRefreshAtUtc = null;
                            _credentialStore.SaveInstallationMetadata(metadata);
                            throw new ChatGptReauthenticationRequiredException(
                                "ChatGPT refresh token was rejected by OpenAI (" + response.StatusCode + "): " + responseBody +
                                ". Reauthentication is required.");
                        }

                        // Transient 5xx error: allow grace token if before hard expiry
                        if (metadata.AccessTokenExpiresAtUtc.HasValue && metadata.AccessTokenExpiresAtUtc.Value > DateTime.UtcNow)
                        {
                            return secrets.AccessToken;
                        }

                        throw new ChatGptAuthException(
                            "OpenAI token refresh failed with HTTP " + (int)response.StatusCode + ": " + responseBody);
                    }

                    var tokenResponse = JsonConvert.DeserializeObject<ChatGptTokenResponse>(responseBody);
                    if (tokenResponse == null || string.IsNullOrWhiteSpace(tokenResponse.AccessToken))
                    {
                        throw new ChatGptAuthException("OpenAI token refresh response contained no valid access token.");
                    }

                    if (!string.IsNullOrWhiteSpace(tokenResponse.ClientId)
                        && !string.Equals(tokenResponse.ClientId, metadata.IssuedClientId, StringComparison.Ordinal))
                    {
                        throw new ChatGptAuthException("OpenAI token refresh response did not match the saved client registration.");
                    }
                    if (string.IsNullOrWhiteSpace(tokenResponse.RefreshToken))
                    {
                        throw new ChatGptAuthException("OpenAI token refresh response did not contain a replacement refresh token.");
                    }

                    // Authoritative refresh-token rotation:
                    // 1. Treat newest returned refresh token as authoritative; fall back to existing only if omitted
                    string newRefreshToken = tokenResponse.RefreshToken;

                    // 2. Retain id_token if returned, else keep existing
                    string newIdToken = !string.IsNullOrWhiteSpace(tokenResponse.IdToken)
                        ? tokenResponse.IdToken
                        : secrets.IdToken;

                    // 3. Update client ID if returned
                    if (!string.IsNullOrWhiteSpace(tokenResponse.ClientId))
                    {
                        metadata.IssuedClientId = tokenResponse.ClientId;
                    }

                    DateTime expiresAtUtc = DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresInSeconds);
                    DateTime? earliestRefreshAtUtc = tokenResponse.EarliestRefreshAtEpochSeconds.HasValue
                        ? (DateTime?)DateTimeOffset.FromUnixTimeSeconds(tokenResponse.EarliestRefreshAtEpochSeconds.Value).UtcDateTime
                        : null;

                    // 4. Atomically commit both new access token and new refresh token to disk
                    _credentialStore.SaveCredentials(
                        metadata,
                        tokenResponse.AccessToken,
                        newRefreshToken,
                        newIdToken,
                        expiresAtUtc,
                        earliestRefreshAtUtc);

                    return tokenResponse.AccessToken;
                }
            }
        }

        private static string GetOAuthErrorCode(string responseBody)
        {
            try
            {
                JToken error = JObject.Parse(responseBody ?? string.Empty)["error"];
                return error?.Type == JTokenType.String ? (string)error : null;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static bool IsInvalidRefreshTokenError(string errorCode)
        {
            switch (errorCode)
            {
                case "invalid_grant":
                case "invalid_refresh_token":
                case "token_expired":
                case "refresh_token_expired":
                case "refresh_token_invalidated":
                case "refresh_token_reused":
                    return true;
                default:
                    return false;
            }
        }
    }
}
