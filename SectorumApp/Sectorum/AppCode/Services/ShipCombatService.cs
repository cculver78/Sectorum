using Microsoft.Ajax.Utilities;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Numerics;
using System.Web;
using System.Web.UI.WebControls;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum.Util;
using System.Drawing;
using System.Collections.Concurrent;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Threading.Tasks;

namespace Sectorum.Services
{
    public class ShipCombatService : SectorumService
    {
        private const int MultiPlayerMutationTimeoutMs = 10000;
        GalaxyManager galaxyManager = null;
        private readonly ConcurrentDictionary<string, byte> pendingHostileEncounters = new ConcurrentDictionary<string, byte>();

        public ShipCombatService(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        internal static List<Player> GetOrderedHumanPlayersForMutation(IEnumerable<Player> players)
        {
            return (players ?? Enumerable.Empty<Player>())
                .Where(player => Player.IsRealPlayer(player) && player.userID > 0 && player.playerID > 0)
                .GroupBy(player => player.playerID)
                .Select(group => group.OrderBy(player => player.userID).First())
                .OrderBy(player => player.playerID)
                .ToList();
        }

        private bool TryAcquirePlayerMutationScopes(long galaxyID, IEnumerable<Player> players, List<PlayerMutationScope> scopes)
        {
            Stopwatch lockWaitTimer = Stopwatch.StartNew();
            foreach (Player target in GetOrderedHumanPlayersForMutation(players))
            {
                int remainingTimeoutMs = Math.Max(0, MultiPlayerMutationTimeoutMs - (int)Math.Min(MultiPlayerMutationTimeoutMs, lockWaitTimer.ElapsedMilliseconds));
                PlayerMutationScope scope = new PlayerMutationScope(
                    galaxyID,
                    target.userID,
                    target.playerID,
                    timeoutMs: remainingTimeoutMs);
                scopes.Add(scope);
                if (!scope.IsAcquired)
                {
                    return false;
                }
            }

            return true;
        }

        private static void ReleasePlayerMutationScopes(List<PlayerMutationScope> scopes)
        {
            for (int i = scopes.Count - 1; i >= 0; i--)
            {
                scopes[i].Dispose();
            }
        }

        private Player ReloadHumanPlayerForMutation(long galaxyID, Player player)
        {
            if (!Player.IsRealPlayer(player) || player.userID <= 0 || player.playerID <= 0)
            {
                return player;
            }

            return galaxyManager.playerOps.ReloadPlayerForMutation(galaxyID, player.userID, player.playerID);
        }

        public bool HasPendingHostileEncounter(long galaxyID, IEnumerable<long> shipIDs)
        {
            if (shipIDs == null) return false;
            return shipIDs.Any(shipID => pendingHostileEncounters.Keys.Any(key =>
                key.StartsWith(galaxyID + ":" + shipID + ":", StringComparison.Ordinal)));
        }

        public void ScheduleHostileEncounter(long galaxyID, long defendingShipID, int sectorNumber, SectorumUser user)
        {
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Ship defendingShip = player?.GetShip(defendingShipID);
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache?.galaxy;

            if (player == null || defendingShip == null || sector == null || sector.safeZone
                || (!defendingShip.Location.IsInCore || defendingShip.currentSectorNumber != sectorNumber) || defendingShip.currentPortID != 0
                || defendingShip.currentPlanetID != 0 || defendingShip.disabled || defendingShip.destroyed
                || defendingShip.cloaked
                || defendingShip.ShipHasInventory("crewDiplomat", false)
                || defendingShip.ShipHasInventory("artifactCosmicResonator", false))
            {
                return;
            }

            if (galaxy != null && player.HasRookieProtection(galaxy))
            {
                return;
            }

            if (galaxy != null && sector.IsImperialSpace && player.alignment > galaxy.GetIntProperty("robStealAlignmentThreshold"))
            {
                return;
            }

            Ship hostileShip = sector.GetShipsInSector(true, true, true, true, true)
                .FirstOrDefault(candidate =>
                {
                    if (candidate.shipID == defendingShipID || candidate.disabled || candidate.destroyed || candidate.cloaked
                        || candidate.currentPortID != 0 || candidate.currentPlanetID != 0 || candidate.shipClassKey == "shipPolice")
                    {
                        return false;
                    }

                    if (candidate.IsPirateShip || candidate.npcFaction == Ship.FACTION_PIRATE)
                    {
                        return true;
                    }

                    if (candidate.owningPlayerIsAlien || candidate.npcFaction == Ship.FACTION_ALIEN)
                    {
                        AlienClass alienClass = candidate.GetAlienClassForShip();
                        if (alienClass != null && !alienClass.isPassive
                            && !alienClass.ClassLikesPlayer(player)
                            && alienClass.ClassDislikesPlayer(player))
                        {
                            return true;
                        }
                    }

                    return false;
                });

            if (hostileShip == null)
            {
                return;
            }

            string encounterKey = galaxyID + ":" + defendingShipID + ":" + sectorNumber;
            if (!pendingHostileEncounters.TryAdd(encounterKey, 0))
            {
                return;
            }

            long hostileShipID = hostileShip.shipID;
            string hostileShipName = hostileShip.shipName;

            // Broadcast authoritative warning to player before the attack countdown begins.
            // Clients poll every 4-8 seconds. The server delay must exceed the maximum poll
            // interval so the warning is guaranteed to arrive before the attack executes.
            // Server waits 13 seconds total; the client displays a ~5-second countdown
            // from the moment it receives the warning (which will be 4-8 seconds into the
            // server delay).
            int warningCountdownSeconds = 5;
            int serverDelayMs = 13000;
            Message warningMessage = new Message(galaxyID, 0, player.playerID, Constants.MESSAGE_TYPE_PLAYER, "hostilewarning", $"{hostileShipID}|{warningCountdownSeconds}|{sectorNumber}");
            warningMessage.fromShipID = hostileShipID;
            warningMessage.shipName = hostileShipName;
            galaxyManager.messenger.SendPlayerMessage(galaxyID, player.playerID, warningMessage, false);

            Task.Run(async () =>
            {
                try
                {
                    await Task.Delay(serverDelayMs).ConfigureAwait(false);

                    Player currentPlayer = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
                    Ship currentDefender = currentPlayer?.GetShip(defendingShipID);
                    if (currentPlayer == null || currentDefender == null
                        || currentPlayer.currentShipID != defendingShipID
                        || (!currentDefender.Location.IsInCore || currentDefender.currentSectorNumber != sectorNumber)
                        || currentDefender.currentPortID != 0 || currentDefender.currentPlanetID != 0
                        || currentDefender.disabled || currentDefender.destroyed
                        || currentDefender.cloaked)
                    {
                        return;
                    }

                    if (galaxy != null && currentPlayer.HasRookieProtection(galaxy))
                    {
                        return;
                    }

                    string result;
                    using (PlayerMutationScope scope = new PlayerMutationScope(galaxyID, currentPlayer.userID, timeoutMs: 5000))
                    {
                        if (!scope.IsAcquired)
                        {
                            LogError(galaxyID, 0, currentPlayer.playerID, "ScheduleHostileEncounter", encounterKey, "Failed to acquire player mutation lock for retaliation attack", "");
                            return;
                        }

                        currentPlayer = galaxyManager.playerOps.ReloadPlayerForMutation(galaxyID, currentPlayer.userID);
                        currentDefender = currentPlayer?.GetShip(defendingShipID);
                        if (currentPlayer == null || currentDefender == null
                            || currentPlayer.currentShipID != defendingShipID
                            || (!currentDefender.Location.IsInCore || currentDefender.currentSectorNumber != sectorNumber)
                            || currentDefender.currentPortID != 0 || currentDefender.currentPlanetID != 0
                            || currentDefender.disabled || currentDefender.destroyed
                            || currentDefender.cloaked
                            || (galaxy != null && currentPlayer.HasRookieProtection(galaxy)))
                        {
                            return;
                        }

                        result = AttackShipInternal(galaxyID, hostileShipID, defendingShipID, 0, true, user);
                    }
                    if (string.IsNullOrEmpty(result) || result == "0" || result == "NOTARGET"
                        || result == ProtocolCodes.FAILURE || result == ProtocolCodes.IN_BATTLE)
                    {
                        return;
                    }

                    Message message = new Message(galaxyID, 0, currentPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "hostileattack", "", result);
                    message.fromShipID = hostileShipID;
                    message.shipName = hostileShipName;
                    galaxyManager.messenger.SendPlayerMessage(galaxyID, currentPlayer.playerID, message, false);
                }
                catch (Exception ex)
                {
                    LogError(galaxyID, 0, player.playerID, "ScheduleHostileEncounter", encounterKey, ex.Message, ex.StackTrace);
                }
                finally
                {
                    pendingHostileEncounters.TryRemove(encounterKey, out _);
                }
            });
        }

        private static bool IsTrainingDrone(Ship ship)
        {
            return ship != null
                && (ship.shipName.Contains("Training Drone") || ship.originalOwnerName.Contains("Malfunctioning Drone"));
        }

        private String GetPvPDisabledActionResultMessage(long shipID, int sectorNumber, String message = "PVP IS DISABLED IN THIS GALAXY.")
        {
            ShipActionResult result = new ShipActionResult(shipID, sectorNumber);
            result.attackerResult = "SAFE";
            result.defenderResult = "SAFE";
            return message + Constants.TW_SEPARATOR + result.ToJson(true);
        }

        private bool IsPveBountyTarget(Player player, Ship ship)
        {
            return player != null && ship != null && (player.isAlien || player.npc || ship.IsPirateShip);
        }

        private string ApplyPveKillReward(Galaxy galaxy, Player attacker, Ship attackerShip, Player defender, Ship defenderShip)
        {
            int threatLevel = galaxyManager.galaxyOps.GetEffectivePveThreatLevel(galaxy);
            if (threatLevel <= 0 || attacker == null || attackerShip == null || !IsPveBountyTarget(defender, defenderShip))
            {
                return "";
            }

            int xpReward = defender.isAlien ? 8 : 5;
            int creditReward = defender.isAlien ? 900 : 650;

            if (defenderShip.shipClass != null)
            {
                xpReward += Math.Max(0, defenderShip.shipClass.maxFighters / 250);
                creditReward += Math.Max(0, defenderShip.shipClass.maxFighters * 2);
            }

            xpReward *= threatLevel;
            creditReward *= threatLevel;

            xpReward = Math.Min(xpReward, threatLevel >= 2 ? 60 : 30);
            creditReward = Math.Min(creditReward, threatLevel >= 2 ? 12000 : 6000);

            attacker.experience += xpReward;
            attackerShip.credits += creditReward;
            Ship.SaveShip(attackerShip);

            bool isTraining = defender.playerName != null && (defender.playerName.Contains("Training Drone") || defender.playerName.Contains("Test"));
            bool isUnpiloted = defender.currentShipID != defenderShip.shipID;
            bool isNpcTarget = defender.npc || defender.isAlien;

            if (isNpcTarget && !isTraining && !isUnpiloted)
            {
                string eventType = defender.isAlien ? "AlienKill" : "PirateKill";
                galaxyManager.pveProgressService.RecordEvent(galaxy.galaxyID, attacker, eventType, defender.playerID, defenderShip.currentSectorNumber ?? 0, 1, threatLevel);
            }

            return $"\n-- PVE BOUNTY PAID: {creditReward} CREDITS AND {xpReward} XP.";
        }

        public String DoBattleInProgressCheck(long galaxyID, long playerID)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);

