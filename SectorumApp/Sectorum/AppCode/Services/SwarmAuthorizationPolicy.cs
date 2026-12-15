using System;
using System.Collections.Generic;
using Sectorum.Models;
using Sectorum.Util;

namespace Sectorum.Services
{
    /// <summary>
    /// Controls access to the S.W.A.R.M. command interface.
    ///
    /// The pilot allowlist (chuck, mike) is RETIRED from all runtime paths.
    /// SWARM access is now determined by:
    ///   user.isAdmin OR HasActiveEntitlement("command_interface")
    ///
    /// IsPilotAccount is preserved for historical reference and test coverage
    /// but has no runtime callers. CanCreateAccount still blocks SWARM-sourced
    /// account creation. IsSwarmSource is used throughout for client identification.
    /// </summary>
    internal static class SwarmAuthorizationPolicy
    {
        // Historical pilot allowlist. No longer participates in any runtime
        // access decisions. Kept for reference and backward-compatible tests.
        private static readonly HashSet<string> PilotLoginIDs = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chuck",
            "mike",
        };

        internal static bool IsSwarmSource(string appSource)
        {
            return String.Equals(InputValidator.ParseClientSource(appSource), "SWARM", StringComparison.Ordinal);
        }

        internal static bool IsPilotAccount(SectorumUser user)
        {
            return user != null
                && !String.IsNullOrWhiteSpace(user.loginID)
                && PilotLoginIDs.Contains(user.loginID.Trim());
        }

        internal static bool CanCreateAccount(string appSource)
        {
            return !IsSwarmSource(appSource);
        }
    }
}
