using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Sectorum.Services
{
    public class ChatGptResponsesException : Exception
    {
        public ChatGptResponsesException(string message) : base(message) { }
        public ChatGptResponsesException(string message, Exception innerException) : base(message, innerException) { }
    }

    public sealed class ChatGptResponsesClient
    {
        public const string ResponsesEndpoint = "https://api.openai.com/v1/responses";
        public const int MaximumReplyLength = 300;

        private readonly HttpClient _httpClient;

        public ChatGptResponsesClient(HttpClient httpClient = null)
        {
            _httpClient = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        }

        public async Task<string> GenerateResponseAsync(
            string accessToken,
            string model,
            string reasoningEffort,
            string instructions,
            IEnumerable<KeyValuePair<string, string>> turns,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(accessToken)) throw new ArgumentNullException(nameof(accessToken));
            if (string.IsNullOrWhiteSpace(model)) throw new ArgumentNullException(nameof(model));

            string effort = NormalizeReasoningEffort(reasoningEffort);

            var inputArray = new JArray();
            if (turns != null)
            {
                foreach (var turn in turns)
                {
                    string role = string.Equals(turn.Key, "assistant", StringComparison.OrdinalIgnoreCase) ? "assistant" : "user";
                    inputArray.Add(new JObject(
                        new JProperty("role", role),
                        new JProperty("content", turn.Value ?? string.Empty)));
                }
            }

            var requestBody = new JObject(
                new JProperty("model", model),
                new JProperty("reasoning", new JObject(new JProperty("effort", effort))),
                new JProperty("instructions", instructions ?? string.Empty),
                new JProperty("input", inputArray),
                new JProperty("store", false),
                new JProperty("stream", true));

            using (var request = new HttpRequestMessage(HttpMethod.Post, ResponsesEndpoint))
            {
                request.Headers.Add("Authorization", "Bearer " + accessToken);
                request.Content = new StringContent(requestBody.ToString(Formatting.None), Encoding.UTF8, "application/json");

                using (var response = await _httpClient.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead,
                    cancellationToken).ConfigureAwait(false))
                {
                    if (!response.IsSuccessStatusCode)
                    {
                        string errorBody = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                        string errorDetail = Regex.Replace(errorBody ?? "", "[\\r\\n\\t]+", " ").Trim();
                        if (errorDetail.Length > 400)
                        {
                            errorDetail = errorDetail.Substring(0, 400);
                        }
                        throw new ChatGptResponsesException(
                            "OpenAI Responses API error HTTP " + (int)response.StatusCode + ": " + errorDetail);
                    }

                    using (var stream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var reader = new StreamReader(stream, Encoding.UTF8))
                    {
                        var accumulatedText = new StringBuilder();
                        bool completedReceived = false;

                        string currentEvent = null;
                        string line;

                        while ((line = await reader.ReadLineAsync().ConfigureAwait(false)) != null)
                        {
                            cancellationToken.ThrowIfCancellationRequested();

                            line = line.Trim();
                            if (string.IsNullOrEmpty(line))
                            {
                                currentEvent = null;
                                continue;
                            }

                            if (line.StartsWith("event:", StringComparison.OrdinalIgnoreCase))
                            {
                                currentEvent = line.Substring(6).Trim();
                                continue;
                            }

                            if (line.StartsWith("data:", StringComparison.OrdinalIgnoreCase))
                            {
                                string dataPayload = line.Substring(5).Trim();
                                if (dataPayload == "[DONE]")
                                {
                                    continue;
                                }

                                try
                                {
                                    JObject eventObj = JObject.Parse(dataPayload);
                                    string eventType = (string)eventObj["type"] ?? currentEvent;

                                    if (string.Equals(eventType, "response.output_text.delta", StringComparison.OrdinalIgnoreCase))
                                    {
                                        string delta = (string)eventObj["delta"];
                                        if (!string.IsNullOrEmpty(delta))
                                        {
                                            accumulatedText.Append(delta);
                                        }
                                    }
                                    else if (string.Equals(eventType, "response.completed", StringComparison.OrdinalIgnoreCase))
                                    {
                                        completedReceived = true;
                                    }
                                    else if (string.Equals(eventType, "response.failed", StringComparison.OrdinalIgnoreCase) ||
                                             string.Equals(eventType, "response.incomplete", StringComparison.OrdinalIgnoreCase) ||
                                             string.Equals(eventType, "error", StringComparison.OrdinalIgnoreCase))
                                    {
                                        string errorDetail = eventObj.ToString(Formatting.None);
                                        if (errorDetail.Length > 300)
                                        {
                                            errorDetail = errorDetail.Substring(0, 300);
                                        }
                                        throw new ChatGptResponsesException("OpenAI stream reported " + eventType + ": " + errorDetail);
                                    }
                                }
                                catch (JsonException)
                                {
                                    // Non-JSON SSE ping or keepalive
                                }
                            }
                        }

                        // Strict success check: MUST have received response.completed event
                        if (!completedReceived)
                        {
                            throw new ChatGptResponsesException(
                                "OpenAI Responses stream closed prematurely before 'response.completed' event was received.");
                        }

                        // Consumers own output shaping: NPC dialogue is capped at 300
                        // characters, while the Director needs complete structured JSON.
                        return accumulatedText.ToString();
                    }
                }
            }
        }

        public static string NormalizeReasoningEffort(string reasoningEffort)
        {
            string effort = (reasoningEffort ?? string.Empty).Trim().ToLowerInvariant();
            if (effort == "none" || effort == "low" || effort == "medium") return effort;
            throw new ChatGptResponsesException(
                "Unsupported ChatGPT reasoning effort '" + reasoningEffort + "'. Use none, low, or medium.");
        }

        public static string SanitizeReply(string reply)
        {
            if (string.IsNullOrWhiteSpace(reply))
            {
                return string.Empty;
            }

            string clean = Regex.Replace(reply, "[\\r\\n\\t]+", " ");
            clean = Regex.Replace(clean, "\\s{2,}", " ").Trim().Trim('"');

            if (clean.Length <= MaximumReplyLength)
            {
                return clean;
            }

            return clean.Substring(0, MaximumReplyLength).TrimEnd();
        }
    }
}
