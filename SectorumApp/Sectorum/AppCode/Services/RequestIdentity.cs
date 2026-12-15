using System;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Web;
using Newtonsoft.Json;

namespace Sectorum.Services
{
    public sealed class RequestIdentity
    {
        private const int MaximumRequestIdLength = 100;

        public string NormalizedRequestId { get; private set; }
        public string PayloadHash { get; private set; }
        public bool IsLegacy { get; private set; }
        public bool IsValid { get; private set; }
        public bool HasRequestId { get { return !String.IsNullOrEmpty(NormalizedRequestId); } }

        public RequestIdentity(string requestId, string payloadHash, bool isLegacy)
        {
            string normalizedRequestId;
            IsValid = TryNormalizeId(requestId, out normalizedRequestId);
            NormalizedRequestId = normalizedRequestId;
            PayloadHash = payloadHash ?? String.Empty;
            IsLegacy = isLegacy;
        }

        public static RequestIdentity Extract(HttpRequest request, string commandName, string[] commandArgs)
        {
            string headerId = request == null ? null : request.Headers["X-Sectorum-Request-Id"];
            int legacyBodyIndex = GetLegacyBodyRequestIdIndex(commandName);
            string bodyId = legacyBodyIndex >= 0 && commandArgs != null && commandArgs.Length > legacyBodyIndex
                ? commandArgs[legacyBodyIndex]
                : null;

            string normalizedHeaderId;
            string normalizedBodyId;
            bool headerIsValid = TryNormalizeId(headerId, out normalizedHeaderId);
            bool bodyIsValid = TryNormalizeId(bodyId, out normalizedBodyId);
            bool hasHeaderId = !String.IsNullOrWhiteSpace(headerId);
            bool hasBodyId = !String.IsNullOrWhiteSpace(bodyId);

            RequestIdentity identity = new RequestIdentity(
                hasHeaderId ? headerId : bodyId,
                ComputeCanonicalPayloadHash(commandArgs, legacyBodyIndex),
                !hasHeaderId && hasBodyId);

            identity.IsValid = (!hasHeaderId || headerIsValid)
                && (!hasBodyId || bodyIsValid)
                && (!hasHeaderId || !hasBodyId || String.Equals(normalizedHeaderId, normalizedBodyId, StringComparison.Ordinal));
            return identity;
        }

        public static bool TryNormalizeId(string requestId, out string normalizedRequestId)
        {
            normalizedRequestId = null;
            if (String.IsNullOrWhiteSpace(requestId))
            {
                return true;
            }

            string trimmed = requestId.Trim();
            if (trimmed.Length > MaximumRequestIdLength)
            {
                return false;
            }

            // SQL Server normally uses a case-insensitive collation, so request
            // IDs are explicitly case-insensitive at the protocol boundary too.
            normalizedRequestId = trimmed.ToLowerInvariant();
            return true;
        }

        public static string ComputeCanonicalPayloadHash(string[] commandArgs, int excludedArgumentIndex = -1)
        {
            List<string> normalizedArguments = new List<string>();
            if (commandArgs != null)
            {
                for (int index = 0; index < commandArgs.Length; index++)
                {
                    if (index != excludedArgumentIndex)
                    {
                        normalizedArguments.Add(NormalizeArgument(commandArgs[index]));
                    }
                }
            }

            string canonicalPayload = JsonConvert.SerializeObject(normalizedArguments, Formatting.None);
            using (SHA256 sha = SHA256.Create())
            {
                byte[] bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(canonicalPayload));
                StringBuilder result = new StringBuilder(bytes.Length * 2);
                foreach (byte value in bytes)
                {
                    result.Append(value.ToString("x2", CultureInfo.InvariantCulture));
                }
                return result.ToString();
            }
        }

        private static int GetLegacyBodyRequestIdIndex(string commandName)
        {
            return String.Equals(commandName, "makebuyfromportoffer", StringComparison.OrdinalIgnoreCase)
                || String.Equals(commandName, "makeselltoportoffer", StringComparison.OrdinalIgnoreCase)
                ? 7
                : -1;
        }

        private static string NormalizeArgument(string value)
        {
            decimal numericValue;
            if (Decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out numericValue))
            {
                return numericValue.ToString("G29", CultureInfo.InvariantCulture);
            }

            return value ?? String.Empty;
        }
    }
}
