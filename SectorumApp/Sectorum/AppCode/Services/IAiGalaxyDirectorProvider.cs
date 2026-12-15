using System.Threading;
using System.Threading.Tasks;

namespace Sectorum.Services
{
    public interface IAiGalaxyDirectorProvider
    {
        string ProviderName { get; }
        bool IsConfigured { get; }
        Task<string> GenerateDirectorProposalAsync(string systemInstructions, string snapshotJson, CancellationToken cancellationToken);
    }
}
