using Google.Apis.Auth;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Sectorum.Services
{
    public class GoogleIdentityException : Exception
    {
        public GoogleIdentityException(string message) : base(message) { }
    }

    public class GoogleIdentity
    {
        public string Subject { get; set; }
        public string Email { get; set; }
    }

    public class GoogleIdentityService
    {
        public static string CreateLoginIdBase(string email)
        {
            string localPart = (email ?? "").Split('@')[0].ToLowerInvariant();
            string loginId = Regex.Replace(localPart, "[^a-z0-9]", "");
            if (String.IsNullOrWhiteSpace(loginId))
            {
                loginId = "captain";
            }

            return loginId.Substring(0, Math.Min(loginId.Length, 40));
        }

        public static IList<string> GetAllowedClientIds(string webClientId, string desktopClientId)
        {
            var clientIds = new List<string>();
            foreach (string clientId in new[] { webClientId, desktopClientId })
            {
                string normalizedClientId = (clientId ?? "").Trim();
                if (!String.IsNullOrWhiteSpace(normalizedClientId) &&
                    !clientIds.Exists(existingClientId =>
                        String.Equals(existingClientId, normalizedClientId, StringComparison.Ordinal)))
                {
                    clientIds.Add(normalizedClientId);
                }
            }
            return clientIds;
        }

        public static bool HasConfiguredClientIds()
        {
            return GetAllowedClientIds(
                ConfigurationManager.AppSettings["GoogleClientId"],
                ConfigurationManager.AppSettings["GoogleDesktopClientId"]).Count > 0;
        }

        public async Task<GoogleIdentity> ValidateAsync(string idToken)
        {
            IList<string> clientIds = GetAllowedClientIds(
                ConfigurationManager.AppSettings["GoogleClientId"],
                ConfigurationManager.AppSettings["GoogleDesktopClientId"]);
            if (clientIds.Count == 0)
            {
                throw new InvalidOperationException("No Google OAuth client IDs are configured.");
            }

            if (String.IsNullOrWhiteSpace(idToken) || idToken.Length > 10000)
            {
                throw new GoogleIdentityException("The Google ID token is missing or too large.");
            }

            GoogleJsonWebSignature.Payload payload = await GoogleJsonWebSignature.ValidateAsync(
                idToken,
                new GoogleJsonWebSignature.ValidationSettings
                {
                    Audience = clientIds
                });

            if (String.IsNullOrWhiteSpace(payload.Subject) ||
                String.IsNullOrWhiteSpace(payload.Email) ||
                !payload.EmailVerified ||
                payload.Email.Length > 100)
            {
                throw new GoogleIdentityException("The Google account does not have a usable verified email address.");
            }

            return new GoogleIdentity
            {
                Subject = payload.Subject,
                Email = payload.Email.Trim().ToLowerInvariant()
            };
        }
    }
}
