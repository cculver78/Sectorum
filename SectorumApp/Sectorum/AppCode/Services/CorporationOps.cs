using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Web;
using Sectorum.Models;
using Sectorum.Services;
using Sectorum;
using Sectorum.Database;

namespace Sectorum.Services
{
    public class CorporationOps : SectorumService
    {
        GalaxyManager galaxyManager = null;

        public CorporationOps(GalaxyManager gm)
        {
            this.galaxyManager = gm;
        }

        public String GetCorpFightersAndMines(long galaxyID, long playerID, long corporationID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetSectorItemsForSector", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@OwningPlayerID", playerID },
                { "@OwningCorporationID", corporationID },
                { "@SectorNumber", 0 },
                { "@IgnoreDamagedItems", 0 },
                });
                return JsonConvert.SerializeObject(dt);
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetCorporationsList(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetPlayersAndCorporations", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                });

                var corporations = dt.AsEnumerable()
                    .GroupBy(row => new
                    {
                        CorporationID = (long)row["CorporationID"],
                        CorporationName = (string)row["CorporationName"]
                    })
                    .OrderBy(group => group.Key.CorporationName)
                    .Select(group =>
                    {
                        DataRow ceo = group.FirstOrDefault(row => (string)row["Role"] == "CEO");
                        var logo = Corporation.ResolveCorporationLogoData(group.Key.CorporationID);

                        return new
                        {
                            corporationID = group.Key.CorporationID,
                            corporationName = group.Key.CorporationName,
                            ceoPlayerID = ceo != null ? (long)ceo["PlayerID"] : 0,
                            ceoName = ceo != null ? (string)ceo["PlayerName"] : "",
                            hasCustomLogo = logo.Item1,
                            customLogoRevision = logo.Item2,
                            members = group
                                .OrderByDescending(row => (string)row["Role"] == "CEO")
                                .ThenBy(row => (string)row["PlayerName"])
                                .Select(row => new
                                {
                                    playerID = (long)row["PlayerID"],
                                    playerName = (string)row["PlayerName"],
                                    role = (string)row["Role"]
                                })
                                .ToList()
                        };
                    })
                    .ToList();

                return JsonConvert.SerializeObject(corporations);
            }

            return ProtocolCodes.FAILURE;
        }

        public String FormCorporation(long galaxyID, String corporationName, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null && player.corporationID == 0 && player.CurrentShip.credits >= 100)
            {
                Corporation existingCorp = GetCorporationFromDatabase(galaxyID, 0, corporationName);

                if (existingCorp != null)
                {
                    return ProtocolCodes.NAME_ALREADY_USED;
                }

                Corporation c = new Corporation();
                c.galaxyID = galaxyID;
                c.corporationName = corporationName;
                c.owningPlayerID = player.playerID;
                c.owningPlayerName = player.playerName;

                Corporation.SaveCorporation(c);

                player.corporation = c;
                player.corporationID = c.corporationID;
                Ship ship = player.CurrentShip;
                ship.credits -= 100;
                Ship.SaveShip(ship);
                Player.SavePlayer(player);

                galaxyManager.AddGalaxyLogEntry(galaxy.galaxyID, player.playerID, false, player.playerName + " forms " + corporationName + " corporation.");

                return c.corporationID.ToString();
            }

            return ProtocolCodes.FAILURE;
        }

        public Corporation GetCorporationFromDatabase(long galaxyID, long corporationID, String corporationName)
        {
            DataTable dt = db.ExecuteStoredProcedure("GetCorporation", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                 { "@CorporationID", corporationID },
                 { "@CorporationName", corporationName != null ? corporationName : "" },
                });

            if (dt.Rows.Count > 0)
            {
                Corporation corp = Corporation.LoadCorporation(dt.Rows[0]);

                return corp;
            }

            return null;
        }

        public String SendShareholderInvite(long galaxyID, long corporationID, String playerInvited, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null && player.corporationID > 0 && player.corporation != null && player.playerID == player.corporation.owningPlayerID)
            {
                Player invitedPlayer = galaxyManager.playerOps.GetPlayerByPlayerName(galaxyID, playerInvited);

                if (invitedPlayer == null)
                {
                    return ProtocolCodes.PLAYER_NOT_FOUND;
                }

                if (invitedPlayer.corporationID == corporationID)
                {
                    return ProtocolCodes.PLAYER_ALREADY_IN_CORPORATION;
                }

                String invites = player.corporation.invites;

                if (("," + invites + ",").IndexOf("," + playerInvited + ",") == -1)
                {
                    if (invites.Length > 0)
                    {
                        invites += ",";
                    }

                    invites += invitedPlayer.playerName;

                    player.corporation.invites = invites;

                    Corporation.SaveCorporation(player.corporation);

                    return ProtocolCodes.SUCCESS;
                }
                else
                {
                    return ProtocolCodes.SUCCESS;
                }
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetPlayerShareholderInvites(long galaxyID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (galaxy != null && player != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetPlayerShareholderInvites", new Dictionary<String, dynamic>() {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", player.playerID },
                });

                List<Corporation> corps = new List<Corporation>();

                if (dt.Rows.Count > 0)
                {
                    Corporation corp = Corporation.LoadCorporation(dt.Rows[0]);

                    corps.Add(corp);
                }

                return JsonConvert.SerializeObject(corps);
            }

            return ProtocolCodes.FAILURE;
        }

        public String AnswerShareholderInvite(long galaxyID, long corporationID, bool accept, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            Corporation corp = GetCorporationFromDatabase(galaxyID, corporationID, null);

            if (galaxy != null && player != null && corp != null && corp.invites.ToLower().Contains(player.playerName.ToLower()))
            {
                if (accept)
                {
                    player.corporationID = corporationID;
                    player.corporationName = corp.corporationName;

                    galaxyManager.AddGalaxyLogEntry(galaxy.galaxyID, player.playerID, false, player.playerName + " joins " + corp.corporationName + ".");
                }

                corp.removeInvite(player.playerName);

                Player.SavePlayer(player);
                Corporation.SaveCorporation(corp);

                // because corporations are currently stored in player objects in the cache, we update all the matching corporations that are in memory                    
                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                List<Player> players = gc.GetAllPlayersList();

                foreach (Player p in players)
                {
                    if (p.corporationID == corporationID)
                    {
                        p.corporation = corp;
                        p.corporationName = corp.corporationName;
                    }
                }

                return ProtocolCodes.SUCCESS;
            }
            else
            {
                return ProtocolCodes.FAILURE;
            }
        }

        public String ClearShareholderInvite(long galaxyID, long corporationID, String inviteToClear, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            Corporation corp = GetCorporationFromDatabase(galaxyID, corporationID, null);

            if (galaxy != null && player != null && corp != null)
            {
                corp.removeInvite(inviteToClear);

                Corporation.SaveCorporation(corp);

                // because corporations are currently stored in player objects in the cache, we update all the matching corporations that are in memory                    
                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                List<Player> players = gc.GetAllPlayersList();

                foreach (Player p in players)
                {
                    if (p.corporationID == corporationID)
                    {
                        p.corporation = corp;
                    }
                }

                return ProtocolCodes.SUCCESS;
            }
            else
            {
                return ProtocolCodes.FAILURE;
            }
        }

        public String LeaveCorporation(long galaxyID, long corporationID, long leavingPlayerID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Player leavingPlayer = leavingPlayerID != player.playerID ? galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, leavingPlayerID) : player;

            Corporation corp = GetCorporationFromDatabase(galaxyID, corporationID, null);

            if (galaxy != null && player != null && corp != null && leavingPlayer != null)
            {
                if (leavingPlayerID != player.playerID && corp.owningPlayerID != player.playerID)
                {
                    return ProtocolCodes.FAILURE;
                }

                galaxyManager.AddGalaxyLogEntry(galaxy.galaxyID, player.playerID, false, player.playerName + " leaves " + corp.corporationName + ".");

                leavingPlayer.corporationID = 0;
                leavingPlayer.corporationName = "";

                // If the leaving player was the logo owner, clear the logo association
                if (corp.customLogoUserID != null)
                {
                    Player logoOwnerPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, corp.owningPlayerID);
                    if (logoOwnerPlayer != null && logoOwnerPlayer.playerID == leavingPlayerID)
                    {
                        corp.customLogoID = null;
                        corp.customLogoUserID = null;
                        corp.customLogoAppliedDate = null;
                        Corporation.SaveCorporation(corp);
                    }
                }

                Ship leavingShip = leavingPlayer.CurrentShip;

                if (leavingShip.currentPlanetID > 0)
                {
                    Sector sector = galaxyManager.sectorOps.GetSector(galaxyID, leavingShip.Location.IsInCore ? leavingShip.currentSectorNumber.Value : 0);

                    if (sector != null)
                    {
                        Planet planet = sector.GetPlanet(leavingShip.currentPlanetID);

                        if (planet.owningCorporationID == corporationID)
                        {
                            leavingShip.currentPlanetID = 0;

                            Message msg = new Message(galaxyID, leavingPlayer.playerID, 0, Constants.MESSAGE_TYPE_SECTOR, "shiplaunched");
                            msg.sectorNumber = sector.sectorNumber;
                            msg.shipID = leavingShip.shipID;
                            msg.planetID = planet.planetID;
                            msg.shipName = leavingShip.shipName;

                            leavingShip = (Ship)leavingShip.Clone();
                            leavingShip.CleanHiddenData();
                            msg.obj = leavingShip;

                            app.galaxyManager.messenger.SendSectorMessage(galaxyID, sector.sectorNumber, msg);

                            Ship.SaveShip(leavingPlayer.CurrentShip);
                        }
                    }
                }

                Player.SavePlayer(leavingPlayer);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public List<Player> GetCorporationPlayerListFromDatabase(long galaxyID, long corporationID)
        {
            List<Player> members = new List<Player>();


            DataTable dt = db.ExecuteStoredProcedure("GetCorporationMembers", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                 { "@CorporationID", corporationID },
                });

            if (dt.Rows.Count > 0)
            {
                foreach (DataRow row in dt.Rows)
                {
                    Player p = Player.LoadPlayer(row);

                    // this function is only used for "lists"; we don't want any privileged data in it
                    p.locationType = LocationType.Core; p.currentSectorNumber = 0;
                    p.lastLocationType = LocationType.Core; p.lastSectorNumber = 0;
                    p.bankCredits = 0;
                    p.turnsLeft = 0;

                    members.Add(p);
                }
            }

            return members;
        }

        public String GetCorporationMembers(long galaxyID, long corporationID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                List<Player> members = GetCorporationPlayerListFromDatabase(galaxyID, corporationID);

                foreach (Player p in members)
                {
                    p.PrepareForSerialization(); // note - the members list comes right out of the database, so it's safe to update for serialization
                }

                return JsonConvert.SerializeObject(members);
            }

            return ProtocolCodes.FAILURE;
        }

        public String GetCorporationPlanets(long galaxyID, long corporationID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);

            if (player != null)
            {
                List<Planet> planets = new List<Planet>();

                DataTable dt = db.ExecuteStoredProcedure("GetCorporationPlanets", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                 { "@CorporationID", corporationID },
                });

                if (dt.Rows.Count > 0)
                {
                    foreach (DataRow row in dt.Rows)
                    {
                        Planet p = Planet.LoadPlanet(row);
                        p.citadelPassword = p.citadelPassword.Length > 0 ? "*****" : "";
                        planets.Add(p);

                        p.PrepareForSerialization(); // safe because out of database
                    }
                }

                return JsonConvert.SerializeObject(planets);
            }

            return ProtocolCodes.FAILURE;
        }

        public String ElectNewCeo(long galaxyID, long corporationID, long newCeoPlayerID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Player newCeoPlayer = galaxyManager.playerOps.GetPlayerFromPlayerID(galaxyID, newCeoPlayerID);

            Corporation corp = GetCorporationFromDatabase(galaxyID, corporationID, null);

            if (player != null && newCeoPlayer != null && player.playerID != newCeoPlayer.playerID && corp.owningPlayerID == player.playerID)
            {
                corp.owningPlayerID = newCeoPlayer.playerID;
                corp.owningPlayerName = newCeoPlayer.playerName;
                corp.customLogoID = null;
                corp.customLogoUserID = null;
                corp.customLogoAppliedDate = null;

                Sectorum.Controllers.LogoController.InvalidateLogoCache(galaxyID, corporationID);

                galaxyManager.AddGalaxyLogEntry(galaxy.galaxyID, player.playerID, false, corp.corporationName + " elects " + newCeoPlayer.playerName + " as its new CEO!");

                Corporation.SaveCorporation(corp);

                // because corporations are currently stored in player objects in the cache, we update all the matching corporations that are in memory                    
                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                List<Player> players = gc.GetAllPlayersList();

                foreach (Player p in players)
                {
                    if (p.corporationID == corporationID)
                    {
                        p.corporation = corp;
                        p.corporationName = corp.corporationName;
                    }
                }

                List<Player> members = GetCorporationPlayerListFromDatabase(galaxyID, corporationID);

                foreach (Player member in members)
                {
                    Message msg = new Message(galaxyID, 0, member.playerID, Constants.MESSAGE_TYPE_PLAYER, "newceoelected");                   
                    msg.corporationID = corporationID;
                    msg.playerID = newCeoPlayerID;
                    msg.playerName = newCeoPlayer.playerName;

                    galaxyManager.messenger.SendPlayerMessage(galaxyID, member.playerID, msg);
                }

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String DissolveCorporation(long galaxyID, long corporationID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Corporation corp = GetCorporationFromDatabase(galaxyID, corporationID, null);

            if (player != null && corp != null && player.playerID == corp.owningPlayerID)
            {
                db.ExecuteStoredProcedure("DissolveCorporation", new Dictionary<String, dynamic>() {
                 { "@GalaxyID", galaxyID },
                 { "@CorporationID", corporationID },
                });

                // corporation data can be so extensive, we just clear the entire galaxy cache
                galaxyManager.ClearGalaxyCache(galaxyID);

                Message msg = new Message(galaxyID, 0, 0, Constants.MESSAGE_TYPE_GALAXY, "corporationdissolved");
                msg.corporationID = corporationID;
                msg.corporationName = corp.corporationName;
                galaxyManager.messenger.SendGalaxyMessage(galaxyID, msg, true);

                galaxyManager.AddGalaxyLogEntry(galaxy.galaxyID, player.playerID, false, corp.corporationName + " (CORP) has been dissolved!");

                Sectorum.Controllers.LogoController.InvalidateLogoCache(galaxyID, corporationID);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }
        public String ApplyCustomLogo(long galaxyID, long corporationID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Corporation corp = GetCorporationFromDatabase(galaxyID, corporationID, null);

            if (player != null && corp != null && corp.owningPlayerID == player.playerID)
            {
                PaymentService ps = new PaymentService();
                if (!ps.HasCustomLogoEntitlement(user.userID, galaxyID))
                {
                    return ProtocolCodes.FAILURE;
                }

                DataTable dt = db.ExecuteSQL(@"
                    SELECT TOP 1 LogoID FROM dbo.UserCorporationLogo
                    WHERE UserID = @UserID AND GalaxyID = @GalaxyID AND PlayerID = @PlayerID
                      AND ModerationStatus = 'Approved' AND FileStatus = 'Stored'
                    ORDER BY LogoID DESC",
                    new Dictionary<string, object> { { "@UserID", user.userID }, { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } });

                if (dt.Rows.Count == 0)
                {
                    return ProtocolCodes.FAILURE;
                }

                long logoID = Convert.ToInt64(dt.Rows[0]["LogoID"]);

                corp.customLogoID = logoID;
                corp.customLogoUserID = user.userID;
                corp.customLogoAppliedDate = DateTime.Now;

                Corporation.SaveCorporation(corp);

                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                List<Player> players = gc.GetAllPlayersList();
                foreach (Player p in players)
                {
                    if (p.corporationID == corporationID)
                    {
                        p.corporation = corp;
                    }
                }

                db.ExecuteNonQuery("UPDATE dbo.PlayerCorporationLogoProfile SET CurrentRevision = CurrentRevision + 1 WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID", new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } });
                Sectorum.Controllers.LogoController.InvalidateLogoCache(galaxyID, corporationID);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public String RemoveCustomLogo(long galaxyID, long corporationID, SectorumUser user)
        {
            Galaxy galaxy = galaxyManager.galaxyOps.GetGalaxy(galaxyID);
            Player player = galaxyManager.playerOps.GetPlayerFromUser(galaxyID, user);
            Corporation corp = GetCorporationFromDatabase(galaxyID, corporationID, null);

            if (player != null && corp != null && corp.owningPlayerID == player.playerID)
            {
                corp.customLogoID = null;
                corp.customLogoUserID = null;
                corp.customLogoAppliedDate = null;

                Corporation.SaveCorporation(corp);

                GalaxyCache gc = galaxyManager.GetGalaxyCache(galaxyID);
                List<Player> players = gc.GetAllPlayersList();
                foreach (Player p in players)
                {
                    if (p.corporationID == corporationID)
                    {
                        p.corporation = corp;
                    }
                }

                db.ExecuteNonQuery("UPDATE dbo.PlayerCorporationLogoProfile SET CurrentRevision = CurrentRevision + 1 WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID", new Dictionary<string, object> { { "@GalaxyID", galaxyID }, { "@PlayerID", player.playerID } });
                Sectorum.Controllers.LogoController.InvalidateLogoCache(galaxyID, corporationID);

                return ProtocolCodes.SUCCESS;
            }

            return ProtocolCodes.FAILURE;
        }

        public void ModerateCustomLogo(long logoID, long adminUserID, bool approve, string reason)
        {
            DatabaseHelper db = new DatabaseHelper();
            DataTable dt = db.ExecuteSQL("SELECT UserID, GalaxyID, PlayerID, ModerationStatus, FileStatus FROM dbo.UserCorporationLogo WHERE LogoID = @LogoID",
                new Dictionary<string, object> { { "@LogoID", logoID } });
            
            if (dt.Rows.Count == 0) return;
            long userId = Convert.ToInt64(dt.Rows[0]["UserID"]);
            long? galaxyId = dt.Rows[0]["GalaxyID"] != DBNull.Value ? (long?)Convert.ToInt64(dt.Rows[0]["GalaxyID"]) : null;
            long? playerId = dt.Rows[0]["PlayerID"] != DBNull.Value ? (long?)Convert.ToInt64(dt.Rows[0]["PlayerID"]) : null;
            string oldMod = (string)dt.Rows[0]["ModerationStatus"];
            string oldFile = (string)dt.Rows[0]["FileStatus"];
            string newMod = approve ? "Approved" : "Rejected";

            if (oldMod != "Pending" || oldFile != "Stored" || galaxyId.HasValue != playerId.HasValue) return;

            Sectorum.Controllers.LogoController.InvalidateLogoCacheForUser(userId);

            db.ExecuteSQL(@"
                BEGIN TRAN;
                
                IF @Approve = 1
                BEGIN
                    INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, GalaxyID, PlayerID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                    SELECT LogoID, UserID, GalaxyID, PlayerID, @AdminUserID, 'AutoSupersede', ModerationStatus, 'Superseded', FileStatus, 'PendingDeletion', 'Superseded by new approved logo'
                    FROM dbo.UserCorporationLogo
                    WHERE UserID = @UserID AND ModerationStatus = 'Approved' AND FileStatus = 'Stored'
                      AND ((@GalaxyID IS NOT NULL AND GalaxyID = @GalaxyID AND PlayerID = @PlayerID)
                        OR (@GalaxyID IS NULL AND GalaxyID IS NULL AND PlayerID IS NULL));

                    UPDATE dbo.UserCorporationLogo
                    SET ModerationStatus = 'Superseded', FileStatus = 'PendingDeletion'
                    WHERE UserID = @UserID AND ModerationStatus = 'Approved' AND FileStatus = 'Stored'
                      AND ((@GalaxyID IS NOT NULL AND GalaxyID = @GalaxyID AND PlayerID = @PlayerID)
                        OR (@GalaxyID IS NULL AND GalaxyID IS NULL AND PlayerID IS NULL));
                END

                INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, GalaxyID, PlayerID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                SELECT LogoID, UserID, GalaxyID, PlayerID, @AdminUserID, @Action, ModerationStatus, @NewMod, FileStatus,
                    CASE WHEN @Approve = 0 THEN 'PendingDeletion' ELSE FileStatus END, @Reason
                FROM dbo.UserCorporationLogo
                WHERE LogoID = @LogoID;
                
                UPDATE dbo.UserCorporationLogo
                SET ModerationStatus = @NewMod, ReviewDate = GETDATE(), ReviewingAdminID = @AdminUserID,
                    FileStatus = CASE WHEN @Approve = 0 THEN 'PendingDeletion' ELSE FileStatus END
                WHERE LogoID = @LogoID;

                IF @GalaxyID IS NOT NULL
                BEGIN
                    UPDATE dbo.PlayerCorporationLogoProfile
                    SET CurrentRevision = CurrentRevision + 1
                    WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;

                    IF @Approve = 1
                    BEGIN
                        UPDATE c
                        SET c.CustomLogoID = @LogoID, c.CustomLogoUserID = @UserID
                        FROM dbo.Corporation c
                        WHERE c.GalaxyID = @GalaxyID AND c.OwningPlayerID = @PlayerID
                          AND c.CustomLogoAppliedDate IS NOT NULL AND c.CustomLogoID IS NOT NULL;
                    END
                END
                ELSE
                BEGIN
                    UPDATE dbo.UserCorporationLogoProfile
                    SET CurrentRevision = CurrentRevision + 1
                    WHERE UserID = @UserID;
                END

                COMMIT TRAN;

            ", new Dictionary<string, object> { 
                { "@LogoID", logoID }, { "@UserID", userId }, { "@AdminUserID", adminUserID }, 
                { "@Approve", approve ? 1 : 0 }, { "@NewMod", newMod }, 
                { "@Action", approve ? "Approve" : "Reject" }, 
                { "@GalaxyID", galaxyId.HasValue ? (object)galaxyId.Value : DBNull.Value },
                { "@PlayerID", playerId.HasValue ? (object)playerId.Value : DBNull.Value },
                { "@Reason", reason ?? "" }
            });

            DataTable toDelete = db.ExecuteSQL(@"
                    UPDATE dbo.UserCorporationLogo
                    SET FileStatus = 'Deleting'
                    OUTPUT inserted.LogoID, inserted.FileKey
                    WHERE UserID = @UserID AND FileStatus = 'PendingDeletion'
                      AND ModerationStatus IN ('Superseded', 'Rejected')
                      AND ((@GalaxyID IS NOT NULL AND GalaxyID = @GalaxyID AND PlayerID = @PlayerID)
                        OR (@GalaxyID IS NULL AND GalaxyID IS NULL AND PlayerID IS NULL))",
                    new Dictionary<string, object>
                    {
                        { "@UserID", userId },
                        { "@GalaxyID", galaxyId.HasValue ? (object)galaxyId.Value : DBNull.Value },
                        { "@PlayerID", playerId.HasValue ? (object)playerId.Value : DBNull.Value }
                    });

            string uploadDir = System.IO.Path.Combine(SectorumApp.Instance.dataDirectory, "UserContent", "CorporationLogos");
            foreach (DataRow row in toDelete.Rows)
            {
                long oldLogoId = Convert.ToInt64(row["LogoID"]);
                string fileKey = row["FileKey"] != DBNull.Value ? (string)row["FileKey"] : null;
                bool success = true;
                if (!string.IsNullOrEmpty(fileKey))
                {
                    try
                    {
                        DataTable refDt = db.ExecuteSQL(@"
                            SELECT COUNT(*) AS Cnt FROM dbo.UserCorporationLogo
                            WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND LogoID <> @LogoID",
                            new Dictionary<string, object> { { "@FileKey", fileKey }, { "@LogoID", oldLogoId } });
                        int refCount = Convert.ToInt32(refDt.Rows[0]["Cnt"]);
                        string path = System.IO.Path.Combine(uploadDir, fileKey + ".png");
                        if (refCount == 0 && System.IO.File.Exists(path))
                        {
                            System.IO.File.Delete(path);
                        }
                    }
                    catch
                    {
                        success = false;
                    }
                }

                if (success)
                {
                    db.ExecuteNonQuery(@"
                        UPDATE dbo.UserCorporationLogo
                        SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL, Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                        WHERE LogoID = @LogoID", new Dictionary<string, object> { { "@LogoID", oldLogoId } });
                }
                else
                {
                    db.ExecuteNonQuery("UPDATE dbo.UserCorporationLogo SET FileStatus = 'DeleteFailed' WHERE LogoID = @LogoID",
                        new Dictionary<string, object> { { "@LogoID", oldLogoId } });
                }
            }
        }
    }
}
