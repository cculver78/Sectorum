using System;
using System.Collections.Generic;
using System.Data;
using System.Security.Cryptography;
using Sectorum.Models;

namespace Sectorum.Services
{
    public class PveObjectiveService : SectorumService
    {
        private GalaxyManager galaxyManager = null;

        public PveObjectiveService(GalaxyManager gm) : base()
        {
            this.galaxyManager = gm;
        }

        public string DamageAndClearObjective(long galaxyID, Player attacker, Ship attackerShip, Sector sector, SectorItem objective, int damage, int turnCost)
        {
            if (objective == null || !objective.IsPveObjective)
            {
                return ProtocolCodes.FAILURE;
            }

            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            int threatLevel = galaxyManager.galaxyOps.GetEffectivePveThreatLevel(galaxy);
            int fuelCost = Math.Max(1, galaxy.GetIntProperty("pveObjectiveFuelPerAttack", 1));
            if (attackerShip.fighters <= 0)
            {
                return "NOFIGHTERS";
            }
            if (attackerShip.fuelHolds < fuelCost)
            {
                return "NOFUEL";
            }

            // re-read from db to be safe and to get original item data for optimistic concurrency
            DataTable dt = db.ExecuteStoredProcedure("GetSectorItem", new Dictionary<string, dynamic> { { "@SectorItemID", objective.sectorItemID } });
            if (dt.Rows.Count == 0)
            {
                return ProtocolCodes.FAILURE;
            }

            SectorItem currentObjective = SectorItem.LoadSectorItem(dt.Rows[0]);
            string originalItemData = currentObjective.itemData ?? "";
            PveObjectiveState pveState = currentObjective.PveState;

            if (pveState.state == "cleared" || pveState.rewardGranted)
            {
                return "CLEARED";
            }

            int originalFuelHolds = attackerShip.fuelHolds;
            int originalShields = attackerShip.shields;
            int originalFighters = attackerShip.fighters;
            int defenseDamage = CalculateObjectiveDefenseDamage(galaxy, currentObjective, pveState, threatLevel);
            CalculateObjectiveDefenseLosses(
                originalShields,
                originalFighters,
                defenseDamage,
                out int shieldsLost,
                out int fightersLost,
                out int remainingShields,
                out int remainingFighters);

            // apply damage limit to the current health before attack
            int appliedDamage = Math.Min(damage, pveState.currentHealth);
            pveState.currentHealth -= appliedDamage;
            
            if (appliedDamage > 0)
            {
                pveState.lastDamagedDate = DateTime.UtcNow;
                pveState.lastDamagedPlayerID = attacker.playerID;
            }

            bool cleared = pveState.currentHealth <= 0;
            int creditReward = 0;
            int xpReward = 0;
            string rareDropItemKey = null;

            if (cleared)
            {
                pveState.state = "cleared";
                pveState.clearedDate = DateTime.UtcNow;
                pveState.lastClearedPlayerID = attacker.playerID;
                pveState.lastClearedCorporationID = attacker.corporationID;
                pveState.rewardGranted = true; // explicitly marking as granted

                // calculate respawn eligibility
                int respawnHours = objective.IsPirateNest ? 
                    galaxy.GetIntProperty("pvePirateNestRespawnHours", 24) : 
                    galaxy.GetIntProperty("pveAlienOutpostRespawnHours", 36);

                pveState.respawnEligibleDate = DateTime.UtcNow.AddHours(respawnHours);

                creditReward = Math.Min(threatLevel >= 2 ? 25000 : 12500, 5000 + (threatLevel * 5000));
                xpReward = Math.Min(threatLevel >= 2 ? 100 : 50, 20 + (threatLevel * 15));
                rareDropItemKey = SelectRareDrop(galaxy, currentObjective, threatLevel, attackerShip);
            }

            string updatedItemData = pveState.ToJson();

            // Commit the state transition, turn cost, reward, and clear progress together.
            string sql = @"
                SET XACT_ABORT ON;
                BEGIN TRANSACTION;

                UPDATE SectorItem 
                SET ItemData = @UpdatedItemData, ItemCount = @ItemCount
                WHERE SectorItemID = @SectorItemID 
                  AND GalaxyID = @GalaxyID
                  AND ISNULL(ItemData, '') = @OriginalItemData;

                IF @@ROWCOUNT = 0
                BEGIN
                    ROLLBACK TRANSACTION;
                    SELECT CAST(0 AS int) AS Applied;
                    RETURN;
                END;

                UPDATE Player
                SET TurnsLeft = TurnsLeft - @TurnCost,
                    Experience = Experience + @XpReward
                WHERE PlayerID = @PlayerID
                  AND GalaxyID = @GalaxyID
                  AND TurnsLeft >= @TurnCost;

                IF @@ROWCOUNT = 0
                BEGIN
                    ROLLBACK TRANSACTION;
                    SELECT CAST(0 AS int) AS Applied;
                    RETURN;
                END;

                UPDATE Ship
                SET Credits = Credits + @CreditReward,
                    FuelHolds = FuelHolds - @FuelCost,
                    Shields = @Shields,
                    Fighters = @Fighters
                WHERE ShipID = @ShipID
                  AND GalaxyID = @GalaxyID
                  AND OwningPlayerID = @PlayerID
                  AND FuelHolds = @OriginalFuelHolds
                  AND Shields = @OriginalShields
                  AND Fighters = @OriginalFighters
                  AND FuelHolds >= @FuelCost;

                IF @@ROWCOUNT = 0
                BEGIN
                    ROLLBACK TRANSACTION;
                    SELECT CAST(0 AS int) AS Applied;
                    RETURN;
                END;

                IF @ObjectiveCleared = 1
                BEGIN
                    UPDATE PvePlayerStats WITH (UPDLOCK, HOLDLOCK)
                    SET ObjectivesCleared = ObjectivesCleared + 1
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;

                    IF @@ROWCOUNT = 0
                        INSERT INTO PvePlayerStats (GalaxyID, PlayerID, ObjectivesCleared)
                        VALUES (@GalaxyID, @PlayerID, 1);
                END;

                IF @RareDropItemKey IS NOT NULL
                BEGIN
                    DECLARE @RareInventoryID BIGINT;
                    SELECT TOP (1) @RareInventoryID = InventoryID
                    FROM Inventory WITH (UPDLOCK, HOLDLOCK)
                    WHERE GalaxyID = @GalaxyID
                      AND ShipID = @ShipID
                      AND OwningPlayerID = @PlayerID
                      AND ItemKey = @RareDropItemKey
                      AND ItemDetails = ''
                    ORDER BY InventoryID;

                    IF @RareInventoryID IS NULL
                        INSERT INTO Inventory
                            (GalaxyID, ShipID, PlanetID, PortID, OwningPlayerID, ItemKey, ItemDetails, Count, DamagedCount)
                        VALUES
                            (@GalaxyID, @ShipID, 0, 0, @PlayerID, @RareDropItemKey, '', 1, 0);
                    ELSE
                        UPDATE Inventory SET Count = Count + 1 WHERE InventoryID = @RareInventoryID;
                END;

                COMMIT TRANSACTION;
                SELECT CAST(1 AS int) AS Applied;";

            var p = new Dictionary<string, object>
            {
                { "@UpdatedItemData", updatedItemData },
                { "@ItemCount", pveState.currentHealth },
                { "@SectorItemID", currentObjective.sectorItemID },
                { "@OriginalItemData", originalItemData },
                { "@GalaxyID", galaxyID },
                { "@PlayerID", attacker.playerID },
                { "@ShipID", attackerShip.shipID },
                { "@TurnCost", turnCost },
                { "@FuelCost", fuelCost },
                { "@OriginalFuelHolds", originalFuelHolds },
                { "@OriginalShields", originalShields },
                { "@OriginalFighters", originalFighters },
                { "@Shields", remainingShields },
                { "@Fighters", remainingFighters },
                { "@CreditReward", creditReward },
                { "@XpReward", xpReward },
                { "@ObjectiveCleared", cleared ? 1 : 0 },
                { "@RareDropItemKey", (object)rareDropItemKey ?? DBNull.Value }
            };

            DataTable result = db.ExecuteSQL(sql, p);
            bool updateApplied = result.Rows.Count > 0 && Convert.ToInt32(result.Rows[0]["Applied"]) == 1;
            if (!updateApplied)
            {
                DataTable refreshed = db.ExecuteStoredProcedure("GetSectorItem", new Dictionary<string, dynamic> { { "@SectorItemID", objective.sectorItemID } });
                if (refreshed.Rows.Count > 0 && SectorItem.LoadSectorItem(refreshed.Rows[0]).PveState.state == "cleared")
                {
                    return "CLEARED";
                }

                return ProtocolCodes.FAILURE;
            }

            // Sync the object in memory
            objective.itemData = updatedItemData;
            objective.itemCount = pveState.currentHealth;
            sector.UpdateSectorItem(objective);
            attacker.turnsLeft -= turnCost;
            attacker.experience += xpReward;
            attackerShip.fuelHolds -= fuelCost;
            attackerShip.shields = remainingShields;
            attackerShip.fighters = remainingFighters;
            attackerShip.credits += creditReward;
            AddRareDropToShipCache(attackerShip, attacker.playerID, galaxyID, rareDropItemKey);

            if (cleared)
            {
                galaxyManager.pveProgressService.RecordEvent(galaxyID, attacker, "ObjectiveCleared", objective.sectorItemID, sector.sectorNumber, 1, threatLevel);
                galaxyManager.AddGalaxyLogEntry(galaxyID, attacker.playerID, false, attacker.playerName + " clears a PvE threat objective in Sector #" + sector.sectorNumber + ".");

                return "CLEARED|" + creditReward + "|" + xpReward + "|" + (rareDropItemKey ?? "")
                    + "|" + shieldsLost + "|" + fightersLost + "|" + fuelCost;
            }
            else
            {
                if (appliedDamage > 0)
                {
                    galaxyManager.pveProgressService.RecordEvent(galaxyID, attacker, "ObjectiveDamaged", objective.sectorItemID, sector.sectorNumber, appliedDamage, threatLevel);
                }
                return $"DAMAGED|{appliedDamage}|{pveState.currentHealth}|{shieldsLost}|{fightersLost}|{fuelCost}";
            }
        }

