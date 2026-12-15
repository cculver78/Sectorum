using System;
using System.Collections.Generic;
using System.Configuration;
using System.Threading;
using System.Threading.Tasks;

namespace Sectorum.Services
{
    public sealed class ChatGptGalaxyDirectorProvider : IAiGalaxyDirectorProvider
    {
        public const string DefaultModel = "gpt-5.6-luna";
        public const string DefaultFallbackModel = "gpt-5.5";
        public const string DefaultReasoningEffort = "medium";

        private readonly ChatGptTokenRefreshManager _tokenManager;
        private readonly ChatGptModelDiscoveryService _modelDiscovery;
        private readonly ChatGptResponsesClient _responsesClient;

        public ChatGptGalaxyDirectorProvider(
            ChatGptTokenRefreshManager tokenManager,
            ChatGptModelDiscoveryService modelDiscovery = null,
            ChatGptResponsesClient responsesClient = null)
        {
            _tokenManager = tokenManager ?? throw new ArgumentNullException(nameof(tokenManager));
            _modelDiscovery = modelDiscovery ?? new ChatGptModelDiscoveryService(tokenManager);
            _responsesClient = responsesClient ?? new ChatGptResponsesClient();
        }

        public string ProviderName => "ChatGPT";

        public bool IsConfigured
        {
            get
            {
                var metadata = _tokenManager.CredentialStore.GetInstallationMetadata();
                return metadata != null
                    && string.Equals(metadata.ConnectionState, "connected", StringComparison.OrdinalIgnoreCase)
                    && !string.IsNullOrWhiteSpace(metadata.IssuedClientId);
            }
        }

        public async Task<string> GenerateDirectorProposalAsync(string systemInstructions, string snapshotJson, CancellationToken cancellationToken)
        {
            ChatGptRequestSettings settings = ChatGptRequestSettings.ForGalaxyDirector(key => ConfigurationManager.AppSettings[key]);

            settings = settings.WithResolvedModel(await _modelDiscovery.ResolveModelAsync(
                settings.Model, settings.FallbackModel, cancellationToken).ConfigureAwait(false));
            string accessToken = await _tokenManager.GetValidAccessTokenAsync(cancellationToken).ConfigureAwait(false);

            var turns = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>("user", "CURRENT WORLD SNAPSHOT:\n" + snapshotJson)
            };

            return await _responsesClient.GenerateResponseAsync(
                accessToken,
                settings.Model,
                settings.ReasoningEffort,
                systemInstructions,
                turns,
                cancellationToken).ConfigureAwait(false);
        }
    }
}
