using Newtonsoft.Json;
using System;
using System.Security.Cryptography;
using System.Text;

namespace Sectorum.Models
{
    public class PveObjectiveState
    {
        public int version { get; set; }
        public string instanceID { get; set; }
        public int generation { get; set; }
        public string state { get; set; } // "active", "cleared"
        public int currentHealth { get; set; }
        public int maximumHealth { get; set; }
        public DateTime? spawnDate { get; set; }
        public DateTime? clearedDate { get; set; }
        public DateTime? respawnEligibleDate { get; set; }
        public DateTime? lastDamagedDate { get; set; }
        public long lastDamagedPlayerID { get; set; }
        public long lastClearedPlayerID { get; set; }
        public long lastClearedCorporationID { get; set; }
        public bool rewardGranted { get; set; }
        public int threatTier { get; set; }

        public static PveObjectiveState Parse(string itemData, long sectorItemID = 0, int fallbackHealth = 1000)
        {
            if (string.IsNullOrWhiteSpace(itemData))
            {
                return CreateDefault(sectorItemID, fallbackHealth);
            }

            try
            {
                // Simple backward compatibility for existing unformatted strings or legacy data
                if (!itemData.Trim().StartsWith("{"))
                {
                    return CreateDefault(sectorItemID, fallbackHealth);
                }

                var state = JsonConvert.DeserializeObject<PveObjectiveState>(itemData);
                if (state == null || string.IsNullOrEmpty(state.instanceID))
                {
                    return CreateDefault(sectorItemID, fallbackHealth);
                }
                return state;
            }
            catch
            {
                return CreateDefault(sectorItemID, fallbackHealth);
            }
        }

        private static PveObjectiveState CreateDefault(long sectorItemID, int fallbackHealth)
        {
            int health = fallbackHealth > 0 ? fallbackHealth : 1000;
            return new PveObjectiveState
            {
                version = 1,
                instanceID = CreateLegacyInstanceID(sectorItemID),
                generation = 1,
                state = "active",
                currentHealth = health,
                maximumHealth = health,
                spawnDate = DateTime.UtcNow,
                clearedDate = null,
                respawnEligibleDate = null,
                lastDamagedDate = null,
                lastDamagedPlayerID = 0,
                lastClearedPlayerID = 0,
                lastClearedCorporationID = 0,
                rewardGranted = false,
                threatTier = 1
            };
        }

        private static string CreateLegacyInstanceID(long sectorItemID)
        {
            if (sectorItemID <= 0)
            {
                return Guid.NewGuid().ToString();
            }

            using (MD5 md5 = MD5.Create())
            {
                byte[] value = Encoding.UTF8.GetBytes("pve-objective-" + sectorItemID);
                return new Guid(md5.ComputeHash(value)).ToString();
            }
        }

        public string ToJson()
        {
            return JsonConvert.SerializeObject(this);
        }

        public void ResetForRespawn()
        {
            this.version = 1;
            this.instanceID = Guid.NewGuid().ToString();
            this.generation++;
            this.state = "active";
            // health and threatTier will be set by the spawner
            this.spawnDate = DateTime.UtcNow;
            this.clearedDate = null;
            this.respawnEligibleDate = null;
            this.lastDamagedDate = null;
            this.lastDamagedPlayerID = 0;
            this.lastClearedPlayerID = 0;
            this.lastClearedCorporationID = 0;
            this.rewardGranted = false;
        }
    }
}