        public static int CalculateObjectiveDefenseDamage(Galaxy galaxy, SectorItem objective, PveObjectiveState state, int threatLevel)
        {
            int standardDamage = galaxy.GetIntProperty("pveObjectiveDefenseDamage", 15);
            int extremeDamage = galaxy.GetIntProperty("pveExtremeObjectiveDefenseDamage", 30);
            int baseDamage = threatLevel >= 2 ? extremeDamage : standardDamage;
            if (objective != null && objective.IsAlienOutpost)
            {
                baseDamage = Convert.ToInt32(Math.Ceiling(baseDamage * 1.25));
            }

            double integrityRatio = state == null || state.maximumHealth <= 0
                ? 1.0
                : Math.Max(0.35, Math.Min(1.0, state.currentHealth / (double)state.maximumHealth));
            return Math.Max(1, Convert.ToInt32(Math.Ceiling(baseDamage * integrityRatio)));
        }

        public static void CalculateObjectiveDefenseLosses(
            int shields,
            int fighters,
            int damage,
            out int shieldsLost,
            out int fightersLost,
            out int remainingShields,
            out int remainingFighters)
        {
            shieldsLost = Math.Min(Math.Max(0, shields), Math.Max(0, damage));
            remainingShields = Math.Max(0, shields - shieldsLost);

            int remainingDamage = Math.Max(0, damage - shieldsLost);
            fightersLost = Math.Min(Math.Max(0, fighters), remainingDamage);
            remainingFighters = Math.Max(0, fighters - fightersLost);
        }

