using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Sectorum.Services
{
    public sealed class AiNpcChatContext
    {
        public long GalaxyID { get; set; }
        public long PlayerID { get; set; }
        public string PlayerName { get; set; }
        public long PlayerShipID { get; set; }
        public string PlayerShipName { get; set; }
        public long NpcID { get; set; }
        public string NpcName { get; set; }
        public long NpcShipID { get; set; }
        public string NpcShipName { get; set; }
        public int NpcFaction { get; set; }
        public string AlienClass { get; set; }
        public string PlayerText { get; set; }
        public string ConversationKey { get; set; }
        public IReadOnlyList<KeyValuePair<string, string>> History { get; set; }
    }

    public interface IAiNpcChatProvider
    {
        string ProviderName { get; }
        bool IsConfigured { get; }
        Task<string> GenerateReplyAsync(AiNpcChatContext context, CancellationToken cancellationToken);
    }
}
