using System;
using System.Collections.Concurrent;
using System.Web;

namespace Sectorum.Services
{
    public static class ThrottlingService
    {
        private class ThrottleEntry
        {
            public int Count { get; set; }
            public DateTime ExpiresAt { get; set; }
        }

        private static readonly ConcurrentDictionary<string, ThrottleEntry> _entries = new ConcurrentDictionary<string, ThrottleEntry>();

        public static bool IsThrottled(string action, string key, int maxRequests, TimeSpan window)
        {
            string cacheKey = $"{action ?? "unknown"}:{key ?? "unknown"}";
            DateTime now = DateTime.UtcNow;

            ThrottleEntry entry = _entries.AddOrUpdate(
                cacheKey,
                ignored => new ThrottleEntry { Count = 1, ExpiresAt = now.Add(window) },
                (ignored, existing) =>
                {
                    if (now > existing.ExpiresAt)
                    {
                        return new ThrottleEntry { Count = 1, ExpiresAt = now.Add(window) };
                    }
                    return new ThrottleEntry { Count = existing.Count + 1, ExpiresAt = existing.ExpiresAt };
                });

            return entry.Count > maxRequests && now <= entry.ExpiresAt;
        }

        public static bool IsIpThrottled(string action, int maxRequests, TimeSpan window)
        {
            string ip = "unknown";
            var context = HttpContext.Current;
            if (context != null && context.Request != null)
            {
                ip = context.Request.UserHostAddress;
            }
            return IsThrottled(action, ip, maxRequests, window);
        }
        
        public static void Cleanup()
        {
            DateTime now = DateTime.UtcNow;
            foreach (var kvp in _entries)
            {
                if (now > kvp.Value.ExpiresAt)
                {
                    _entries.TryRemove(kvp.Key, out _);
                }
            }
        }
    }
}