            if (galaxyCache.playersInBattle.ContainsKey(playerID))
            {
                DateTime battleDate = galaxyCache.playersInBattle[playerID];

                if ((DateTime.Now - battleDate).TotalSeconds >= 5.0)
                {
                    galaxyCache.playersInBattle.Remove(playerID);
                }
                else
                {
                    return "INBATTLE";
                }
            }

            return "";
        }

        public String AttackFighters(long galaxyID, long shipID, int sectorNumber, long sectorItemID, SectorumUser user)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Ship ship = player.ships[shipID];
            Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);

            if (player.turnsLeft >= galaxy.GetIntProperty("turnsToAttack"))
            {
                SectorItem targetFighters = sector.GetSectorItem(sectorItemID);

                if (targetFighters != null && targetFighters.itemKey == "fighters") 
                {
                    if (player.HasRookieProtection(galaxy))
                    {
                        ShipActionResult rookieResult = new ShipActionResult(ship.shipID, ship.currentSectorNumber ?? 0);
                        rookieResult.attackerResult = "SAFE";
                        rookieResult.defenderResult = "SAFE";
                        return "You have a Federation Flight Permit (Rookie Protection) and cannot initiate attacks." + Constants.TW_SEPARATOR + rookieResult.ToJson(true);
                    }

                    long targetOwnerID = targetFighters.owningPlayerID;
                    if (targetOwnerID > 0)
                    {
                        Player targetOwner = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, targetOwnerID);
                        if (targetOwner == null)
                        {
                            targetOwner = galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, targetOwnerID, "");
                        }

                        if (targetOwner != null && Player.IsRealPlayer(targetOwner) && !Player.CanPlayerHarmPlayer(galaxy, player, targetOwner))
                        {
                            return GetPvPDisabledActionResultMessage(ship.shipID, ship.currentSectorNumber ?? 0, "YOU CANNOT ATTACK OTHER PLAYERS' FIGHTERS IN A PVE GALAXY.");
                        }

                        if (targetOwner != null && targetOwner.HasRookieProtection(galaxy))
                        {
                            ShipActionResult targetRookieResult = new ShipActionResult(ship.shipID, ship.currentSectorNumber ?? 0);
                            targetRookieResult.attackerResult = "SAFE";
                            targetRookieResult.defenderResult = "SAFE";
                            return targetOwner.playerName + " has a Federation Flight Permit (Rookie Protection). You cannot attack their fighters." + Constants.TW_SEPARATOR + targetRookieResult.ToJson(true);
                        }
                    }

                    double odds = 1.0;
                    String stepName = "";

                    if (targetFighters.itemData.Contains("offensive"))
                    {
                        odds = galaxy.GetDoubleProperty("offensiveFighterOdds");
                        stepName = "5A";
                    }
                    else if (targetFighters.itemData.Contains("defensive"))
                    {
                        odds = galaxy.GetDoubleProperty("defensiveFighterOdds");
                        stepName = "5B";
                    }
                    else if (targetFighters.itemData.Contains("toll"))
                    {
                        odds = galaxy.GetDoubleProperty("tollFighterOdds");
                        stepName = "5C";
                    }

                    // execute the attack
                    bool enemyPresence = false;
                    bool reportNeeded = false;
                    String entryReport = "";
                    
                    // HandleFighterCombat expects a list of fighters
                    List<SectorItem> fightersToAttack = new List<SectorItem> { targetFighters };
                    
                    long killingPlayerID = sector.HandleFighterCombat(galaxy, player, ship, stepName, odds, fightersToAttack, ref enemyPresence, ref reportNeeded, ref entryReport);

                    player.turnsLeft -= galaxy.GetIntProperty("turnsToAttack");
                    Ship.SaveShip(ship);
                    Player.SavePlayer(player);

                    ShipActionResult sar = new ShipActionResult(ship.shipID, ship.currentSectorNumber ?? 0);
                    sar.turnsLeft = player.turnsLeft;
                    sar.fuelHolds = ship.fuelHolds;
                    sar.sectorEntryStatus = ship.sectorEntryStatus;
                    
                    if (ship.destroyed || ship.disabled)
                    {
                         sar.destroyed = ship.destroyed;
                         sar.disabled = ship.disabled;
                         
                         if (ship.HasEscapePod)
                         {
                             sar.podded = true;
                             entryReport += ship.destroyed ? "\n--- SHIP DESTROYED! BUT YOU ESCAPE IN AN ESCAPE POD!" : "\n--- SHIP DISABLED! BUT YOU ESCAPE IN AN ESCAPE POD!";
                         }
                         else
                         {
                             sar.killed = true;
                             entryReport += ship.destroyed ? "\n--- SHIP DESTROYED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!" : "\n--- SHIP DISABLED! WITHOUT AN ESCAPE POD, YOU HAVE BEEN KILLED!";
                         }
                         
                         player.DoShipDestroyedOrDisabled(galaxy, ship, ship.disabled, false, entryReport, killingPlayerID, "FIGHTER COMBAT");
                    }
                    
                    return entryReport + Constants.TW_SEPARATOR + sar.ToJson();
                }
            }
            
            return ProtocolCodes.FAILURE;
        }

        public String AttackShip(long galaxyID, long attackingShipID, long defendingShipID, int attackingFighters, bool alienAttacking, SectorumUser user)
        {
            // NPC-originated attacks are scheduled and invoked only by the server.
            // A browser cannot opt into the turn exemption or direct an NPC attack.
            if (alienAttacking)
            {
                return ProtocolCodes.FAILURE;
            }

            Player attacker = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            if (attacker == null)
            {
                return ProtocolCodes.SESSION_EXPIRED;
            }

            List<Player> lockTargets = new List<Player>();
            if (Player.IsRealPlayer(attacker) && attacker.userID > 0 && attacker.playerID > 0)
            {
                lockTargets.Add(attacker);
            }

            Ship targetShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, defendingShipID, "");
            if (targetShip != null && targetShip.owningPlayerID > 0)
            {
                Player targetOwner = galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, targetShip.owningPlayerID, "");
                if (Player.IsRealPlayer(targetOwner) && targetOwner.userID > 0 && targetOwner.playerID > 0)
                {
                    lockTargets.Add(targetOwner);
                }
            }

            // PlayerMutationScope takes a process monitor and a SQL application lock.
            // Acquire every human combatant in PlayerID order so simultaneous A→B and
            // B→A attacks cannot hold opposing locks while waiting on each other.
            List<PlayerMutationScope> scopes = new List<PlayerMutationScope>();
            try
            {
                if (!TryAcquirePlayerMutationScopes(galaxyID, lockTargets, scopes))
                {
                    return ProtocolCodes.IN_BATTLE;
                }

                // Refresh the attacker only after its authoritative lock is held. The
                // core path refreshes a real defender after resolving its owner.
                if (Player.IsRealPlayer(attacker) && attacker.userID > 0)
                {
                    ReloadHumanPlayerForMutation(galaxyID, attacker);
                }

                return AttackShipInternal(
                    galaxyID,
                    attackingShipID,
                    defendingShipID,
                    attackingFighters,
                    false,
                    user,
                    playerMutationLocksHeld: true,
                    expectedDefendingPlayerID: targetShip?.owningPlayerID);
            }
            finally
            {
                ReleasePlayerMutationScopes(scopes);
            }
        }

        private String AttackShipInternal(long galaxyID, long attackingShipID, long defendingShipID, int attackingFighters, bool alienAttacking, SectorumUser user, bool playerMutationLocksHeld = false, long? expectedDefendingPlayerID = null)
        {
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;
            Player userPlayer = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);

            double alignmentKillFactor = galaxy.GetDoubleProperty("alignmentKillFactor") / 100.0;
            double experienceKillFactor = galaxy.GetDoubleProperty("experienceKillFactor") / 100.0;
            double podOnlyFactor = galaxy.GetDoubleProperty("podOnlyFactor") / 100.0;

            if (userPlayer != null && (alienAttacking || (userPlayer != null && userPlayer.turnsLeft >= galaxy.GetIntProperty("turnsToAttack"))))
            {
                Ship attackingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, attackingShipID, "");

                // the alien players "share" a user; so we can't use the standard player ops call to get them as the user can have multiple players associated in the maps; it's not reliable
                // instead, to get an alien player we just load straight out of the database
                // todo: give each alien their own user
                if (attackingShip == null)
                {
                    return "NOTARGET";
                }

                Player attackingPlayer = alienAttacking ? galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, attackingShip.owningPlayerID, "") : galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, attackingShip.owningPlayerID);
                if (attackingPlayer == null)
                {
                    return "NOTARGET";
                }

                if (alienAttacking)
                {
                    if (attackingShip.IsPirateShip || attackingShip.npcFaction == Ship.FACTION_PIRATE)
                    {
                        // Pirate attacks are permitted
                    }
                    else if (attackingPlayer.isAlien || attackingShip.npcFaction == Ship.FACTION_ALIEN)
                    {
                        AlienClass alienClass = attackingShip.GetAlienClassForShip();
                        if (alienClass == null || alienClass.isPassive
                            || (userPlayer != null && alienClass.ClassLikesPlayer(userPlayer))
                            || (userPlayer != null && !alienClass.ClassDislikesPlayer(userPlayer)))
                        {
                            return ProtocolCodes.FAILURE;
                        }
                    }
                    else
                    {
                        return ProtocolCodes.FAILURE;
                    }
                }

                if (galaxyCache.playersInBattle.ContainsKey(attackingPlayer.playerID))
                {
                    DateTime battleDate = galaxyCache.playersInBattle[attackingPlayer.playerID];

                    if ((DateTime.Now - battleDate).TotalSeconds >= 5.0)
                    {
                        galaxyCache.playersInBattle.Remove(attackingPlayer.playerID);
                    }
                    else
                    {
                        return ProtocolCodes.IN_BATTLE;
                    }
                }

                attackingShip = attackingPlayer.GetShip(attackingShipID); // switch to the cached ship (this will be blank if we are loading an NPC ship in some cases; because we don't load all ships for the npc player at once)
                if (attackingShip == null)
                {
                    // we haven't loaded the player's (likely alien) ships yet, so load them (this usually only happens when an alien is attacking)
                    galaxyManager.shipOps.LoadPlayerShips(galaxyID, attackingPlayer);
                    attackingShip = attackingPlayer.GetShip(attackingShipID);

                    if (attackingShip == null)
                    {
                        return "0";
                    }
                }

                if (alienAttacking)
                {
                    // since the attack is initiated by the UI, we can't send in the fighter count since the UI doesn't know it
                    attackingFighters = attackingShip.fighters;
                }

                if (attackingShip != null && attackingFighters > 0 && (attackingPlayer.isAlien || attackingPlayer.currentShipID == attackingShip.shipID) && attackingShip.fighters >= attackingFighters && !attackingShip.IsTowingShip && !attackingShip.IsBeingTowed)
                {
                    Sector currentSector = galaxyManager.sectorOps.GetSector(galaxyID, attackingShip.Location.IsInCore ? attackingShip.currentSectorNumber.Value : 0);

                    if (currentSector != null)
                    {
                        Ship defendingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, defendingShipID, "");
                        if (expectedDefendingPlayerID.HasValue && defendingShip != null
                            && defendingShip.owningPlayerID != expectedDefendingPlayerID.Value)
                        {
                            // The hull changed owners after the lock targets were read.
                            // Return so the caller can retry with the new owner's scope.
                            return ProtocolCodes.IN_BATTLE;
                        }

                        // A browser may request an NPC-originated attack only against the
                        // authenticated player's current ship. It cannot direct NPC combat
                        // against another commander or an arbitrary owned hull.
                        if (alienAttacking && (defendingShip == null || defendingShip.owningPlayerID != userPlayer.playerID || userPlayer.currentShipID != defendingShipID))
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        bool attackingShipInOpenSpace = attackingShip.currentPortID == 0 && attackingShip.currentPlanetID == 0;
                        bool defendingShipInOpenSpace = defendingShip != null && defendingShip.currentPortID == 0 && defendingShip.currentPlanetID == 0;
                        bool samePlanet = defendingShip != null && attackingShip.currentPlanetID > 0 && attackingShip.currentPlanetID == defendingShip.currentPlanetID;
                        bool canFightOnPlanet = samePlanet && !attackingShip.inCitadelOnCurrentPlanet && !defendingShip.inCitadelOnCurrentPlanet;

                        if (defendingShip != null && (attackingShip.Location == defendingShip.Location) && !defendingShip.cloaked &&
                            ((attackingShipInOpenSpace && defendingShipInOpenSpace) || canFightOnPlanet))
                        {
                            if (galaxyCache.playersInBattle.ContainsKey(defendingShip.owningPlayerID))
                            {
                                DateTime battleDate = galaxyCache.playersInBattle[defendingShip.owningPlayerID];

                                if ((DateTime.Now - battleDate).TotalSeconds >= 5.0)
                                {
                                    galaxyCache.playersInBattle.Remove(defendingShip.owningPlayerID);
                                }
                                else
                                {
                                    return ProtocolCodes.IN_BATTLE;
                                }
                            }

                            bool defendingShipIsTrainingDrone = IsTrainingDrone(defendingShip);

                            Player defendingPlayer = null;
                            if (defendingShip.owningPlayerID > 0)
                            {
                                defendingPlayer = galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, defendingShip.owningPlayerID, "");
                            }
                            else if (defendingShipIsTrainingDrone)
                            {
                                defendingPlayer = new Player { playerID = 0, galaxyID = galaxyID, playerName = "Training Drone", npc = true };
                                defendingPlayer.ships[defendingShip.shipID] = defendingShip;
                            }

                            if (defendingPlayer == null)
                            {
                                return "0";
                            }

                            bool needDefenderScope = !playerMutationLocksHeld
                                && !alienAttacking
                                && !defendingPlayer.isAlien
                                && !defendingPlayer.npc
                                && defendingPlayer.userID > 0
                                && (user == null || defendingPlayer.userID != user.userID);

                            PlayerMutationScope defenderScope = null;
                            try
                            {
                                if (needDefenderScope)
                                {
                                    defenderScope = new PlayerMutationScope(galaxyID, defendingPlayer.userID, defendingPlayer.playerID, timeoutMs: 5000);
                                    if (!defenderScope.IsAcquired)
                                    {
                                        return ProtocolCodes.IN_BATTLE;
                                    }
                                }

                                if (!defendingPlayer.isAlien && !defendingPlayer.npc && defendingPlayer.userID > 0)
                                {
                                    defendingPlayer = galaxyManager.playerOps.ReloadPlayerForMutation(galaxyID, defendingPlayer.userID, defendingPlayer.playerID)
                                                      ?? galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, defendingShip.owningPlayerID, "");
                                    if (defendingPlayer == null)
                                    {
                                        return "0";
                                    }
                                }

                            if (defendingPlayer.playerID != 0)
                            {
                                defendingShip = defendingPlayer.GetShip(defendingShipID); // switch to the cached ship
                            }
                            else if (defendingShipIsTrainingDrone)
                            {
                                defendingShip.EnsureValidShipClass();
                            }

                            if (defendingPlayer.playerID == attackingPlayer.playerID)
                            {
                                return "NOTARGET";
                            }

                            if (defendingShip == null && defendingPlayer.playerID != 0)
                            {
                                // we haven't loaded the player's ships yet, so load them (this usually only happens when an alien is attacking)
                                galaxyManager.shipOps.LoadPlayerShips(galaxyID, defendingPlayer);
                                defendingShip = defendingPlayer.GetShip(defendingShipID);

                                if (defendingShip == null)
                                {
                                    return "0";
                                }
                            }

                            if (defendingPlayer.playerName == Constants.TOM_NAME)
                            {
                                return MoveTomAway(galaxyID, galaxyCache, defendingPlayer, defendingShip, attackingShipID, attackingShip.currentSectorNumber ?? 0);
                            }

                            if (!defendingShipIsTrainingDrone && !Player.CanPlayerHarmPlayer(galaxy, attackingPlayer, defendingPlayer))
                            {
                                return GetPvPDisabledActionResultMessage(attackingShipID, attackingShip.currentSectorNumber ?? 0, "YOU CANNOT ATTACK OTHER PLAYERS IN A PVE GALAXY.");
                            }

                            if (!defendingShipIsTrainingDrone && attackingPlayer.HasRookieProtection(galaxy))
                            {
                                ShipActionResult sar = new ShipActionResult(attackingShipID, attackingShip.currentSectorNumber ?? 0);
                                sar.attackerResult = "SAFE";
                                sar.defenderResult = "SAFE";
                                return "You have a Federation Flight Permit (Rookie Protection) and cannot initiate attacks." + Constants.TW_SEPARATOR + sar.ToJson(true);
                            }

                            if (!defendingShipIsTrainingDrone && defendingPlayer != null && defendingPlayer.HasRookieProtection(galaxy))
                            {
                                ShipActionResult sar = new ShipActionResult(attackingShipID, attackingShip.currentSectorNumber ?? 0);
                                sar.attackerResult = "SAFE";
                                sar.defenderResult = "SAFE";
                                return defendingPlayer.playerName + " has a Federation Flight Permit (Rookie Protection) and cannot be attacked." + Constants.TW_SEPARATOR + sar.ToJson(true);
                            }

                            if (!defendingShipIsTrainingDrone && currentSector.IsImperialSpace && defendingPlayer.alignment > galaxy.GetIntProperty("robStealAlignmentThreshold"))
                            {
                                return "0";
                            }

                            if (!defendingShipIsTrainingDrone && currentSector.safeZone)
                            {
                                return "0";
                            }

                            // at this point, the attack is committed (we wrap this section in a try block so we can make sure we clear the active battle even if there is an error
                            try
                            {
                                galaxyCache.playersInBattle[attackingPlayer.playerID] = DateTime.Now;
                                if (defendingPlayer.playerID > 0)
                                {
                                    galaxyCache.playersInBattle[defendingPlayer.playerID] = DateTime.Now;
                                }

                                attackingPlayer.turnsLeft -= galaxy.GetIntProperty("turnsToAttack");

                                // xp for starting fight
                                if (defendingPlayer != null)
                                {
                                    if (defendingPlayer.isAlien)
                                    {
                                        AlienClass alienClass = defendingShip.GetAlienClassForShip();

                                        attackingPlayer.alignment -= 10 * (alienClass.IsEvil ? -1 : 1);
                                        attackingPlayer.experience += 10;
                                    }
                                    else
                                    {
                                        attackingPlayer.alignment -= 10 * (defendingPlayer.alignment < 0 ? -1 : 1);
                                        attackingPlayer.experience += 10;
                                    }
                                }
                                else
                                {
                                    if (attackingPlayer.IsGood)
                                    {
                                        attackingPlayer.alignment -= 10;
                                        attackingPlayer.experience += 10;
                                    }
                                }

                                galaxyManager.shipOps.LoadInventoryForShip(defendingShip);

                                String attackingShipName = attackingShip.shipName.ToUpper();
                                String defendingShipName = defendingShip.shipName.ToUpper();

                                double attackingShipTacticalOfficerBonus = attackingShip.ShipHasInventory("crewTacticalOfficer", false) ? .5 : 0;
                                double defendingShipTacticalOfficerBonus = defendingShip.ShipHasInventory("crewTacticalOfficer", false) ? .5 : 0;

                                // Unpiloted ships operate at 50% combat efficiency (offensive odds halved)
                                double attackerOffensiveOdds = attackingShip.shipClass.offensiveOdds + attackingShipTacticalOfficerBonus;
                                double defenderOffensiveOdds = defendingShip.shipClass.offensiveOdds + defendingShipTacticalOfficerBonus;
                                if (!attackingShip.piloted) attackerOffensiveOdds *= 0.5;
                                if (!defendingShip.piloted) defenderOffensiveOdds *= 0.5;

                                int attackingShipCombatStrength = Convert.ToInt32(Math.Ceiling(attackingFighters * attackerOffensiveOdds));
                                int defendingShipCombatStrength = Convert.ToInt32(Math.Ceiling(defendingShip.fighters * defenderOffensiveOdds));

                                double attackerOdds = attackerOffensiveOdds;
                                double defenderOdds = defenderOffensiveOdds;

                                String attackerOddsString = attackerOdds != Math.Floor(attackerOdds) ? attackerOdds.ToString() : attackerOdds + ".0";
                                String defenderOddsString = defenderOdds != Math.Floor(defenderOdds) ? defenderOdds.ToString() : defenderOdds + ".0";

                                String attackReport = attackingShipName + " ATTACKS " + defendingShipName;
                                if (!defendingShip.piloted) attackReport += " (UNMANNED - AUTOMATED DEFENSES)";
                                attackReport += "\n-- FIGHTERS: " + attackingShipName + "(" + attackingFighters + ") VS " + defendingShipName + "(" + defendingShip.fighters + ")";
                                attackReport += "\n-- SHIELDS: " + attackingShipName + "(" + attackingShip.shields + ") VS " + defendingShipName + "(" + defendingShip.shields + ")";
                                attackReport += "\n-- ATTACK STRENGTH: " + attackingShipName + "(" + attackingFighters + " x " + attackerOddsString + " = " + attackingShipCombatStrength + ") VS " + defendingShipName + "(" + defendingShip.fighters + " x " + defenderOddsString + " = " + defendingShipCombatStrength + ")";
                                String attackerLogName = defendingShipIsTrainingDrone ? attackingPlayer.playerName : attackingShip.shipName;
                                String logReport = attackerLogName + " attacks " + defendingShip.shipName + "! ";

                                String attackerResult = "";
                                String defenderResult = "";

                                //////////////////////////////
                                /// ATTACKER DAMAGE
                                //////////////////////////////

                                int defenderDamageToAssignToAttacker = defendingShipCombatStrength;

                                DamageAssignmentResult attackingShipDAR = attackingShip.AssignDamage(defenderDamageToAssignToAttacker, galaxy.GetIntProperty("disableShipThreshold"));

                                attackReport += "\n-- " + attackingShipName + " LOSES " + attackingShipDAR.fightersLost + " FIGHTERS AND " + attackingShipDAR.shieldsLost + " SHIELDS! ";

                                if (attackingShipDAR.shipDestroyed || attackingShipDAR.shipDisabled)
                                {
                                    attackReport += "\n-- " + attackingShipName + (attackingShipDAR.shipDestroyed ? " IS DESTROYED! " : " IS DISABLED! ");

                                    if (attackingPlayer.isAlien)
                                    {
                                        attackerResult = "KILLED";

                                        if (defendingShip.piloted)
                                        {
                                            defendingPlayer.experience += Convert.ToInt32(attackingPlayer.experience * experienceKillFactor);
                                            defendingPlayer.alignment -= Convert.ToInt32(attackingPlayer.alignment * alignmentKillFactor);
                                        }

                                        logReport += attackingShip.shipName + (attackingShipDAR.shipDestroyed ? " is destroyed. " : " is disabled. ");
                                    }
                                    else if (!defendingShip.piloted)
                                    {
                                        // Attacker lost to an unmanned ship's automated defenses
                                        if (attackingShip.HasEscapePod)
                                        {
                                            attackerResult = "PODDED";
                                            attackReport += "\n-- " + attackingPlayer.playerName.ToUpper() + " IS DESTROYED BY AUTOMATED DEFENSES AND ESCAPES IN AN ESCAPE POD! ";
                                            logReport += attackingShip.shipName + (attackingShipDAR.shipDestroyed ? " is destroyed" : " is disabled") + " by automated defenses. " + attackingPlayer.playerName.ToUpper() + " escapes in an escape pod! ";
                                        }
                                        else
                                        {
                                            attackReport += "\nx-- " + attackingPlayer.playerName.ToUpper() + " IS DESTROYED BY AUTOMATED DEFENSES!";
                                            attackerResult = "KILLED";
                                            logReport += attackingShip.shipName + (attackingShipDAR.shipDestroyed ? " is destroyed" : " is disabled") + " by automated defenses. " + attackingPlayer.playerName.ToUpper() + " is killed! ";
                                        }
                                        // No XP or alignment change for the defender — ship is unmanned
                                    }
                                    else if (attackingShip.HasEscapePod)
                                    {
                                        attackerResult = "PODDED";
                                        attackReport += "\n-- " + attackingPlayer.playerName.ToUpper() + " ESCAPES IN AN ESCAPE POD! ";

                                        defendingPlayer.experience += Convert.ToInt32(attackingPlayer.experience * experienceKillFactor * podOnlyFactor);
                                        defendingPlayer.alignment -= Convert.ToInt32(attackingPlayer.alignment * alignmentKillFactor * podOnlyFactor);

                                        logReport += attackingShip.shipName + (attackingShipDAR.shipDestroyed ? " is destroyed. " : " is disabled. ") + attackingPlayer.playerName.ToUpper() + " escapes in an escape pod! ";
                                    }
                                    else
                                    {
                                        attackReport += "\nx-- WITHOUT AN ESCAPE POD, " + attackingPlayer.playerName.ToUpper() + " IS KILLED!";
                                        attackerResult = "KILLED";

                                        defendingPlayer.experience += Convert.ToInt32(attackingPlayer.experience * experienceKillFactor);
                                        defendingPlayer.alignment -= Convert.ToInt32(attackingPlayer.alignment * alignmentKillFactor);

                                        logReport += attackingShip.shipName + (attackingShipDAR.shipDestroyed ? " is destroyed. " : " is disabled. ") + attackingPlayer.playerName.ToUpper() + " is killed! ";
                                    }

                                    attackingPlayer.DoShipDestroyedOrDisabled(galaxy, attackingShip, attackingShip.disabled, false, attackReport, defendingPlayer.playerID, defendingShip.piloted ? "SHIP ATTACK" : "AUTOMATED DEFENSES");
                                }
                                else
                                {
                                    attackerResult = "SAFE";
                                    Ship.SaveShip(attackingShip);

                                    logReport += attackerLogName + " survives. ";
                                }

                                //////////////////////////////
                                /// DEFENDER DAMAGE
                                //////////////////////////////

                                int attackerDamageToAssignToDefender = attackingShipCombatStrength;

                                DamageAssignmentResult defendingShipDAR = defendingShip.AssignDamage(attackerDamageToAssignToDefender, galaxy.GetIntProperty("disableShipThreshold"));
                                bool defenderWasCurrentShip = defendingPlayer.currentShipID == defendingShip.shipID;

                                attackReport += "\n-- " + defendingShipName + " LOSES " + defendingShipDAR.fightersLost + " FIGHTERS AND " + defendingShipDAR.shieldsLost + " SHIELDS! ";

                                if (defendingShipDAR.shipDestroyed || defendingShipDAR.shipDisabled)
                                {
                                    attackReport += "\n-- " + defendingShipName + (defendingShipDAR.shipDestroyed ? " IS DESTROYED! " : " IS DISABLED! ");

                                    if (defendingPlayer.isAlien)
                                    {
                                        defenderResult = "KILLED";

                                        attackingPlayer.experience += Convert.ToInt32(defendingPlayer.experience * experienceKillFactor);
                                        attackingPlayer.alignment -= Convert.ToInt32(defendingPlayer.alignment * alignmentKillFactor);

                                        logReport += defendingShip.shipName + (defendingShipDAR.shipDestroyed ? " is destroyed. " : " is disabled. ");
                                    }
                                    else if (!defendingShip.piloted)
                                    {
                                        // Unmanned ship destroyed — no kill credit, no XP, no alignment
                                        defenderResult = defendingShipDAR.shipDestroyed ? "DESTROYED" : "DISABLED";
                                        attackReport += "\n-- UNMANNED SHIP " + defendingShipName + " HAD NO PILOT ABOARD.";
                                        logReport += defendingShip.shipName + (defendingShipDAR.shipDestroyed ? " is destroyed (unmanned). " : " is disabled (unmanned). ");
                                    }
                                    else if (defendingPlayer.currentShipID == defendingShip.shipID)
                                    {
                                        if (defendingShip.HasEscapePod)
                                        {
                                            defenderResult = "PODDED";
                                            attackReport += "\n-- " + defendingPlayer.playerName.ToUpper() + " ESCAPES IN AN ESCAPE POD! ";

                                            attackingPlayer.experience += Convert.ToInt32(defendingPlayer.experience * experienceKillFactor * podOnlyFactor);
                                            attackingPlayer.alignment -= Convert.ToInt32(defendingPlayer.alignment * alignmentKillFactor * podOnlyFactor);

                                            logReport += defendingShip.shipName + (defendingShipDAR.shipDestroyed ? " is destroyed. " : " is disabled. ") + defendingPlayer.playerName.ToUpper() + " escapes in an escape pod! ";

                                        }
                                        else
                                        {
                                            attackReport += "\nx-- WITHOUT AN ESCAPE POD, " + defendingPlayer.playerName.ToUpper() + " IS KILLED! ";
                                            defenderResult = "KILLED";

                                            attackingPlayer.experience += Convert.ToInt32(defendingPlayer.experience * experienceKillFactor);
                                            attackingPlayer.alignment -= Convert.ToInt32(defendingPlayer.alignment * alignmentKillFactor);

                                            logReport += defendingShip.shipName + (defendingShipDAR.shipDestroyed ? " is destroyed. " : " is disabled. ") + defendingPlayer.playerName.ToUpper() + " is killed! ";
                                        }
                                    }
                                    else
                                    {
                                        defenderResult = defendingShipDAR.shipDestroyed ? "DESTROYED" : "DISABLED";
                                        logReport += defendingShip.shipName + (defendingShipDAR.shipDestroyed ? " is destroyed. " : " is disabled. ");
                                    }

                                    attackReport += ApplyPveKillReward(galaxy, attackingPlayer, attackingShip, defendingPlayer, defendingShip);
                                    if (defendingShipIsTrainingDrone && defendingShipDAR.shipDestroyed)
                                    {
                                        galaxyManager.questManager.UpdateQuestOnAction(galaxyID, "destroydrone", attackingPlayer, null, null, currentSector, defendingShip, user, galaxyManager);
                                    }
                                    defendingPlayer.DoShipDestroyedOrDisabled(galaxy, defendingShip, defendingShip.disabled, false, attackReport, attackingPlayer.playerID, defendingShip.piloted ? "SHIP ATTACK" : "AUTOMATED DEFENSES");
                                }
                                else
                                {
                                    defenderResult = "SAFE";
                                    Ship.SaveShip(defendingShip);

                                    logReport += defendingShip.shipName + " survives!";
                                }

                                if (defendingPlayer.isAlien)
                                {
                                    AlienClass alienClass = defendingShip.GetAlienClassForShip();
                                    galaxyManager.alienRelationshipService.AddDebt(attackingPlayer, alienClass.alienClassKey, 2);
                                }

                                // The attacker may receive kill XP/alignment after their
                                // own destruction path has saved its replacement state.
                                // Persist the final combat result from the attacker locked
                                // snapshot once all rewards have been applied.
                                Player.SavePlayer(attackingPlayer);
                                bool defenderDeathPathSavedPlayer = (defendingShipDAR.shipDestroyed || defendingShipDAR.shipDisabled)
                                    && !defendingPlayer.isAlien
                                    && !defendingPlayer.npc
                                    && defenderWasCurrentShip;
                                if (defendingPlayer.playerID > 0 && !defenderDeathPathSavedPlayer)
                                {
                                    Player.SavePlayer(defendingPlayer);
                                }

                                ShipActionResult sar = new ShipActionResult(attackingShip.shipID, currentSector.sectorNumber);
                                sar.attackerResult = attackerResult;
                                sar.defenderResult = defenderResult;
                                if (defendingShipIsTrainingDrone)
                                {
                                    sar.data = "NONAVHAZ";
                                }

                                attackReport = attackReport + Constants.TW_SEPARATOR + sar.ToJson();

                                if (defendingPlayer.playerID > 0)
                                {
                                    Message msg = new Message(galaxyID, attackingPlayer.playerID, defendingPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "shipattacked");
                                    msg.data = attackReport;
                                    msg.fromShipID = attackingShip.shipID;
                                    msg.toShipID = defendingShip.shipID;
                                    msg.sectorNumber = defendingShip.currentSectorNumber ?? 0;
                                    app.galaxyManager.messenger.SendPlayerMessage(galaxyID, defendingPlayer.playerID, msg, true);
                                }

                                galaxyManager.AddGalaxyLogEntry(galaxyID, attackingPlayer.playerID, false, logReport);

                                return attackReport;
                            }
                            finally
                            {
                                galaxyCache.playersInBattle.Remove(attackingPlayer.playerID);
                                if (defendingPlayer.playerID > 0)
                                {
                                    galaxyCache.playersInBattle.Remove(defendingPlayer.playerID);
                                }
                            }
                        }
                        finally
                        {
                            if (defenderScope != null)
                            {
                                defenderScope.Dispose();
                            }
                        }
                        }
                        else if (defendingShip != null && ((defendingShip.Location != attackingShip.Location) || !((attackingShipInOpenSpace && defendingShipInOpenSpace) || canFightOnPlanet)))
                        {
                            return "SHIPWARPEDAWAY";
                        }
                        else
                        {
                            return "NOTARGET";
                        }
                    }
                }
            }

            return "0";
        }

        public String RaidShip(long galaxyID, long raidingShipID, long defendingShipID, String raidType, bool alienRaiding, SectorumUser user)
        {
            Player userPlayer = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            if (userPlayer == null)
            {
                return "0";
            }

            Ship initialRaidingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, raidingShipID, "");
            Ship initialDefendingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, defendingShipID, "");
            if (initialRaidingShip == null || initialDefendingShip == null)
            {
                return "NOTARGET";
            }

            Player initialRaidingPlayer = galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, initialRaidingShip.owningPlayerID, "");
            Player initialDefendingPlayer = initialDefendingShip.owningPlayerID > 0
                ? galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, initialDefendingShip.owningPlayerID, "")
                : null;
            if (initialRaidingPlayer == null || (initialDefendingShip.owningPlayerID > 0 && initialDefendingPlayer == null))
            {
                return "NOTARGET";
            }

            List<PlayerMutationScope> scopes = new List<PlayerMutationScope>();
            try
            {
                if (!TryAcquirePlayerMutationScopes(galaxyID, new[] { userPlayer, initialRaidingPlayer, initialDefendingPlayer }, scopes))
                {
                    return ProtocolCodes.IN_BATTLE;
                }

                Player lockedUserPlayer = ReloadHumanPlayerForMutation(galaxyID, userPlayer);
                Player lockedRaidingPlayer = ReloadHumanPlayerForMutation(galaxyID, initialRaidingPlayer);
                Player lockedDefendingPlayer = ReloadHumanPlayerForMutation(galaxyID, initialDefendingPlayer);
                if (lockedUserPlayer == null || lockedRaidingPlayer == null
                    || (initialDefendingShip.owningPlayerID > 0 && lockedDefendingPlayer == null))
                {
                    return "NOTARGET";
                }

                Ship currentRaidingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, raidingShipID, "");
                Ship currentDefendingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, defendingShipID, "");
                if (currentRaidingShip == null || currentDefendingShip == null
                    || currentRaidingShip.owningPlayerID != initialRaidingShip.owningPlayerID
                    || currentDefendingShip.owningPlayerID != initialDefendingShip.owningPlayerID)
                {
                    return ProtocolCodes.IN_BATTLE;
                }

                return RaidShipLocked(
                    galaxyID,
                    raidingShipID,
                    defendingShipID,
                    raidType,
                    alienRaiding,
                    lockedUserPlayer,
                    lockedRaidingPlayer,
                    lockedDefendingPlayer,
                    initialRaidingShip.owningPlayerID,
                    initialDefendingShip.owningPlayerID);
            }
            finally
            {
                ReleasePlayerMutationScopes(scopes);
            }
        }

        private String RaidShipLocked(
            long galaxyID,
            long raidingShipID,
            long defendingShipID,
            String raidType,
            bool alienRaiding,
            Player userPlayer,
            Player raidingPlayer,
            Player defendingPlayerSnapshot,
            long expectedRaidingPlayerID,
            long expectedDefendingPlayerID)
        {
            const int raidCooldownSeconds = GalaxyCache.RaidCooldownSeconds;
            GalaxyCache galaxyCache = galaxyManager.GetGalaxyCache(galaxyID);
            Galaxy galaxy = galaxyCache.galaxy;

            double alignmentKillFactor = galaxy.GetDoubleProperty("alignmentKillFactor") / 100.0;
            double experienceKillFactor = galaxy.GetDoubleProperty("experienceKillFactor") / 100.0;
            double podOnlyFactor = galaxy.GetDoubleProperty("podOnlyFactor") / 100.0;

            if (userPlayer != null && (alienRaiding || (userPlayer != null && userPlayer.turnsLeft >= galaxy.GetIntProperty("turnsToAttack"))))
            {
                Ship raidingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, raidingShipID, "");
                if (raidingShip == null || raidingShip.owningPlayerID != expectedRaidingPlayerID
                    || raidingPlayer == null || raidingPlayer.playerID != expectedRaidingPlayerID)
                {
                    return ProtocolCodes.IN_BATTLE;
                }

                if (galaxyCache.playersInBattle.ContainsKey(raidingPlayer.playerID))
                {
                    DateTime battleDate = galaxyCache.playersInBattle[raidingPlayer.playerID];

                    if ((DateTime.Now - battleDate).TotalSeconds >= 5.0)
                    {
                        galaxyCache.playersInBattle.Remove(raidingPlayer.playerID);
                    }
                    else
                    {
                        return ProtocolCodes.IN_BATTLE;
                    }
                }

                raidingShip = raidingPlayer.GetShip(raidingShipID); // switch to the cached ship
                if (raidingShip == null)
                {
                    // we haven't loaded the player's (likely alien) ships yet, so load them (this usually only happens when an alien is attacking)
                    galaxyManager.shipOps.LoadPlayerShips(galaxyID, raidingPlayer);
                    raidingShip = raidingPlayer.GetShip(raidingShipID);

                    if (raidingShip == null)
                    {
                        return "0";
                    }
                }

                if (alienRaiding)
                {
                    // since the attack is initiated by the UI, we can't send in the fighter count since the UI doesn't know it
                    raidType = "full";
                }

                if (raidingShip != null && (raidingPlayer.isAlien || raidingPlayer.currentShipID == raidingShip.shipID) && !raidingShip.IsTowingShip && !raidingShip.IsBeingTowed)
                {
                    Sector currentSector = galaxyManager.sectorOps.GetSector(galaxyID, raidingShip.Location.IsInCore ? raidingShip.currentSectorNumber.Value : 0);

                    if (currentSector != null)
                    {
                        Ship defendingShip = galaxyManager.shipOps.GetShipFromDatabase(galaxyID, defendingShipID, "");
                        if (defendingShip != null && defendingShip.owningPlayerID != expectedDefendingPlayerID)
                        {
                            return ProtocolCodes.IN_BATTLE;
                        }

                        bool samePlanet = defendingShip != null && raidingShip.currentPlanetID > 0 && raidingShip.currentPlanetID == defendingShip.currentPlanetID;
                        bool canFightOnPlanet = samePlanet && !raidingShip.inCitadelOnCurrentPlanet && !defendingShip.inCitadelOnCurrentPlanet;
                        bool spaceCombat = defendingShip != null && defendingShip.currentPortID == 0 && defendingShip.currentPlanetID == 0 && raidingShip.currentPortID == 0 && raidingShip.currentPlanetID == 0;

                        if (defendingShip != null && (raidingShip.Location == defendingShip.Location) &&
                            !defendingShip.cloaked && !defendingShip.IsBeingTowed &&
                            (spaceCombat || canFightOnPlanet))
                        {
                            if (galaxyCache.playersInBattle.ContainsKey(defendingShip.owningPlayerID))
                            {
                                DateTime battleDate = galaxyCache.playersInBattle[defendingShip.owningPlayerID];

                                if ((DateTime.Now - battleDate).TotalSeconds >= 5.0)
                                {
                                    galaxyCache.playersInBattle.Remove(defendingShip.owningPlayerID);
                                }
                                else
                                {
                                    return ProtocolCodes.IN_BATTLE;
                                }
                            }

                            Player defendingPlayer = defendingPlayerSnapshot;
                            if (defendingPlayer == null || defendingPlayer.playerID != defendingShip.owningPlayerID)
                            {
                                return ProtocolCodes.IN_BATTLE;
                            }
                            defendingShip = defendingPlayer.GetShip(defendingShipID); // switch to the cached ship

                            if (defendingPlayer.playerID == raidingPlayer.playerID)
                            {
                                return "NOTARGET";
                            }

                            if (defendingShip == null)
                            {
                                // we haven't loaded the player's ships yet, so load them (this usually only happens when an alien is attacking)
                                galaxyManager.shipOps.LoadPlayerShips(galaxyID, defendingPlayer);
                                defendingShip = defendingPlayer.GetShip(defendingShipID);

                                if (defendingShip == null)
                                {
                                    return "0";
                                }
                            }

                            if (defendingPlayer.playerName == Constants.TOM_NAME)
                            {
                                return MoveTomAway(galaxyID, galaxyCache, defendingPlayer, defendingShip, raidingShipID, raidingShip.currentSectorNumber ?? 0);
                            }

                            if (!Player.CanPlayerHarmPlayer(galaxy, raidingPlayer, defendingPlayer))
                            {
                                return GetPvPDisabledActionResultMessage(raidingShipID, raidingShip.currentSectorNumber ?? 0, "YOU CANNOT RAID OTHER PLAYERS IN A PVE GALAXY.");
                            }

                            if (raidingPlayer.HasRookieProtection(galaxy))
                            {
                                ShipActionResult rookieRaidResult = new ShipActionResult(raidingShipID, raidingShip.currentSectorNumber ?? 0);
                                rookieRaidResult.attackerResult = "SAFE";
                                rookieRaidResult.defenderResult = "SAFE";
                                return "You have a Federation Flight Permit (Rookie Protection) and cannot initiate attacks/raids." + Constants.TW_SEPARATOR + rookieRaidResult.ToJson(true);
                            }

                            if (defendingPlayer != null && defendingPlayer.HasRookieProtection(galaxy))
                            {
                                ShipActionResult defenderRookieRaidResult = new ShipActionResult(raidingShipID, raidingShip.currentSectorNumber ?? 0);
                                defenderRookieRaidResult.attackerResult = "SAFE";
                                defenderRookieRaidResult.defenderResult = "SAFE";
                                return defendingPlayer.playerName + " has a Federation Flight Permit (Rookie Protection) and cannot be raided." + Constants.TW_SEPARATOR + defenderRookieRaidResult.ToJson(true);
                            }

                            if (currentSector.IsImperialSpace && defendingPlayer.alignment > galaxy.GetIntProperty("robStealAlignmentThreshold"))
                            {
                                return "0";
                            }

                            if (currentSector.safeZone)
                            {
                                return "0";
                            }

                            galaxyManager.shipOps.LoadInventoryForShip(defendingShip);

                            bool hasStealable = defendingShip.credits > 50 ||
                                                defendingShip.shields > 0 ||
                                                defendingShip.fighters > 0 ||
                                                defendingShip.UsedHolds > 0 ||
                                                defendingShip.inventory.Any(inv => inv.count > 0);
                            if (!hasStealable)
                            {
                                return "NOSTEALABLERESOURCES";
                            }

                            // 5-minute per-target raid cooldown
                            int secondsRemaining = galaxyCache.GetRaidCooldownSecondsRemaining(
                                raidingPlayer.playerID,
                                defendingShip.shipID,
                                DateTime.Now);
                            if (secondsRemaining > 0)
                            {
                                ShipActionResult cooldownResult = new ShipActionResult(raidingShip.shipID, raidingShip.currentSectorNumber ?? 0);
                                cooldownResult.attackerResult = "SAFE";
                                cooldownResult.defenderResult = "SAFE";
                                cooldownResult.raidCooldownSecondsRemaining = secondsRemaining;
                                return "Your crew needs time to regroup before raiding this target again. (" + secondsRemaining + " seconds remaining)" + Constants.TW_SEPARATOR + cooldownResult.ToJson(true);
                            }

                            galaxyCache.playersInBattle[raidingPlayer.playerID] = DateTime.Now;
                            galaxyCache.playersInBattle[defendingPlayer.playerID] = DateTime.Now;

                            raidingPlayer.turnsLeft -= galaxy.GetIntProperty("turnsToAttack");

                            // xp for starting fight
                            if (defendingPlayer != null)
                            {
                                if (defendingPlayer.isAlien)
                                {
                                    AlienClass alienClass = defendingShip.GetAlienClassForShip();

                                    raidingPlayer.alignment -= 10 * (alienClass.IsEvil ? -1 : 1);
                                    raidingPlayer.experience += 10;
                                }
                                else
                                {
                                    raidingPlayer.alignment -= 10 * (defendingPlayer.alignment < 0 ? -1 : 1);
                                    raidingPlayer.experience += 10;
                                }
                            }
                            else
                            {
                                if (raidingPlayer.IsGood)
                                {
                                    raidingPlayer.alignment -= 10;
                                    raidingPlayer.experience += 10;
                                }
                            }

                            galaxyManager.shipOps.LoadInventoryForShip(defendingShip);

                            if (defendingPlayer.isAlien)
                            {
                                AlienClass alienClass = defendingShip.GetAlienClassForShip();
                                galaxyManager.alienRelationshipService.AddDebt(raidingPlayer, alienClass.alienClassKey, 1);
                            }

                            String raidReport = "";
                            String logReport = "";
                            String raiderResult = "SAFE";
                            String defenderResult = "SAFE";

                            String raidingShipName = raidingShip.shipName.ToUpper();
                            String defendingShipName = defendingShip.shipName.ToUpper();

                            double raidOdds = raidingShip.GetRaidOdds(defendingShip, raidType);

                            raidReport = raidingShipName + " raids " + defendingShipName + "!";
                            raidReport += "\n\nRAID TYPE: " + raidType.ToUpper();
                            if (raidingShip.ShipHasInventory("artifactNebulaCloak", false))
                            {
                                raidReport += "\n\nRAIDING SHIP HAS A NEBULA CLOAK! RAID ODDS DOUBLED!";
                                raidOdds *= 2.0;
                            }
                            if (defendingShip.ShipHasInventory("crewSecurityChief", false))
                            {
                                raidReport += "\n\nDEFENDING SHIP HAS SECURITY CHIEF! RAID ODDS HALVED!";
                                raidOdds *= .5;
                            }

                            raidReport += "\nRAID ODDS: " + Convert.ToInt32(raidOdds * 100) + "%";

                            bool raidSucceeds = app.GetRandom().Next(100) < (raidOdds * 100);
                            String raidData = "";
                            bool defenderWarpedAway = false;
                            bool defendingPlayerStateChanged = false;
                            Dictionary<String, int> thingsStolen = new Dictionary<string, int>();

                            if (raidSucceeds)
                            {
                                raidReport += "\n\nRAID SUCCEEDS!\n";

                                double safeNumberToRob = 5000.0 + (25.0 / galaxy.GetDoubleProperty("shipRaidFactor")) * raidingPlayer.experience;

                                if (raidType == "light")
                                {
                                    safeNumberToRob *= .66666;
                                }
                                else if (raidType == "petty")
                                {
                                    safeNumberToRob *= .33333;
                                }

                                logReport = raidingShipName + " successfully raids " + defendingShipName + "!";

                                List<String> stolenItems = new List<String> { "credits", "shields", "fighters", "holds", "fuel", "organics", "equipment", "itemRedMatterDevice", "itemSubspaceProbeCarbon", "itemSubspaceProbeNitro", "itemSubspaceProbeBlade", "itemMineDisruptor", "itemSubspaceProbeMini", "itemCloakingDevice", "itemBloomMissile", "itemMarkerBeacon" };
                                int sic = stolenItems.Count;
                                for (int i = 0; i < sic; i++)
                                {
                                    stolenItems.Add("credits"); // credits will be 50% of all things stolen
                                }

                                int totalTheftValue = 0;
                                foreach (String stolenItem in stolenItems)
                                {
                                    thingsStolen[stolenItem] = 0;
                                }

                                Random rnd = app.GetRandom();

                                bool somethingStolen = false;

                                do
                                {
                                    somethingStolen = false;

                                    if (totalTheftValue >= safeNumberToRob)
                                    {
                                        break;
                                    }

                                    stolenItems = ListUtil.Shuffle(stolenItems, app.GetRandom());

                                    foreach (String stolenItem in stolenItems)
                                    {
                                        if (stolenItem.StartsWith("item"))
                                        {
                                            // Check and remove from inventory if present
                                            Inventory inv = defendingShip.GetInventory(stolenItem, false);
                                            if (inv != null && inv.count > 0)
                                            {
                                                inv.count--;

                                                if (inv.count == 0)
                                                {
                                                    Inventory.DeleteInventory(inv.inventoryID);
                                                    defendingShip.RemoveInventory(inv.inventoryID);
                                                }
                                                else
                                                {
                                                    Inventory.SaveInventory(inv);
                                                }

                                                thingsStolen[stolenItem]++;
                                                totalTheftValue += galaxy.GetIntProperty(stolenItem);
                                                somethingStolen = true;
                                                break;
                                            }
                                        }
                                        else
                                        {
                                            switch (stolenItem)
                                            {
                                                case "credits":
                                                    if (defendingShip.credits > 50)
                                                    {
                                                        thingsStolen[stolenItem] += 50;
                                                        defendingShip.credits -= 50;
                                                        totalTheftValue += 50;
                                                        somethingStolen = true;
                                                        break;
                                                    }
                                                    break;
                                                case "shields":
                                                    if (defendingShip.shields > 0)
                                                    {
                                                        thingsStolen[stolenItem]++;
                                                        defendingShip.shields -= 1;
                                                        totalTheftValue += galaxy.GetIntProperty("shieldsBasePrice");
                                                        somethingStolen = true;
                                                        break;
                                                    }
                                                    break;
                                                case "fighters":
                                                    if (defendingShip.fighters > 0)
                                                    {
                                                        thingsStolen[stolenItem]++;
                                                        defendingShip.fighters -= 1;
                                                        totalTheftValue += galaxy.GetIntProperty("fightersBasePrice");
                                                        somethingStolen = true;
                                                        break;
                                                    }
                                                    break;
                                                case "holds":
                                                    if (defendingShip.EmptyHolds > 0)
                                                    {
                                                        thingsStolen[stolenItem]++;
                                                        defendingShip.totalHolds -= 1;
                                                        totalTheftValue += galaxy.GetIntProperty("holdsBasePrice");
                                                        somethingStolen = true;
                                                        break;
                                                    }
                                                    break;
                                                case "fuel":
                                                    if (defendingShip.fuelHolds > 0)
                                                    {
                                                        thingsStolen[stolenItem]++;
                                                        defendingShip.fuelHolds -= 1;
                                                        totalTheftValue += galaxy.GetIntProperty("fuelBasePrice");
                                                        somethingStolen = true;
                                                        break;
                                                    }
                                                    break;
                                                case "organics":
                                                    if (defendingShip.organicsHolds > 0)
                                                    {
                                                        thingsStolen[stolenItem]++;
                                                        defendingShip.organicsHolds -= 1;
                                                        totalTheftValue += galaxy.GetIntProperty("organicsBasePrice");
                                                        somethingStolen = true;
                                                        break;
                                                    }
                                                    break;
                                                case "equipment":
                                                    if (defendingShip.equipmentHolds > 0)
                                                    {
                                                        thingsStolen[stolenItem]++;
                                                        defendingShip.equipmentHolds -= 1;
                                                        totalTheftValue += galaxy.GetIntProperty("equipmentBasePrice");
                                                        somethingStolen = true;
                                                        break;
                                                    }
                                                break;
                                            }
                                        }
                                    }
                                } while (somethingStolen);

                                raidReport += "\nItems stolen in raid:";

                                stolenItems = new List<String> { "credits", "shields", "fighters", "holds", "fuel", "organics", "equipment", "itemRedMatterDevice", "itemSubspaceProbeCarbon", "itemSubspaceProbeNitro", "itemSubspaceProbeBlade", "itemMineDisruptor", "itemSubspaceProbeMini", "itemCloakingDevice", "itemBloomMissile", "itemMarkerBeacon" };

                                foreach (String stolenItem in stolenItems)
                                {
                                    int quantity = thingsStolen[stolenItem];

                                    if (quantity > 0)
                                    {
                                        raidReport += "\n--- " + quantity + " " + (stolenItem.StartsWith("item") ? stolenItem.Substring(4) : stolenItem);

                                        raidData += (raidData != "" ? "|" : "") + stolenItem + "_" + quantity;

                                        if (stolenItem.StartsWith("item"))
                                        {
                                            // Check and remove from inventory if present
                                            Inventory inv = raidingShip.GetInventory(stolenItem, false);
                                            if (inv != null && inv.count > 0)
                                            {
                                                inv.count += quantity;
                                                Inventory.SaveInventory(inv);
                                            }
                                            else
                                            {
                                                inv = Inventory.CreateInventory(stolenItem, galaxyID, raidingShip.shipID, 0, 0, raidingShip.owningPlayerID, "", false);
                                                inv.count = quantity;
                                                Inventory.SaveInventory(inv);
                                                raidingShip.inventory.Add(inv);
                                            }
                                        }
                                        else
                                        {
                                            switch (stolenItem)
                                            {
                                                case "credits":
                                                    raidingShip.credits += quantity;
                                                    break;
                                                case "shields":
                                                    raidingShip.shields += quantity;
                                                    if (raidingShip.shields > raidingShip.shipClass.maxShields)
                                                    {
                                                        raidingShip.shields = raidingShip.shipClass.maxShields;
                                                    }
                                                    break;
                                                case "fighters":
                                                    raidingShip.fighters += quantity;
                                                    if (raidingShip.fighters > raidingShip.shipClass.maxFighters)
                                                    {
                                                        raidingShip.fighters = raidingShip.shipClass.maxFighters;
                                                    }
                                                    break;
                                                case "holds":
                                                    raidingShip.totalHolds += quantity;
                                                    if (raidingShip.totalHolds > raidingShip.shipClass.maxHolds)
                                                    {
                                                        raidingShip.totalHolds = raidingShip.shipClass.maxHolds;
                                                    }
                                                    break;
                                                case "fuel":
                                                    raidingShip.fuelHolds += quantity;
                                                    if (raidingShip.UsedHolds > raidingShip.totalHolds)
                                                    {
                                                        raidingShip.fuelHolds -= (raidingShip.UsedHolds - raidingShip.totalHolds);
                                                    }
                                                    break;
                                                case "organics":
                                                    raidingShip.organicsHolds += quantity;
                                                    if (raidingShip.UsedHolds > raidingShip.totalHolds)
                                                    {
                                                        raidingShip.organicsHolds -= (raidingShip.UsedHolds - raidingShip.totalHolds);
                                                    }
                                                    break;
                                                case "equipment":
                                                    raidingShip.equipmentHolds += quantity;
                                                    if (raidingShip.UsedHolds > raidingShip.totalHolds)
                                                    {
                                                        raidingShip.equipmentHolds -= (raidingShip.UsedHolds - raidingShip.totalHolds);
                                                    }
                                                    break;
                                            }
                                        }
                                    }
                                }
                            }
                            else
                            {
                                raidReport += "\n\nRAID FAILS!";

                                // Defending ship warps away 2 sectors
                                Sector currentTargetSector = galaxyManager.sectorOps.GetSector(galaxyID, defendingShip.Location.IsInCore ? defendingShip.currentSectorNumber.Value : 0);
                                int evasionSectorNumber = defendingShip.currentSectorNumber ?? 0;
                                if (currentTargetSector != null && currentTargetSector.warps.Count > 0)
                                {
                                    // Jump 1
                                    Warp jump1 = currentTargetSector.warps[app.GetRandom().Next(currentTargetSector.warps.Count)];
                                    Sector jump1Sector = galaxyManager.sectorOps.GetSector(galaxyID, jump1.sectorNumberTo);
                                    
                                    if (jump1Sector != null && jump1Sector.warps.Count > 0)
                                    {
                                        // Jump 2 (excluding the original sector if possible)
                                        List<Warp> jump2Candidates = jump1Sector.warps.Where(w => w.sectorNumberTo != currentTargetSector.sectorNumber).ToList();
                                        if (jump2Candidates.Count == 0)
                                        {
                                            jump2Candidates = jump1Sector.warps; // Dead end, bounce back
                                        }
                                        
                                        Warp jump2 = jump2Candidates[app.GetRandom().Next(jump2Candidates.Count)];
                                        
                                        evasionSectorNumber = jump2.sectorNumberTo;
                                        raidReport += "\n\n" + defendingShipName + " EVADES AND WARPS AWAY TO AN UNKNOWN SECTOR!";
                                    }
                                    else
                                    {
                                        evasionSectorNumber = jump1.sectorNumberTo;
                                        raidReport += "\n\n" + defendingShipName + " EVADES AND WARPS AWAY TO AN UNKNOWN SECTOR!";
                                    }

                                    int previousSectorNumber = defendingShip.currentSectorNumber ?? 0;
                                    defendingShip.RelocateToSector(evasionSectorNumber);
                                    defenderWarpedAway = true;
                                    Sector evasionSector = galaxyManager.sectorOps.GetSector(galaxyID, evasionSectorNumber);

                                    if (currentTargetSector.lastScanShipCount > 0)
                                    {
                                        currentTargetSector.lastScanShipCount--;
                                    }
                                    if (evasionSector != null)
                                    {
                                        if (evasionSector.lastScanShipCount < 0)
                                        {
                                            evasionSector.lastScanShipCount = 0;
                                        }
                                        evasionSector.lastScanShipCount++;
                                    }

                                    if (defendingShip.IsTowingShip && evasionSector != null)
                                    {
                                        galaxyManager.shipMovement.FinishTowedShipMove(defendingShip, galaxy, evasionSector);
                                    }

                                    if (defendingPlayer.currentShipID == defendingShip.shipID)
                                    {
                                        defendingPlayer.lastLocationType = LocationType.Core; defendingPlayer.lastSectorNumber = previousSectorNumber;
                                        defendingPlayer.locationType = LocationType.Core; defendingPlayer.currentSectorNumber = evasionSectorNumber;
                                        defendingPlayerStateChanged = true;
                                        if (evasionSector != null)
                                        {
                                            galaxyManager.playerOps.DoSectorVisitedDataUpdate(galaxy, defendingPlayer, evasionSector);
                                        }
                                    }
                                }
                                else 
                                {
                                    raidReport += "\n\n" + defendingShipName + " ATTEMPTS TO WARP AWAY BUT HAS NOWHERE TO GO!";
                                }

                                logReport = raidingShipName + " attempts to raid " + defendingShipName + " and fails!";
                            }

                            if (raidSucceeds)
                            {
                                // Set 5-minute raid cooldown on this target
                                galaxyCache.RecordRaidCooldown(raidingPlayer.playerID, defendingShip.shipID, DateTime.Now);
                            }

                            // Save ships within a transaction using fresh DB
                            // reads to avoid overwriting concurrent changes
                            // (e.g. alien trade-good sales that updated credits
                            // via LoadLockedShip while the raid was in progress).
                            Ship committedRaidingShip = null;
                            Ship committedDefendingShip = null;
                            db.ExecuteTransaction((connection, transaction) =>
                            {
                                Ship freshRaiding = LoadLockedShip(connection, transaction, galaxyID, raidingShip.shipID);
                                Ship freshDefending = LoadLockedShip(connection, transaction, galaxyID, defendingShip.shipID);

                                if (freshRaiding != null && freshDefending != null)
                                {
                                    if (raidSucceeds)
                                    {
                                        foreach (var kvp in thingsStolen)
                                        {
                                            int quantity = kvp.Value;
                                            if (quantity <= 0) continue;

                                            switch (kvp.Key)
                                            {
                                                case "credits":
                                                    freshRaiding.credits += quantity;
                                                    freshDefending.credits = Math.Max(0, freshDefending.credits - quantity);
                                                    break;
                                                case "shields":
                                                    freshRaiding.shields = Math.Min(freshRaiding.shields + quantity, freshRaiding.shipClass.maxShields);
                                                    freshDefending.shields = Math.Max(0, freshDefending.shields - quantity);
                                                    break;
                                                case "fighters":
                                                    freshRaiding.fighters = Math.Min(freshRaiding.fighters + quantity, freshRaiding.shipClass.maxFighters);
                                                    freshDefending.fighters = Math.Max(0, freshDefending.fighters - quantity);
                                                    break;
                                                case "holds":
                                                    freshRaiding.totalHolds = Math.Min(freshRaiding.totalHolds + quantity, freshRaiding.shipClass.maxHolds);
                                                    freshDefending.totalHolds = Math.Max(0, freshDefending.totalHolds - quantity);
                                                    break;
                                                case "fuel":
                                                    freshRaiding.fuelHolds += quantity;
                                                    if (freshRaiding.UsedHolds > freshRaiding.totalHolds)
                                                    {
                                                        freshRaiding.fuelHolds -= (freshRaiding.UsedHolds - freshRaiding.totalHolds);
                                                    }
                                                    freshDefending.fuelHolds = Math.Max(0, freshDefending.fuelHolds - quantity);
                                                    break;
                                                case "organics":
                                                    freshRaiding.organicsHolds += quantity;
                                                    if (freshRaiding.UsedHolds > freshRaiding.totalHolds)
                                                    {
                                                        freshRaiding.organicsHolds -= (freshRaiding.UsedHolds - freshRaiding.totalHolds);
                                                    }
                                                    freshDefending.organicsHolds = Math.Max(0, freshDefending.organicsHolds - quantity);
                                                    break;
                                                case "equipment":
                                                    freshRaiding.equipmentHolds += quantity;
                                                    if (freshRaiding.UsedHolds > freshRaiding.totalHolds)
                                                    {
                                                        freshRaiding.equipmentHolds -= (freshRaiding.UsedHolds - freshRaiding.totalHolds);
                                                    }
                                                    freshDefending.equipmentHolds = Math.Max(0, freshDefending.equipmentHolds - quantity);
                                                    break;
                                                default:
                                                    // Inventory items are already saved
                                                    // individually during the theft loop above.
                                                    break;
                                            }
                                        }
                                    }

                                    // Apply failed-raid defender evasion warp
                                    if (defenderWarpedAway)
                                    {
                                        freshDefending.RelocateToSector(defendingShip.currentSectorNumber ?? 0);
                                    }

                                    Ship.SaveShip(freshDefending, connection, transaction);
                                    Ship.SaveShip(freshRaiding, connection, transaction);
                                    committedDefendingShip = freshDefending;
                                    committedRaidingShip = freshRaiding;
                                }

                                Player.SavePlayer(raidingPlayer, connection, transaction);
                                if (defendingPlayerStateChanged)
                                {
                                    Player.SavePlayer(defendingPlayer, connection, transaction);
                                }
                            });

                            if (committedRaidingShip != null)
                            {
                                raidingPlayer.ships[committedRaidingShip.shipID] = committedRaidingShip;
                            }
                            if (committedDefendingShip != null)
                            {
                                defendingPlayer.ships[committedDefendingShip.shipID] = committedDefendingShip;
                            }


                            ShipActionResult sar = new ShipActionResult(raidingShip.shipID, currentSector.sectorNumber);
                            sar.targetShipID = defendingShip.shipID;
                            sar.attackerResult = raiderResult;
                            sar.defenderResult = defenderResult;
                            sar.actionSuccess = raidSucceeds;
                            sar.raidCooldownSecondsRemaining = raidSucceeds ? raidCooldownSeconds : 0;
                            sar.data = raidData;

                            raidReport = raidReport + Constants.TW_SEPARATOR + sar.ToJson();

                            Message msg = new Message(galaxyID, raidingPlayer.playerID, defendingPlayer.playerID, Constants.MESSAGE_TYPE_PLAYER, "shipraided");
                            msg.data = raidReport;
                            msg.fromShipID = raidingShip.shipID;
                            msg.toShipID = defendingShip.shipID;
                            msg.sectorNumber = defendingShip.currentSectorNumber ?? 0;
                            msg.fromSectorNumber = defenderWarpedAway ? defendingShip.lastSectorNumber ?? 0 : 0;
                            msg.toSectorNumber = defenderWarpedAway ? defendingShip.currentSectorNumber ?? 0 : 0;
                            app.galaxyManager.messenger.SendPlayerMessage(galaxyID, defendingPlayer.playerID, msg, true);

                            galaxyManager.AddGalaxyLogEntry(galaxyID, raidingPlayer.playerID, false, logReport);

                            return raidReport;
                        }
                        else if (defendingShip != null && ((defendingShip.Location != raidingShip.Location) || !(spaceCombat || canFightOnPlanet)))
                        {
                            return "SHIPWARPEDAWAY";
                        }
                        else
                        {
                            return "NOTARGET";
                        }
                    }
                }
            }

            return "0";
        }

        public String AttackPort(long galaxyID, long attackingShipID, int sectorNumber, SectorumUser user)
        {
            Player initialAttackingPlayer = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user, true);
            Sector initialSector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNumber);
            long initialPortOwnerID = initialSector?.port?.owningPlayerID ?? 0;
            Player initialPortOwner = initialPortOwnerID > 0
                ? galaxyManager.playerOps.GetPlayerFromDatabase(galaxyID, 0, initialPortOwnerID, "")
                : null;

            List<PlayerMutationScope> scopes = new List<PlayerMutationScope>();
            try
            {
                if (!TryAcquirePlayerMutationScopes(galaxyID, new[] { initialAttackingPlayer, initialPortOwner }, scopes))
                {
                    return ProtocolCodes.IN_BATTLE;
                }

                Player lockedAttackingPlayer = ReloadHumanPlayerForMutation(galaxyID, initialAttackingPlayer);
                Player lockedPortOwner = initialPortOwner != null && lockedAttackingPlayer != null
                    && initialPortOwner.playerID == lockedAttackingPlayer.playerID
                        ? lockedAttackingPlayer
                        : ReloadHumanPlayerForMutation(galaxyID, initialPortOwner);
                if ((initialAttackingPlayer != null && lockedAttackingPlayer == null)
                    || (initialPortOwnerID > 0 && (lockedPortOwner == null || lockedPortOwner.playerID != initialPortOwnerID)))
                {
                    return ProtocolCodes.IN_BATTLE;
                }

                return AttackPortLocked(
                    galaxyID,
                    attackingShipID,
                    sectorNumber,
                    lockedAttackingPlayer,
                    initialSector,
                    lockedPortOwner,
                    initialPortOwnerID);
            }
            finally
            {
                ReleasePlayerMutationScopes(scopes);
            }
        }

        private String AttackPortLocked(
            long galaxyID,
            long attackingShipID,
            int sectorNumber,
            Player attackingPlayer,
            Sector currentSector,
            Player portOwnerSnapshot,
            long expectedPortOwnerID)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);

            double alignmentKillFactor = galaxy.GetDoubleProperty("alignmentKillFactor") / 100.0;
            double experienceKillFactor = galaxy.GetDoubleProperty("experienceKillFactor") / 100.0;
            double podOnlyFactor = galaxy.GetDoubleProperty("podOnlyFactor") / 100.0;

            if (attackingPlayer != null && attackingPlayer.turnsLeft >= galaxy.GetIntProperty("turnsToAttackPort") && currentSector != null && !currentSector.IsImperialSpace && !currentSector.safeZone)
            {
                Ship attackingShip = attackingPlayer.ships[attackingShipID];
                Port port = currentSector.port;

                if (port != null && (attackingShip.Location.IsInCore && attackingShip.currentSectorNumber == currentSector.sectorNumber) && !attackingShip.IsTowingShip && !attackingShip.IsBeingTowed)
                {
                    if (attackingPlayer.HasRookieProtection(galaxy))
                    {
                        ShipActionResult portAttackRookieResult = new ShipActionResult(attackingShipID, sectorNumber);
                        portAttackRookieResult.attackerResult = "SAFE";
                        portAttackRookieResult.defenderResult = "SAFE";
                        return "You have a Federation Flight Permit (Rookie Protection) and cannot attack ports." + Constants.TW_SEPARATOR + portAttackRookieResult.ToJson(true);
                    }

                    if (port.owningPlayerID != expectedPortOwnerID)
                    {
                        return ProtocolCodes.IN_BATTLE;
                    }

                    Player portOwner = portOwnerSnapshot;
                    if (port.owningPlayerID > 0 && (portOwner == null || portOwner.playerID != port.owningPlayerID))
                    {
                        return ProtocolCodes.IN_BATTLE;
                    }
                    if (portOwner != null && portOwner.HasRookieProtection(galaxy))
                    {
                        ShipActionResult portOwnerRookieResult = new ShipActionResult(attackingShipID, sectorNumber);
                        portOwnerRookieResult.attackerResult = "SAFE";
                        portOwnerRookieResult.defenderResult = "SAFE";
                        return portOwner.playerName + " is under Federation Flight Permit (Rookie Protection). You cannot attack their port." + Constants.TW_SEPARATOR + portOwnerRookieResult.ToJson(true);
                    }

                    bool isStardock = port.portType == Constants.PORT_TYPE_STARDOCK;

                    // xp for starting fight
                    if (portOwner != null)
                    {
                        attackingPlayer.alignment -= 25 * (portOwner.alignment < 0 ? -1 : 1);
                        attackingPlayer.experience += 25;
                    }
                    else
                    {
                        if (attackingPlayer.IsGood)
                        {
                            attackingPlayer.alignment -= 25;
                            attackingPlayer.experience += 25;
                        }
                    }

                    String attackingShipName = attackingShip.shipName.ToUpper();
                    String defendingPortName = port.portName;

                    int attackingFighters = attackingShip.fighters;
                    if (attackingFighters > attackingShip.shipClass.maxFightersPerAttack)
                    {
                        attackingFighters = attackingShip.shipClass.maxFightersPerAttack;
                    }

                    int portFighters = 10000 + (10000 * (port.portDefenseLevel / 50));
                    int portShields = 5000 + (5000 * (port.portDefenseLevel / 50));
                    int portStartFighters = portFighters;
                    int portStartShields = portShields;
                    double portOdds = 1 + (2 * (port.portDefenseLevel / 50));

                    double attackingShipTacticalOfficerBonus = attackingShip.ShipHasInventory("crewTacticalOfficer", false) ? .5 : 0;

                    int attackingShipCombatStrength = Convert.ToInt32(Math.Ceiling((attackingFighters + attackingShip.shields) * (attackingShip.shipClass.offensiveOdds + attackingShipTacticalOfficerBonus)));
                    int defendingPortCombatStrength = Convert.ToInt32(Math.Ceiling((portFighters + portShields) * portOdds));


                    double attackerOdds = attackingShip.shipClass.offensiveOdds + attackingShipTacticalOfficerBonus;

                    String attackerOddsString = attackerOdds != Math.Floor(attackerOdds) ? attackerOdds.ToString() : attackerOdds + ".0";
                    String portOddsString = portOdds != Math.Floor(portOdds) ? portOdds.ToString() : portOdds + ".0";

                    String attackReport = attackingShipName + " ATTACKS " + defendingPortName.ToUpper();
                    attackReport += "\n-- FIGHTERS/SHIELDS: " + attackingShipName + "(" + attackingFighters + "/" + attackingShip.shields + ") VS " + defendingPortName.ToUpper() + "(" + portFighters + "/" + portShields + ")";
                    attackReport += "\n-- COMBAT STRENGTH: " + attackingShipName + "(" + (attackingFighters + attackingShip.shields) + " x " + attackerOddsString + " = " + attackingShipCombatStrength + ") VS " + defendingPortName + "(" + (portFighters + portShields) + " x " + portOddsString + " = " + defendingPortCombatStrength + ")";
                    String logReport = attackingShipName + " attacks " + defendingPortName + "! ";

                    String attackerResult = "";
                    String defenderResult = "";
                    bool portOwnerStateChanged = false;
                    bool attackingPlayerDeathPathSavedPlayer = false;

                    //////////////////////////////
                    /// ATTACKER DAMAGE
                    //////////////////////////////

                    int defenderDamageToAssignToAttacker = defendingPortCombatStrength;

                    DamageAssignmentResult shipDAR = attackingShip.AssignDamage(defenderDamageToAssignToAttacker, galaxy.GetIntProperty("disableShipThreshold"), attackerOdds, attackerOdds);

                    attackReport += "\n-- " + attackingShipName + " LOSES " + shipDAR.fightersLost + " FIGHTERS AND " + shipDAR.shieldsLost + " SHIELDS!";

                    if (shipDAR.shipDestroyed || shipDAR.shipDisabled)
                    {
                        attackReport += "\n-- " + attackingShipName + " IS DESTROYED!";

                        if (attackingShip.HasEscapePod)
                        {
                            attackerResult = "PODDED";
                            attackReport += "\n-- " + attackingPlayer.playerName.ToUpper() + " ESCAPES IN AN ESCAPE POD!";

                            if (portOwner != null)
                            {
                                portOwner.experience += Convert.ToInt32(attackingPlayer.experience * experienceKillFactor * podOnlyFactor);
                                portOwner.alignment -= Convert.ToInt32(attackingPlayer.alignment * alignmentKillFactor * podOnlyFactor);
                                portOwnerStateChanged = true;
                            }

                            logReport += attackingShip.shipName + (shipDAR.shipDestroyed ? " is destroyed. " : " is disabled. ");
                        }
                        else
                        {
                            attackReport += "\nx-- WITHOUT AN ESCAPE POD, " + attackingPlayer.playerName.ToUpper() + " IS KILLED!";
                            attackerResult = "KILLED";

                            if (portOwner != null)
                            {
                                portOwner.experience += Convert.ToInt32(attackingPlayer.experience * experienceKillFactor);
                                portOwner.alignment -= Convert.ToInt32(attackingPlayer.alignment * alignmentKillFactor);
                                portOwnerStateChanged = true;
                            }

                            logReport += attackingShip.shipName + (shipDAR.shipDestroyed ? " is destroyed. " : " is disabled.") + " Without an escape pod, " + attackingPlayer.playerName + " is killed! ";
                        }

                        bool deathPathPersistsAttackingPlayer = attackingPlayer.currentShipID == attackingShip.shipID
                            && !attackingPlayer.isAlien
                            && !attackingPlayer.npc;
                        attackingPlayer.DoShipDestroyedOrDisabled(galaxy, attackingShip, attackingShip.disabled, false, attackReport, portOwner != null ? portOwner.playerID : 0, "PORT ATTACK");
                        attackingPlayerDeathPathSavedPlayer = deathPathPersistsAttackingPlayer;
                    }
                    else
                    {
                        attackerResult = "SAFE";
                        Ship.SaveShip(attackingShip);

                        logReport += attackingShip.shipName + " survives. ";
                    }

                    //////////////////////////////
                    /// DEFENDER DAMAGE
                    //////////////////////////////

                    int attackerDamageToAssignToDefender = attackingShipCombatStrength;

                    Ship portShip = new Ship();
                    portShip.fighters = portFighters;
                    portShip.shields = portShields;
                    DamageAssignmentResult portDAR = portShip.AssignDamage(attackerDamageToAssignToDefender, galaxy.GetIntProperty("disableShipThreshold"), portOdds, portOdds);
                    portFighters -= portDAR.fightersLost;
                    portShields -= portDAR.shieldsLost;

                    attackReport += "\n-- " + defendingPortName.ToUpper() + " LOSES " + portDAR.fightersLost + " FIGHTERS AND " + portDAR.shieldsLost + " SHIELDS!";

                    if (portDAR.shipDestroyed)
                    {
                        attackReport += "\n-- " + defendingPortName.ToUpper() + " IS DESTROYED!";

                        Port.DeletePort(port.galaxyID, port.portID);
                        currentSector.port = null;
                        currentSector.portID = 0;
                        currentSector.hasPort = false;
                        currentSector.navHaz += isStardock ? 25 : 5;
                        if (currentSector.navHaz > 100)
                        {
                            currentSector.navHaz = 100;
                        }
                        Sector.SaveSector(currentSector);

                        defenderResult = "DESTROYED";

                        attackingPlayer.experience += 100;
                        attackingPlayer.alignment -= 100;

                        logReport += defendingPortName + " is destroyed!";

                        galaxyManager.portOps.DoBountyCompletionCheck(galaxyID, attackingPlayer.playerID, 0, 0, 0, 0, port.portID, 0, 0, 0);
                    }
                    else
                    {
                        defenderResult = "SAFE";

                        double fightersRemainingAverage = (portFighters * 1.0) / (portStartFighters * 1.0);
                        double shieldsRemainingAverage = (portShields * 1.0) / (portStartShields * 1.0);
                        double remainingAverage = (fightersRemainingAverage + shieldsRemainingAverage) / 2.0;

                        port.portDefenseLevel = Convert.ToInt32(Math.Floor(remainingAverage * port.portDefenseLevel));
                        Port.SavePort(port);

                        logReport += currentSector.port.portName + " survives!";
                    }

                    if (!attackingPlayerDeathPathSavedPlayer || portDAR.shipDestroyed)
                    {
                        Player.SavePlayer(attackingPlayer);
                    }
                    if (portOwnerStateChanged && portOwner.playerID != attackingPlayer.playerID)
                    {
                        Player.SavePlayer(portOwner);
                    }

                    Message msg = new Message(galaxyID, attackingPlayer.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "portattacked");
                    if (defenderResult == "SAFE")
                    {
                        msg.text = attackingShipName.ToUpper() + " ATTACKED " + defendingPortName.ToUpper() + "!";
                    }
                    else
                    {
                        msg.text = attackingShipName.ToUpper() + " ATTACKS AND DESTROYS " + defendingPortName.ToUpper() + "!";
                    }

                    msg.sectorNumber = currentSector.sectorNumber;

                    app.galaxyManager.messenger.SendSectorMessage(galaxyID, currentSector.sectorNumber, msg);

                    ShipActionResult sar = new ShipActionResult(attackingShip.shipID, currentSector.sectorNumber);
                    sar.attackerResult = attackerResult;
                    sar.defenderResult = defenderResult;

                    attackReport = attackReport + Constants.TW_SEPARATOR + sar.ToJson();

                    galaxyManager.AddGalaxyLogEntry(galaxyID, attackingPlayer.playerID, false, logReport);

                    return attackReport;
                }
            }

            return "0";
        }

        private String MoveTomAway(long galaxyID, GalaxyCache galaxyCache, Player tomPlayer, Ship tomShip, long actingShipID, int actingSectorNumber)
        {
            Random rnd = SectorumApp.Instance.GetRandom();
            Sector newSector = GetRandomTomSector(galaxyID, rnd);
            int oldSectorNum = tomShip.currentSectorNumber ?? 0;

            Sector oldSector = galaxyManager.sectorOps.GetSector(galaxyID, oldSectorNum);
            if (oldSector != null && oldSector.lastScanShipCount > 0)
            {
                oldSector.lastScanShipCount--;
            }

            if (newSector.lastScanShipCount == -1)
            {
                newSector.lastScanShipCount = 0;
            }
            newSector.lastScanShipCount++;

            tomPlayer.lastLocationType = LocationType.Core; tomPlayer.lastSectorNumber = oldSectorNum;
            tomPlayer.locationType = LocationType.Core; tomPlayer.currentSectorNumber = newSector.sectorNumber;
            Player.SavePlayer(tomPlayer);

            tomShip.RelocateToSector(newSector.sectorNumber);
            Ship.SaveShip(tomShip);

            galaxyCache.ResetCacheForExturn();

            galaxyManager.AddSystemLogEntry(galaxyID, 0, $"{Constants.TOM_NAME} panicked and warped away from sector {oldSectorNum} to sector {newSector.sectorNumber}!");

            string quote = Constants.TOM_HAIL_MESSAGES[rnd.Next(Constants.TOM_HAIL_MESSAGES.Count)];

            ShipActionResult sar = new ShipActionResult(actingShipID, actingSectorNumber);
            sar.attackerResult = "WARPED";
            sar.defenderResult = "WARPED";
            sar.actionTerminated = true;
            sar.targetShipID = tomShip.shipID;
            sar.stoppingSector = newSector.sectorNumber;

            return $"Tinfoil Tom cloaks rapidly and vanishes! \"{quote}\"" + Constants.TW_SEPARATOR + sar.ToJson(true);
        }

        private Sector GetRandomTomSector(long galaxyID, Random rnd)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            int maxSector = galaxy.GetIntProperty("numberOfSectors", 100);
            int attempts = 0;
            while (attempts < 50)
            {
                int sectorNum = rnd.Next(1, maxSector + 1);
                Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, sectorNum);
                if (sector != null)
                {
                    return sector;
                }
                attempts++;
            }
            return galaxyManager.sectorOps.GetSector(galaxyID, 1);
        }
    }
}
