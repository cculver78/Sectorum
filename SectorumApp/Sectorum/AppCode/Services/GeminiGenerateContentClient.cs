using System;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sectorum.Services
{
    /// <summary>Shared Gemini GenerateContent transport used by NPC chat and Galaxy Director.</summary>
    public sealed class GeminiGenerateContentClient
    {
        private readonly HttpClient _httpClient;

        public GeminiGenerateContentClient(HttpClient httpClient = null)
        {
            _httpClient = httpClient ?? new HttpClient();
        }

        public async Task<JObject> GenerateAsync(string model, string apiKey, JObject requestBody, int timeoutSeconds, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(model)) throw new ArgumentException("Model is required.", nameof(model));
            if (string.IsNullOrWhiteSpace(apiKey)) throw new ArgumentException("API key is required.", nameof(apiKey));
            if (requestBody == null) throw new ArgumentNullException(nameof(requestBody));

            string endpoint = "https://generativelanguage.googleapis.com/v1beta/models/" + model + ":generateContent";
            using (var httpRequest = new HttpRequestMessage(HttpMethod.Post, endpoint))
            using (var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            {
                if (timeoutSeconds > 0) timeoutCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));
                httpRequest.Headers.Add("x-goog-api-key", apiKey);
                httpRequest.Content = new StringContent(requestBody.ToString(Formatting.None), Encoding.UTF8, "application/json");

                using (var response = await _httpClient.SendAsync(httpRequest, timeoutCts.Token).ConfigureAwait(false))
                {
                    string responseText = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (!response.IsSuccessStatusCode)
                    {
                        string detail = Regex.Replace(responseText ?? "", "[\\r\\n\\t]+", " ").Trim();
                        if (detail.Length > 500) detail = detail.Substring(0, 500);
                        throw new HttpRequestException("Gemini returned HTTP " + (int)response.StatusCode + ": " + detail);
                    }
                    return JObject.Parse(responseText);
                }
            }
        }

        public static string ExtractCandidateText(JObject responseBody)
        {
            JArray candidates = responseBody?["candidates"] as JArray;
            JToken candidate = candidates != null && candidates.Count > 0 ? candidates[0] : null;
            JObject content = candidate?["content"] as JObject;
            JArray parts = content?["parts"] as JArray;
            if (parts == null) return null;

            var text = new StringBuilder();
            foreach (JToken part in parts)
            {
                string value = part.Value<string>("text");
                if (!string.IsNullOrEmpty(value)) text.Append(value);
            }
            return text.ToString().Trim();
        }
    }
}
