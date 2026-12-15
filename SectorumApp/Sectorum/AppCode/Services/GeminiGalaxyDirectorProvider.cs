using System;
using System.Configuration;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Sectorum.Services
{
    public sealed class GeminiGalaxyDirectorProvider : IAiGalaxyDirectorProvider
    {
        public const string DefaultModel = "gemini-2.5-flash";
        public const int DefaultTimeoutSeconds = 30;

        private static readonly Regex SafeModelName = new Regex("^[A-Za-z0-9._-]+$", RegexOptions.Compiled);
        private readonly GeminiGenerateContentClient _generateContentClient;

        public GeminiGalaxyDirectorProvider(HttpClient httpClient = null)
        {
            _generateContentClient = new GeminiGenerateContentClient(httpClient);
        }

        public string ProviderName => "Gemini";

        public bool IsConfigured
        {
            get
            {
                return !string.IsNullOrWhiteSpace(ConfigurationManager.AppSettings["GeminiApiKey"]);
            }
        }

        public async Task<string> GenerateDirectorProposalAsync(string systemInstructions, string snapshotJson, CancellationToken cancellationToken)
        {
            string apiKey = ConfigurationManager.AppSettings["GeminiApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                throw new InvalidOperationException("GeminiApiKey is not configured in application settings.");
            }

            string model = ConfigurationManager.AppSettings["GeminiDirectorModel"]
                ?? ConfigurationManager.AppSettings["GeminiNpcChatModel"]
                ?? DefaultModel;

            if (!SafeModelName.IsMatch(model))
            {
                throw new InvalidOperationException("GeminiDirectorModel contains invalid characters.");
            }

            int timeoutSeconds = int.TryParse(ConfigurationManager.AppSettings["GalaxyDirectorTimeoutSeconds"], out int t) && t > 0
                ? t
                : DefaultTimeoutSeconds;

            string fullPrompt = systemInstructions + "\n\nCURRENT WORLD SNAPSHOT:\n" + snapshotJson;

            JObject body = new JObject(
                new JProperty("contents", new JArray(
                    new JObject(
                        new JProperty("role", "user"),
                        new JProperty("parts", new JArray(new JObject(new JProperty("text", fullPrompt))))))),
                new JProperty("generationConfig", new JObject(
                    new JProperty("temperature", 0.7),
                    new JProperty("maxOutputTokens", 2048),
                    new JProperty("responseMimeType", "application/json"))));

            JObject responseBody = await _generateContentClient.GenerateAsync(model, apiKey, body, timeoutSeconds, cancellationToken).ConfigureAwait(false);
            string rawText = GeminiGenerateContentClient.ExtractCandidateText(responseBody);
            if (string.IsNullOrWhiteSpace(rawText)) throw new InvalidOperationException("Gemini returned no proposal text.");
            return rawText;
        }
    }
}
