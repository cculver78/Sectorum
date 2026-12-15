using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Sectorum.Services
{
    public class ChatGptModelUnavailableException : Exception
    {
        public ChatGptModelUnavailableException(string message) : base(message) { }
    }

    public sealed class ChatGptModelDiscoveryService
    {
        public const string ModelsEndpoint = "https://api.openai.com/v1/models";
        private static readonly TimeSpan DefaultCacheTtl = TimeSpan.FromHours(1);

        private readonly ChatGptTokenRefreshManager _tokenManager;
        private readonly HttpClient _httpClient;
        private readonly TimeSpan _cacheTtl;

        private readonly object _cacheLock = new object();
        private HashSet<string> _cachedModelIds;
        private DateTime _cacheExpiresAtUtc = DateTime.MinValue;

        public ChatGptModelDiscoveryService(
            ChatGptTokenRefreshManager tokenManager,
            HttpClient httpClient = null,
            TimeSpan? cacheTtl = null)
        {
            _tokenManager = tokenManager ?? throw new ArgumentNullException(nameof(tokenManager));
            _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(15) };
            _cacheTtl = cacheTtl ?? DefaultCacheTtl;
        }

        public async Task<bool> IsModelAvailableAsync(string modelId, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(modelId))
            {
                return false;
            }

            var models = await GetListableModelsAsync(cancellationToken).ConfigureAwait(false);
            return models.Contains(modelId.Trim().ToLowerInvariant());
        }

        public async Task EnsureModelAvailableAsync(string modelId, CancellationToken cancellationToken = default)
        {
            string target = (modelId ?? "gpt-5.6-luna").Trim();
            bool available = await IsModelAvailableAsync(target, cancellationToken).ConfigureAwait(false);

            if (!available)
            {
                throw new ChatGptModelUnavailableException(
                    "Configured ChatGPT model '" + target + "' is not listable or available on this account. " +
                    "Sectorum policy prohibits auto-escalating to heavier models (Sol/Astra). Fallback transmission will be used.");
            }
        }

        public async Task<string> ResolveModelAsync(
            string preferredModel,
            string fallbackModel,
            CancellationToken cancellationToken = default)
        {
            string preferred = string.IsNullOrWhiteSpace(preferredModel) ? "gpt-5.6-luna" : preferredModel.Trim();
            HashSet<string> models = await GetListableModelsAsync(cancellationToken).ConfigureAwait(false);
            if (models.Contains(preferred))
            {
                return preferred;
            }

            string fallback = (fallbackModel ?? string.Empty).Trim();
            if (!string.IsNullOrWhiteSpace(fallback)
                && !string.Equals(fallback, preferred, StringComparison.OrdinalIgnoreCase)
                && models.Contains(fallback))
            {
                return fallback;
            }

            string fallbackMessage = string.IsNullOrWhiteSpace(fallback)
                ? "No fallback model is configured."
                : "Configured fallback model '" + fallback + "' is not listable on this account either.";
            throw new ChatGptModelUnavailableException(
                "Configured ChatGPT model '" + preferred + "' is not listable on this account. " + fallbackMessage +
                " Fallback transmission will be used.");
        }

        public async Task<HashSet<string>> GetListableModelsAsync(CancellationToken cancellationToken = default)
        {
            lock (_cacheLock)
            {
                if (_cachedModelIds != null && DateTime.UtcNow < _cacheExpiresAtUtc)
                {
                    return new HashSet<string>(_cachedModelIds, StringComparer.OrdinalIgnoreCase);
                }
            }

            string accessToken = await _tokenManager.GetValidAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            using (var request = new HttpRequestMessage(HttpMethod.Get, ModelsEndpoint))
            {
                request.Headers.Add("Authorization", "Bearer " + accessToken);

                using (var response = await _httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false))
                {
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        throw new HttpRequestException(
                            "OpenAI /v1/models request failed HTTP " + (int)response.StatusCode + ": " + body);
                    }

                    var modelIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    JObject doc = JObject.Parse(body);
                    JArray models = doc["models"] as JArray;

                    if (models != null)
                    {
                        foreach (JToken item in models)
                        {
                            string slug = (string)item["slug"];
                            string visibility = (string)item["visibility"];
                            if (string.Equals(visibility, "list", StringComparison.OrdinalIgnoreCase)
                                && !string.IsNullOrWhiteSpace(slug))
                            {
                                modelIds.Add(slug.Trim().ToLowerInvariant());
                            }
                        }
                    }

                    lock (_cacheLock)
                    {
                        _cachedModelIds = modelIds;
                        _cacheExpiresAtUtc = DateTime.UtcNow.Add(_cacheTtl);
                    }

                    return new HashSet<string>(modelIds, StringComparer.OrdinalIgnoreCase);
                }
            }
        }

        public void InvalidateCache()
        {
            lock (_cacheLock)
            {
                _cachedModelIds = null;
                _cacheExpiresAtUtc = DateTime.MinValue;
            }
        }
    }
}
