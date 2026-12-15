using Newtonsoft.Json.Linq;
using Sectorum.Models;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Hosting;

namespace Sectorum.Services
{
    public enum AiNpcHailQueueResult
    {
        Accepted,
        Disabled,
        InvalidRequest,
        RateLimited,
        CapacityReached,
        QueueRejected
    }

    internal sealed class AiNpcHailAdmissionController
    {
        private readonly object syncRoot = new object();
        private readonly Dictionary<string, DateTime> lastAcceptedByPlayer = new Dictionary<string, DateTime>();
        private int pendingCount;

        internal AiNpcHailQueueResult TryAcquire(string playerKey, DateTime nowUtc, int cooldownSeconds, int maximumPending, out DateTime acceptedAt)
        {
            acceptedAt = DateTime.MinValue;
            lock (syncRoot)
            {
                if (pendingCount >= maximumPending)
                {
                    return AiNpcHailQueueResult.CapacityReached;
                }

                if (lastAcceptedByPlayer.TryGetValue(playerKey, out DateTime lastAccepted)
                    && nowUtc - lastAccepted < TimeSpan.FromSeconds(cooldownSeconds))
                {
                    return AiNpcHailQueueResult.RateLimited;
                }

                acceptedAt = nowUtc;
                lastAcceptedByPlayer[playerKey] = acceptedAt;
                pendingCount++;
                PruneExpiredPlayers(nowUtc, cooldownSeconds);
                return AiNpcHailQueueResult.Accepted;
            }
        }

        internal void Release(string playerKey, DateTime acceptedAt, bool rollbackAcceptance)
        {
            lock (syncRoot)
            {
                if (pendingCount > 0)
                {
                    pendingCount--;
                }

                if (rollbackAcceptance
                    && lastAcceptedByPlayer.TryGetValue(playerKey, out DateTime currentAcceptedAt)
                    && currentAcceptedAt == acceptedAt)
                {
                    lastAcceptedByPlayer.Remove(playerKey);
                }
            }
        }

        internal int PendingCount
        {
            get { lock (syncRoot) { return pendingCount; } }
        }

        private void PruneExpiredPlayers(DateTime nowUtc, int cooldownSeconds)
        {
            if (lastAcceptedByPlayer.Count <= 2048)
            {
                return;
            }

            TimeSpan retention = TimeSpan.FromSeconds(Math.Max(cooldownSeconds * 2, 300));
            foreach (string key in lastAcceptedByPlayer
                .Where(entry => nowUtc - entry.Value > retention)
                .Select(entry => entry.Key)
                .ToList())
            {
                lastAcceptedByPlayer.Remove(key);
            }

            const int maximumTrackedPlayers = 4096;
            if (lastAcceptedByPlayer.Count > maximumTrackedPlayers)
            {
                foreach (string key in lastAcceptedByPlayer
                    .OrderBy(entry => entry.Value)
                    .Take(lastAcceptedByPlayer.Count - maximumTrackedPlayers)
                    .Select(entry => entry.Key)
                    .ToList())
                {
                    lastAcceptedByPlayer.Remove(key);
                }
            }
        }
    }

    /// <summary>
    /// Generates flavor-only NPC hail replies. Game state remains authoritative in Sectorum.
    /// Conversation history is intentionally bounded and in-memory; losing it on an app restart is harmless.
    /// </summary>
    public class AiNpcChatService : SectorumService
    {
        private const int DefaultReplyDelaySeconds = 5;
        private const int DefaultTimeoutSeconds = 12;
        private const int DefaultCooldownSeconds = 3;
        private const int DefaultMaximumPendingReplies = 32;
        private const int MaximumHistoryEntries = 8;
        private const int MaximumReplyLength = 300;