        private static string SelectRareDrop(Galaxy galaxy, SectorItem objective, int threatLevel, Ship ship)
        {
            if (threatLevel < 2)
            {
                return null;
            }

            int chancePercent = Math.Max(0, Math.Min(100, galaxy.GetIntProperty("pveRareDropChancePct", 10)));
            if (GetRandomNumber(100) >= chancePercent)
            {
                return null;
            }

            string[] itemKeys = objective.IsPirateNest
                ? new[] { "itemBloomMissile", "itemRedMatterDevice" }
                : new[] { "itemPhotonMissile", "itemSubspaceProbeBlade" };

            int pick = GetRandomNumber(itemKeys.Length);
            string chosen = itemKeys[pick];

            // If the ship is at its class max for the chosen item, try the other
            int maxAllowed = ship.shipClass.GetInventoryItemMax(chosen);
            if (maxAllowed > 0 && ship.GetInventoryCount(chosen, true) >= maxAllowed)
            {
                string alternate = itemKeys[(pick + 1) % itemKeys.Length];
                int altMax = ship.shipClass.GetInventoryItemMax(alternate);
                if (altMax > 0 && ship.GetInventoryCount(alternate, true) >= altMax)
                {
                    return null; // both items at max, no drop
                }
                chosen = alternate;
            }

            return chosen;
        }

        private static int GetRandomNumber(int exclusiveMaximum)
        {
            byte[] bytes = new byte[4];
            using (RandomNumberGenerator random = RandomNumberGenerator.Create())
            {
                random.GetBytes(bytes);
            }

            return (int)(BitConverter.ToUInt32(bytes, 0) % (uint)exclusiveMaximum);
        }

        private static void AddRareDropToShipCache(Ship ship, long playerID, long galaxyID, string itemKey)
        {
            if (itemKey == null)
            {
                return;
            }

            Inventory inventory = ship.GetInventory(itemKey, false);
            if (inventory == null)
            {
                inventory = Inventory.CreateInventory(itemKey, galaxyID, ship.shipID, 0, 0, playerID, "", false);
                ship.inventory.Add(inventory);
            }
            else
            {
                inventory.count++;
            }
        }
    }
}