        private static readonly HttpClient HttpClient = new HttpClient();
        private static readonly Regex SafeModelName = new Regex("^[A-Za-z0-9._-]+$", RegexOptions.Compiled);
        private readonly GalaxyManager galaxyManager;
        private readonly ConcurrentDictionary<string, List<ChatEntry>> histories = new ConcurrentDictionary<string, List<ChatEntry>>();
        private readonly ConcurrentDictionary<string, SemaphoreSlim> conversationLocks = new ConcurrentDictionary<string, SemaphoreSlim>();
        private readonly AiNpcHailAdmissionController admissionController = new AiNpcHailAdmissionController();
        private readonly Action<Func<CancellationToken, Task>> queueBackgroundWorkItem;
        private readonly Func<DateTime> utcNow;

        private readonly IAiNpcChatProvider customProvider;
        private readonly IAiNpcChatProvider chatGptProvider;
        private readonly IAiNpcChatProvider geminiProvider;

        public AiNpcChatService(GalaxyManager galaxyManager)
            : this(
                galaxyManager,
                workItem => HostingEnvironment.QueueBackgroundWorkItem(workItem),
                () => DateTime.UtcNow,
                null)
        {
        }

        internal AiNpcChatService(
            GalaxyManager galaxyManager,
            Action<Func<CancellationToken, Task>> queueBackgroundWorkItem,
            Func<DateTime> utcNow,
            IAiNpcChatProvider customProvider = null)
        {
            this.galaxyManager = galaxyManager;
            this.queueBackgroundWorkItem = queueBackgroundWorkItem ?? throw new ArgumentNullException(nameof(queueBackgroundWorkItem));
            this.utcNow = utcNow ?? throw new ArgumentNullException(nameof(utcNow));
            this.customProvider = customProvider;
            this.chatGptProvider = new ChatGptResponsesProvider(
                new ChatGptTokenRefreshManager(new ChatGptCredentialStore()));
            this.geminiProvider = new GeminiNpcChatProvider();
        }

        public bool Enabled
        {
            get
            {
                string masterToggle = ConfigurationManager.AppSettings["AiNpcChatEnabled"]
                    ?? ConfigurationManager.AppSettings["GeminiNpcChatEnabled"];
                if (string.Equals(masterToggle, "false", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
                return GetActiveProvider().IsConfigured;
            }
        }

        public AiNpcHailQueueResult QueueReply(long galaxyID, Player player, Ship playerShip, Player npc, Ship npcShip, string playerText)
        {
            if (!Enabled)
            {
                return AiNpcHailQueueResult.Disabled;
            }

            if (player == null || playerShip == null || npc == null || npcShip == null || String.IsNullOrWhiteSpace(playerText))
            {
                return AiNpcHailQueueResult.InvalidRequest;
            }

            string conversationKey = galaxyID + ":" + player.playerID + ":" + npc.playerID;
            string playerKey = galaxyID + ":" + player.playerID;
            int cooldownSeconds = GetPositiveSetting("GeminiNpcChatCooldownSeconds", DefaultCooldownSeconds);
            int maximumPending = GetPositiveSetting("GeminiNpcChatMaxPendingReplies", DefaultMaximumPendingReplies);
            AiNpcHailQueueResult admission = admissionController.TryAcquire(
                playerKey,
                utcNow(),
                cooldownSeconds,
                maximumPending,
                out DateTime acceptedAt);
            if (admission != AiNpcHailQueueResult.Accepted)
            {
                return admission;
            }

            ChatRequest request = new ChatRequest
            {
                GalaxyID = galaxyID,
                PlayerID = player.playerID,
                PlayerName = player.playerName,
                PlayerShipID = playerShip.shipID,
                PlayerShipName = playerShip.shipName,
                NpcID = npc.playerID,
                NpcName = npc.playerName,
                NpcShipID = npcShip.shipID,
                NpcShipName = npcShip.shipName,
                NpcFaction = npcShip.npcFaction,
                AlienClass = npc.alienClass,
                PlayerText = playerText.Trim(),
                ConversationKey = conversationKey
            };

            try
            {
                queueBackgroundWorkItem(async token =>
                {
                    try
                    {
                        await ProcessReplyAsync(request, token).ConfigureAwait(false);
                    }
                    finally
                    {
                        admissionController.Release(playerKey, acceptedAt, false);
                    }
                });
                return AiNpcHailQueueResult.Accepted;
            }
            catch (Exception ex)
            {
                admissionController.Release(playerKey, acceptedAt, true);
                LogError(galaxyID, 0, player.playerID, "AI NPC CHAT QUEUE", "npc=" + npc.playerID, ex.Message, ex.StackTrace);
                return AiNpcHailQueueResult.QueueRejected;
            }
        }

        private async Task ProcessReplyAsync(ChatRequest request, CancellationToken shutdownToken)
        {
            SemaphoreSlim conversationLock = conversationLocks.GetOrAdd(request.ConversationKey, _ => new SemaphoreSlim(1, 1));
            await conversationLock.WaitAsync(shutdownToken).ConfigureAwait(false);

            try
            {
                Stopwatch elapsed = Stopwatch.StartNew();
                string reply;

                try
                {
                    reply = await GenerateReplyAsync(request, shutdownToken).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    LogError(request.GalaxyID, 0, request.PlayerID, "AI NPC CHAT", "npc=" + request.NpcID, ex.Message, ex.StackTrace);
                    reply = GetFallbackReply(request);
                }

                int configuredDelaySeconds = GetPositiveSetting("GeminiNpcReplyDelaySeconds", DefaultReplyDelaySeconds);
                int minimumDelayMs = Math.Max(DefaultReplyDelaySeconds, configuredDelaySeconds) * 1000;
                int remainingDelayMs = minimumDelayMs - (int)elapsed.ElapsedMilliseconds;
                if (remainingDelayMs > 0)
                {
                    await Task.Delay(remainingDelayMs, shutdownToken).ConfigureAwait(false);
                }

                Player currentNpc = galaxyManager.playerOps.GetPlayerFromPlayerID(request.GalaxyID, request.NpcID);
                Ship currentPlayerShip = galaxyManager.shipOps.GetShipFromDatabase(request.GalaxyID, request.PlayerShipID, "");
                Ship currentNpcShip = galaxyManager.shipOps.GetShipFromDatabase(request.GalaxyID, request.NpcShipID, "");

                if (CanDeliverReply(currentNpc, currentNpcShip, currentPlayerShip))
                {
                    galaxyManager.communicationsOps.SendNPCHail(request.GalaxyID, currentNpcShip, currentPlayerShip, reply, request.NpcName);
                }
                else
                {
                    LogError(
                        request.GalaxyID,
                        0,
                        request.PlayerID,
                        "AI NPC CHAT DELIVERY",
                        "npc=" + request.NpcID + ", npcShip=" + request.NpcShipID + ", playerShip=" + request.PlayerShipID,
                        GetDeliveryFailureDetail(currentNpc, currentNpcShip, currentPlayerShip),
                        "");
                }
            }
            catch (OperationCanceledException)
            {
                // IIS is shutting down; an optional flavor reply may be safely abandoned.
            }
            finally
            {
                conversationLock.Release();
            }
        }

        internal static bool CanDeliverReply(Player npc, Ship npcShip, Ship playerShip)
        {
            return playerShip != null
                && npc != null
                && npcShip != null
                && (npc.npc || npc.isAlien)
                && npcShip.active
                && !npcShip.disabled
                && npcShip.owningPlayerID == npc.playerID;
        }

        private static string GetDeliveryFailureDetail(Player npc, Ship npcShip, Ship playerShip)
        {
            return "Generated reply was not delivered. "
                + "playerShipFound=" + (playerShip != null)
                + ", npcFound=" + (npc != null)
                + ", npcShipFound=" + (npcShip != null)
                + ", npcRoleValid=" + (npc != null && (npc.npc || npc.isAlien))
                + ", npcShipActive=" + (npcShip != null && npcShip.active)
                + ", npcShipDisabled=" + (npcShip != null && npcShip.disabled)
                + ", npcShipOwnerMatches=" + (npc != null && npcShip != null && npcShip.owningPlayerID == npc.playerID)
                + ".";
        }

        private IAiNpcChatProvider GetActiveProvider()
        {
            if (this.customProvider != null)
            {
                return this.customProvider;
            }

            string providerSetting = ConfigurationManager.AppSettings["AiNpcChatProvider"];
            if (string.Equals(providerSetting, "ChatGPT", StringComparison.OrdinalIgnoreCase))
            {
                return chatGptProvider;
            }

            return geminiProvider;
        }

        private async Task<string> GenerateReplyAsync(ChatRequest request, CancellationToken shutdownToken)
        {
            List<ChatEntry> history = histories.GetOrAdd(request.ConversationKey, _ => new List<ChatEntry>());
            List<KeyValuePair<string, string>> historyEntries;
            lock (history)
            {
                historyEntries = history.Select(h => new KeyValuePair<string, string>(h.Speaker, h.Text)).ToList();
            }

            var context = new AiNpcChatContext
            {
                GalaxyID = request.GalaxyID,
                PlayerID = request.PlayerID,
                PlayerName = request.PlayerName,
                PlayerShipID = request.PlayerShipID,
                PlayerShipName = request.PlayerShipName,
                NpcID = request.NpcID,
                NpcName = request.NpcName,
                NpcShipID = request.NpcShipID,
                NpcShipName = request.NpcShipName,
                NpcFaction = request.NpcFaction,
                AlienClass = request.AlienClass,
                PlayerText = request.PlayerText,
                ConversationKey = request.ConversationKey,
                History = historyEntries
            };

            IAiNpcChatProvider provider = GetActiveProvider();
            string reply = await provider.GenerateReplyAsync(context, shutdownToken).ConfigureAwait(false);
            reply = StripNpcSpeakerLabels(reply, request.NpcName, request.NpcShipName, request.NpcFaction);

            if (string.IsNullOrWhiteSpace(reply))
            {
                throw new InvalidOperationException(provider.ProviderName + " returned an empty or whitespace NPC reply.");
            }

            lock (history)
            {
                history.Add(new ChatEntry("Captain " + request.PlayerName, request.PlayerText));
                history.Add(new ChatEntry(request.NpcName, reply));
                if (history.Count > MaximumHistoryEntries)
                {
                    history.RemoveRange(0, history.Count - MaximumHistoryEntries);
                }
            }

            return reply;
        }

        internal static string StripNpcSpeakerLabels(string reply, string npcName, string npcShipName, int npcFaction)
        {
            if (String.IsNullOrWhiteSpace(reply))
            {
                return reply;
            }

            string clean = Regex.Replace(reply, "[\\r\\n\\t]+", " ");
            clean = Regex.Replace(clean, "\\s{2,}", " ").Trim();

            var speakerLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddSpeakerLabel(speakerLabels, npcName);

            Match parentheticalName = Regex.Match(npcName ?? String.Empty, @"\(([^()]*)\)\s*$");
            if (parentheticalName.Success)
            {
                AddSpeakerLabel(speakerLabels, parentheticalName.Groups[1].Value);
            }

            if (!String.IsNullOrWhiteSpace(npcShipName))
            {
                AddSpeakerLabel(speakerLabels, npcName + " (" + npcShipName + ")");
                if (parentheticalName.Success)
                {
                    AddSpeakerLabel(speakerLabels, parentheticalName.Groups[1].Value + " (" + npcShipName + ")");
                }
            }

            if (npcFaction == Ship.FACTION_POLICE)
            {
                AddSpeakerLabel(speakerLabels, "Police");
                AddSpeakerLabel(speakerLabels, "Imperial police");
            }
            else if (npcFaction == Ship.FACTION_PIRATE)
            {
                AddSpeakerLabel(speakerLabels, "Pirate");
            }

            List<string> orderedLabels = speakerLabels.OrderByDescending(label => label.Length).ToList();
            while (true)
            {
                string matchedLabel = orderedLabels.FirstOrDefault(label =>
                    clean.StartsWith(label + ":", StringComparison.OrdinalIgnoreCase));
                if (matchedLabel == null)
                {
                    break;
                }

                clean = clean.Substring(matchedLabel.Length + 1).TrimStart();
            }

            return clean;
        }

        private static void AddSpeakerLabel(HashSet<string> labels, string label)
        {
            string cleanLabel = (label ?? String.Empty).Trim();
            if (!String.IsNullOrWhiteSpace(cleanLabel))
            {
                labels.Add(cleanLabel);
            }
        }

        internal static string BuildPrompt(ChatRequest request, IEnumerable<ChatEntry> history)
        {
            var context = new AiNpcChatContext
            {
                PlayerName = request.PlayerName,
                PlayerShipName = request.PlayerShipName,
                NpcName = request.NpcName,
                NpcShipName = request.NpcShipName,
                NpcFaction = request.NpcFaction,
                AlienClass = request.AlienClass,
                PlayerText = request.PlayerText,
                History = history.Select(h => new KeyValuePair<string, string>(h.Speaker, h.Text)).ToList()
            };
            return GeminiNpcChatProvider.BuildPrompt(context);
        }

        internal static string ExtractReplyText(JObject responseBody)
        {
            return GeminiNpcChatProvider.ExtractReplyText(responseBody);
        }

        private static string BuildResponseDiagnostic(JObject responseBody)
        {
            string finishReason = (string)responseBody?["candidates"]?[0]?["finishReason"] ?? "none";
            string blockReason = (string)responseBody?["promptFeedback"]?["blockReason"] ?? "none";
            string modelVersion = (string)responseBody?["modelVersion"] ?? "unknown";
            JToken usage = responseBody?["usageMetadata"];
            return "finishReason=" + finishReason
                + ", blockReason=" + blockReason
                + ", modelVersion=" + modelVersion
                + ", usage=" + (usage == null ? "none" : usage.ToString(Newtonsoft.Json.Formatting.None)) + ".";
        }

        private static string GetFallbackReply(ChatRequest request)
        {
            if (!String.IsNullOrWhiteSpace(request.AlienClass))
            {
                return "Your transmission is acknowledged, Captain " + request.PlayerName + ". Interference clouds this channel; hail us again shortly.";
            }

            return "Transmission received. Subspace interference is heavy—try this channel again shortly.";
        }

        private static int GetPositiveSetting(string key, int fallback)
        {
            return Int32.TryParse(ConfigurationManager.AppSettings[key], out int value) && value > 0 ? value : fallback;
        }

        private static string GetFactionName(int faction)
        {
            switch (faction)
            {
                case Ship.FACTION_PIRATE: return "pirate";
                case Ship.FACTION_ALIEN: return "alien";
                case Ship.FACTION_POLICE: return "Imperial police";
                case Ship.FACTION_KAREN: return "Karen";
                case Ship.FACTION_SCRAPS: return "Scraps";
                case Ship.FACTION_TOM: return "Tinfoil Tom";
                case Ship.FACTION_BLORP: return "Blorp";
                default: return "independent NPC";
            }
        }

        internal sealed class ChatEntry
        {
            public ChatEntry(string speaker, string text) { Speaker = speaker; Text = text; }
            public string Speaker { get; private set; }
            public string Text { get; private set; }
        }

        internal sealed class ChatRequest
        {
            public long GalaxyID, PlayerID, PlayerShipID, NpcID, NpcShipID;
            public int NpcFaction;
            public string PlayerName, PlayerShipName, NpcName, NpcShipName, AlienClass, PlayerText, ConversationKey;
        }
    }
}
