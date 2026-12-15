using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Web;
using System.Web.UI;
using Sectorum.Database;
using Sectorum.Models;
using System.Data;
using System.Xml.Linq;
using System.Data.SqlClient;
using Newtonsoft.Json.Linq;
using static System.Collections.Specialized.BitVector32;
using System.Runtime.Remoting.Metadata.W3cXsd2001;

using Sectorum.Util;
using Microsoft.Ajax.Utilities;
using Antlr.Runtime.Misc;
using System.Web.UI.WebControls;
using System.Threading;
using Newtonsoft.Json;
using static System.Net.Mime.MediaTypeNames;
using System.Reflection;
using System.Numerics;
using System.Drawing;

namespace Sectorum.Services
{
    public class GalaxyManager : SectorumService
    {
        public Dictionary<long, GalaxyCache> galaxyCaches = new Dictionary<long, GalaxyCache>();
        public GalaxyMessenger messenger = null;

        public GalaxyOps galaxyOps = null;
        public PlanetOps planetOps = null;
        public PlayerOps playerOps = null;
        public CorporationOps corpOps = null;
        public PortOps portOps = null;
        public SectorOps sectorOps = null;
        public ShipOps shipOps = null;
        public ShipOwnershipApprovalService shipOwnershipApproval = null;
        public ShipCombatService shipCombat = null;
        public ShipMovementService shipMovement = null;
        public ShipDockingService shipDocking = null;
        public ShipDeploymentService shipDeployment = null;
        public ShipEquipmentService shipEquipment = null;
        public ShipInventoryService shipInventory = null;
        public CommunicationsOps communicationsOps = null;
        public AiNpcChatService aiNpcChatService = null;
        public AlienOps alienOps = null;
        public ServerOps serverOps = null;
        public QuestManager questManager = null;
        public VoidMarketOps voidMarketOps = null;
        public PveObjectiveService pveObjectiveService = null;
        public PveProgressService pveProgressService = null;
        public PveContractService pveContractService = null;
        public HostilePopulationService hostilePopulationService = null;
        public AlienRelationshipService alienRelationshipService = null;
        public GalaxyDirectorService galaxyDirectorService = null;
        public OuterRimService outerRimService = null;
        public ResearchService researchService = null;

        String websiteStats = ""; // we cache the stats so we don't run them too often

        public GalaxyManager() : base()
        {
            messenger = new GalaxyMessenger(this);
            galaxyOps = new GalaxyOps(this);
            planetOps = new PlanetOps(this);
            playerOps = new PlayerOps(this);
            pveObjectiveService = new PveObjectiveService(this);
            pveProgressService = new PveProgressService(this);
            pveContractService = new PveContractService(this);
            corpOps = new CorporationOps(this);
            portOps = new PortOps(this);
            sectorOps = new SectorOps(this);
            shipOps = new ShipOps(this);
            shipOwnershipApproval = new ShipOwnershipApprovalService(this);
            shipCombat = new ShipCombatService(this);
            shipMovement = new ShipMovementService(this);
            shipDocking = new ShipDockingService(this);
            shipDeployment = new ShipDeploymentService(this);
            shipEquipment = new ShipEquipmentService(this);
            shipInventory = new ShipInventoryService(this);
            communicationsOps = new CommunicationsOps(this);
            aiNpcChatService = new AiNpcChatService(this);
            galaxyDirectorService = new GalaxyDirectorService(this);
            outerRimService = new OuterRimService(this);
            researchService = new ResearchService();
            alienOps = new AlienOps(this);
            serverOps = new ServerOps(this);
            questManager = new QuestManager(this);
            voidMarketOps = new VoidMarketOps(this);
            hostilePopulationService = new HostilePopulationService(this);
            alienRelationshipService = new AlienRelationshipService();
        }

        #region CACHE
        /**************************************************************************
         ************************** GALAXY/SECTOR ACTIONS ********************************
         *************************************************************************/

        public void ClearCache()
        {
            galaxyCaches.Clear();
        }

        public String ClearGalaxyCache(long galaxyID)
        {
            // note we use this when we have made database changes to a running galaxy; it just forces a data reload since normally the memory is synched with the database
            GalaxyCache oldGC = GetGalaxyCache(galaxyID);

            galaxyCaches.Remove(galaxyID);

            galaxyOps.GetGalaxy(galaxyID); // start the reload of data into the cache

            foreach (long playerID in oldGC.playerIDUserIDMap.Keys) // these are the "active players", so we reload them
            {
                playerOps.GetPlayerFromPlayerID(galaxyID, playerID); // this adds the active players back into the cache
            }

            return "1";
        }

        public GalaxyCache GetGalaxyCache(long galaxyID)
        {
            if (galaxyID <= 0)
            {
                return null;
            }

            if (galaxyCaches.TryGetValue(galaxyID, out GalaxyCache cache))
            {
                return cache;
            }
            else
            {
                galaxyOps.GetGalaxy(galaxyID);
                if (galaxyCaches.TryGetValue(galaxyID, out GalaxyCache refreshedCache))
                {
                    return refreshedCache;
                }
                else
                {
                    return null;
                }
            }
        }

        public void ClearExpiredSectors()
        {
            foreach (GalaxyCache gc in galaxyCaches.Values) 
            {
                gc.ClearExpiredSectors();
            }
        }

        public void ClearExpiredPlayers()
        {
            foreach (GalaxyCache gc in galaxyCaches.Values)
            {
                gc.ClearExpiredPlayers();
            }
        }

        public void ClearExpiredLogos()
        {
            try
            {
                DataTable dt = db.ExecuteSQL(@"
                    BEGIN TRAN;
                    DECLARE @ExpiredUsers TABLE (UserID BIGINT);
                    DECLARE @ExpiredPlayers TABLE (GalaxyID BIGINT, PlayerID BIGINT);
                    
                    INSERT INTO @ExpiredUsers (UserID)
                    SELECT UserID FROM dbo.UserCorporationLogoProfile
                    WHERE ScheduledDeletionDate <= GETDATE() AND FilesDeletedDate IS NULL;

                    INSERT INTO @ExpiredPlayers (GalaxyID, PlayerID)
                    SELECT GalaxyID, PlayerID FROM dbo.PlayerCorporationLogoProfile
                    WHERE ScheduledDeletionDate <= GETDATE() AND FilesDeletedDate IS NULL;
                    
                    IF EXISTS (SELECT 1 FROM @ExpiredUsers)
                    BEGIN
                        UPDATE dbo.UserCorporationLogoProfile 
                        SET CurrentRevision = CurrentRevision + 1, FilesDeletedDate = GETDATE()
                        WHERE UserID IN (SELECT UserID FROM @ExpiredUsers);

                        UPDATE c
                        SET c.CustomLogoUserID = NULL, c.CustomLogoAppliedDate = NULL, c.CustomLogoID = NULL
                        FROM dbo.Corporation c
                        WHERE c.CustomLogoUserID IN (SELECT UserID FROM @ExpiredUsers)
                          AND c.CustomLogoID IS NULL;

                        INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                        SELECT l.LogoID, l.UserID, 0, 'ExpirationDeletion', l.ModerationStatus, 'Canceled', l.FileStatus, 'PendingDeletion', 'Grace period expired'
                        FROM dbo.UserCorporationLogo l
                        WHERE l.UserID IN (SELECT UserID FROM @ExpiredUsers)
                          AND l.GalaxyID IS NULL AND l.PlayerID IS NULL AND l.FileStatus = 'Stored';

                        UPDATE dbo.UserCorporationLogo
                        SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                        WHERE UserID IN (SELECT UserID FROM @ExpiredUsers)
                          AND GalaxyID IS NULL AND PlayerID IS NULL AND FileStatus = 'Stored';
                    END

                    IF EXISTS (SELECT 1 FROM @ExpiredPlayers)
                    BEGIN
                        UPDATE pp
                        SET CurrentRevision = pp.CurrentRevision + 1, FilesDeletedDate = GETDATE()
                        FROM dbo.PlayerCorporationLogoProfile pp
                        INNER JOIN @ExpiredPlayers ep ON pp.GalaxyID = ep.GalaxyID AND pp.PlayerID = ep.PlayerID;

                        UPDATE c
                        SET c.CustomLogoID = NULL, c.CustomLogoAppliedDate = NULL
                        FROM dbo.Corporation c
                        INNER JOIN @ExpiredPlayers ep ON c.GalaxyID = ep.GalaxyID AND c.OwningPlayerID = ep.PlayerID;

                        INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, GalaxyID, PlayerID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                        SELECT l.LogoID, l.UserID, l.GalaxyID, l.PlayerID, 0, 'ExpirationDeletion', l.ModerationStatus, 'Canceled', l.FileStatus, 'PendingDeletion', 'Grace period expired'
                        FROM dbo.UserCorporationLogo l
                        INNER JOIN @ExpiredPlayers ep ON l.GalaxyID = ep.GalaxyID AND l.PlayerID = ep.PlayerID
                        WHERE l.FileStatus = 'Stored';

                        UPDATE l
                        SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                        FROM dbo.UserCorporationLogo l
                        INNER JOIN @ExpiredPlayers ep ON l.GalaxyID = ep.GalaxyID AND l.PlayerID = ep.PlayerID
                        WHERE l.FileStatus = 'Stored';
                    END
                    COMMIT TRAN;

                    UPDATE dbo.UserCorporationLogo
                    SET FileStatus = 'Deleting'
                    OUTPUT inserted.LogoID, inserted.FileKey
                    WHERE FileStatus IN ('PendingDeletion', 'DeleteFailed');
                ");

                string uploadDir = System.IO.Path.Combine(SectorumApp.Instance.dataDirectory, "UserContent", "CorporationLogos");
                
                foreach (DataRow row in dt.Rows)
                {
                    long logoId = (long)row["LogoID"];
                    string fileKey = row["FileKey"] != DBNull.Value ? (string)row["FileKey"] : null;
                    
                    bool success = true;
                    if (!string.IsNullOrEmpty(fileKey))
                    {
                        try
                        {
                            // Reference-count check: do not delete file if another stored logo shares this FileKey
                            DataTable refDt = db.ExecuteSQL("SELECT COUNT(*) AS Cnt FROM dbo.UserCorporationLogo WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND LogoID <> @LogoID",
                                new Dictionary<string, object> { { "@FileKey", fileKey }, { "@LogoID", logoId } });
                            int refCount = (refDt.Rows.Count > 0 && refDt.Rows[0]["Cnt"] != DBNull.Value) ? Convert.ToInt32(refDt.Rows[0]["Cnt"]) : 0;

                            if (refCount == 0)
                            {
                                string path = System.IO.Path.Combine(uploadDir, fileKey + ".png");
                                if (System.IO.File.Exists(path))
                                {
                                    System.IO.File.Delete(path);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            success = false;
                            SectorumApp.Instance.logToDisk($"Failed to delete logo file {fileKey}: {ex.Message}");
                        }
                    }

                    if (success)
                    {
                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserCorporationLogo
                            SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL, Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                            WHERE LogoID = @LogoID", 
                            new Dictionary<string, object> { { "@LogoID", logoId } });
                    }
                    else
                    {
                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserCorporationLogo
                            SET FileStatus = 'DeleteFailed'
                            WHERE LogoID = @LogoID", 
                            new Dictionary<string, object> { { "@LogoID", logoId } });
                    }
                }

                // Invalidate all cached logo entries since multiple users/corporations may be affected
                Sectorum.Controllers.LogoController.InvalidateLogoCacheForUser(0);
            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"ClearExpiredLogos error: {ex.Message}");
            }
        }

        public void ClearExpiredPlayerPictures()
        {
            try
            {
                DataTable dt = db.ExecuteSQL(@"
                    BEGIN TRAN;
                    DECLARE @ExpiredUsers TABLE (UserID BIGINT);

                    INSERT INTO @ExpiredUsers (UserID)
                    SELECT UserID FROM dbo.UserPlayerPictureProfile
                    WHERE ScheduledDeletionDate <= GETDATE() AND FilesDeletedDate IS NULL;

                    IF EXISTS (SELECT 1 FROM @ExpiredUsers)
                    BEGIN
                        UPDATE dbo.UserPlayerPictureProfile
                        SET CurrentRevision = CurrentRevision + 1, FilesDeletedDate = GETDATE()
                        WHERE UserID IN (SELECT UserID FROM @ExpiredUsers);

                        INSERT INTO dbo.UserPlayerPictureModerationLog (PictureID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                        SELECT p.PictureID, p.UserID, 0, 'GraceDeletion', p.ModerationStatus, 'Canceled', p.FileStatus, 'PendingDeletion', 'Grace period expired'
                        FROM dbo.UserPlayerPicture p
                        WHERE p.UserID IN (SELECT UserID FROM @ExpiredUsers)
                          AND p.FileStatus = 'Stored';

                        UPDATE dbo.UserPlayerPicture
                        SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                        WHERE UserID IN (SELECT UserID FROM @ExpiredUsers)
                          AND FileStatus = 'Stored';
                    END
                    COMMIT TRAN;

                    UPDATE dbo.UserPlayerPicture
                    SET FileStatus = 'Deleting'
                    OUTPUT inserted.PictureID, inserted.FileKey
                    WHERE FileStatus IN ('PendingDeletion', 'DeleteFailed', 'Deleting');
                ");

                string uploadDir = System.IO.Path.Combine(SectorumApp.Instance.dataDirectory, "UserContent", "PlayerPictures");

                foreach (DataRow row in dt.Rows)
                {
                    long pictureId = (long)row["PictureID"];
                    string fileKey = row["FileKey"] != DBNull.Value ? (string)row["FileKey"] : null;

                    bool success = true;
                    if (!string.IsNullOrEmpty(fileKey))
                    {
                        try
                        {
                            DataTable refDt = db.ExecuteSQL("SELECT COUNT(*) AS Cnt FROM dbo.UserPlayerPicture WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND PictureID <> @PictureID",
                                new Dictionary<string, object> { { "@FileKey", fileKey }, { "@PictureID", pictureId } });
                            int refCount = (refDt.Rows.Count > 0 && refDt.Rows[0]["Cnt"] != DBNull.Value) ? Convert.ToInt32(refDt.Rows[0]["Cnt"]) : 0;

                            if (refCount == 0)
                            {
                                string path = System.IO.Path.Combine(uploadDir, fileKey + ".png");
                                if (System.IO.File.Exists(path))
                                {
                                    System.IO.File.Delete(path);
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            success = false;
                            SectorumApp.Instance.logToDisk($"Failed to delete player picture file {fileKey}: {ex.Message}");
                        }
                    }

                    if (success)
                    {
                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserPlayerPicture
                            SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL, Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                            WHERE PictureID = @PictureID",
                            new Dictionary<string, object> { { "@PictureID", pictureId } });
                    }
                    else
                    {
                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserPlayerPicture
                            SET FileStatus = 'DeleteFailed'
                            WHERE PictureID = @PictureID",
                            new Dictionary<string, object> { { "@PictureID", pictureId } });
                    }
                }

            }
            catch (Exception ex)
            {
                SectorumApp.Instance.logToDisk($"ClearExpiredPlayerPictures error: {ex.Message}");
            }
        }

        public String DeleteAccountLogo(long userID)
        {
            return DeleteAccountLogo(userID, null, null);
        }

        public String DeleteAccountLogo(long userID, long? galaxyID, long? playerID)
        {
            try
            {
                DataTable dt;

                if (galaxyID.HasValue && playerID.HasValue && galaxyID.Value > 0 && playerID.Value > 0)
                {
                    dt = db.ExecuteSQL(@"
                        BEGIN TRAN;
                        UPDATE dbo.PlayerCorporationLogoProfile
                        SET CurrentRevision = CurrentRevision + 1, FilesDeletedDate = GETDATE()
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;

                        UPDATE c
                        SET c.CustomLogoID = NULL, c.CustomLogoAppliedDate = NULL
                        FROM dbo.Corporation c
                        WHERE c.GalaxyID = @GalaxyID AND c.OwningPlayerID = @PlayerID;

                        INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, GalaxyID, PlayerID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                        SELECT l.LogoID, l.UserID, l.GalaxyID, l.PlayerID, 0, 'UserDeletion', l.ModerationStatus, 'Canceled', l.FileStatus, 'PendingDeletion', 'User explicitly deleted logo'
                        FROM dbo.UserCorporationLogo l
                        WHERE l.GalaxyID = @GalaxyID AND l.PlayerID = @PlayerID AND l.FileStatus = 'Stored';

                        UPDATE dbo.UserCorporationLogo
                        SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND FileStatus = 'Stored';
                        COMMIT TRAN;

                        UPDATE dbo.UserCorporationLogo
                        SET FileStatus = 'Deleting'
                        OUTPUT inserted.LogoID, inserted.FileKey
                        WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID AND FileStatus IN ('PendingDeletion', 'DeleteFailed');
                    ", new Dictionary<string, object> { { "@GalaxyID", galaxyID.Value }, { "@PlayerID", playerID.Value } });
                }
                else
                {
                    dt = db.ExecuteSQL(@"
                        BEGIN TRAN;
                        UPDATE dbo.UserCorporationLogoProfile
                        SET CurrentRevision = CurrentRevision + 1, FilesDeletedDate = GETDATE()
                        WHERE UserID = @UserID;

                        UPDATE c
                        SET c.CustomLogoUserID = NULL, c.CustomLogoAppliedDate = NULL, c.CustomLogoID = NULL
                        FROM dbo.Corporation c
                        WHERE c.CustomLogoUserID = @UserID;

                        INSERT INTO dbo.UserCorporationLogoModerationLog (LogoID, UserID, AdminUserID, Action, PreviousModerationStatus, NewModerationStatus, PreviousFileStatus, NewFileStatus, Reason)
                        SELECT l.LogoID, l.UserID, 0, 'UserDeletion', l.ModerationStatus, 'Canceled', l.FileStatus, 'PendingDeletion', 'User explicitly deleted logo'
                        FROM dbo.UserCorporationLogo l
                        WHERE l.UserID = @UserID AND l.FileStatus = 'Stored';

                        UPDATE dbo.UserCorporationLogo
                        SET ModerationStatus = 'Canceled', FileStatus = 'PendingDeletion'
                        WHERE UserID = @UserID AND FileStatus = 'Stored';
                        COMMIT TRAN;

                        UPDATE dbo.UserCorporationLogo
                        SET FileStatus = 'Deleting'
                        OUTPUT inserted.LogoID, inserted.FileKey
                        WHERE UserID = @UserID AND FileStatus IN ('PendingDeletion', 'DeleteFailed');
                    ", new Dictionary<string, object> { { "@UserID", userID } });
                }

                string uploadDir = System.IO.Path.Combine(SectorumApp.Instance.dataDirectory, "UserContent", "CorporationLogos");
                
                foreach (DataRow row in dt.Rows)
                {
                    long logoId = (long)row["LogoID"];
                    string fileKey = row["FileKey"] != DBNull.Value ? (string)row["FileKey"] : null;
                    
                    bool success = true;
                    if (!string.IsNullOrEmpty(fileKey))
                    {
                        try
                        {
                            // Reference-count check: do not delete file if another stored logo shares this FileKey
                            DataTable refDt = db.ExecuteSQL("SELECT COUNT(*) AS Cnt FROM dbo.UserCorporationLogo WHERE FileKey = @FileKey AND FileStatus = 'Stored' AND LogoID <> @LogoID",
                                new Dictionary<string, object> { { "@FileKey", fileKey }, { "@LogoID", logoId } });
                            int refCount = (refDt.Rows.Count > 0 && refDt.Rows[0]["Cnt"] != DBNull.Value) ? Convert.ToInt32(refDt.Rows[0]["Cnt"]) : 0;

                            if (refCount == 0)
                            {
                                string path = System.IO.Path.Combine(uploadDir, fileKey + ".png");
                                if (System.IO.File.Exists(path))
                                {
                                    System.IO.File.Delete(path);
                                }
                            }
                        }
                        catch (Exception)
                        {
                            success = false;
                        }
                    }

                    if (success)
                    {
                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserCorporationLogo
                            SET FileStatus = 'Deleted', FileKey = NULL, OriginalFilename = NULL, MimeType = NULL, Width = NULL, Height = NULL, FileSize = NULL, FilesDeletedDate = GETDATE()
                            WHERE LogoID = @LogoID", 
                            new Dictionary<string, object> { { "@LogoID", logoId } });
                    }
                    else
                    {
                        db.ExecuteNonQuery(@"
                            UPDATE dbo.UserCorporationLogo
                            SET FileStatus = 'DeleteFailed'
                            WHERE LogoID = @LogoID", 
                            new Dictionary<string, object> { { "@LogoID", logoId } });
                    }
                }
                
                Sectorum.Controllers.LogoController.InvalidateLogoCacheForUser(userID);

                return ProtocolCodes.SUCCESS;
            }
            catch (Exception)
            {
                return ProtocolCodes.FAILURE;
            }
        }

        public void ClearStagnantDockedShips()
        {
            foreach (GalaxyCache gc in galaxyCaches.Values)
            {
                shipOps.ClearStagnantDockedShips(gc.galaxyID);
            }
        }

        public void UpdatePlayerAchievements()
        {
            foreach (GalaxyCache gc in galaxyCaches.Values)
            {
                playerOps.UpdatePlayerAchievements(gc.galaxyID, null);
            }
        }

        public void UpdateGameStats()
        {
            foreach (GalaxyCache gc in galaxyCaches.Values)
            {
                galaxyOps.UpdateGameStats(gc.galaxyID);
            }
        }

        #endregion

        #region MISC
        /**************************************************************************
         ************************** MISC ACTIONS ********************************
         *************************************************************************/
        static int debugAdventureAddIdx = 0;

        public String ExecuteAdminDebugMenuCommand(long galaxyID, long shipID, int sectorNumber, String debugCommand, string data, bool withAdminOverride, SectorumUser user)
        {
            Galaxy galaxy = galaxyOps.GetGalaxy(galaxyID);
            Player player = playerOps.GetPlayerFromUser(galaxyID, user);
            Sector sector = sectorOps.GetSector(galaxyID, sectorNumber);
            GalaxyCache gc = GetGalaxyCache(galaxyID);

            Random rnd = SectorumApp.Instance.GetRandom();

            if (player != null && sector != null && (user.isAdmin || withAdminOverride))
            {
                Ship ship = player.ships[shipID];

                if (ship != null)
                {
                    String extResult = "";

                    if (debugCommand == "givecredits")
                    {
                        ship.credits += 1000000;
                    }
                    else if (debugCommand == "givexps")
                    {
                        player.experience += 1000;
                    }
                    else if (debugCommand == "givealignment")
                    {
                        player.alignment += 100;
                    }
                    else if (debugCommand == "takealignment")
                    {
                        player.alignment -= 100;
                    }
                    else if (debugCommand == "givefuel_ore_equip")
                    {
                        ship.fuelHolds += 10;
                        ship.equipmentHolds += 10;
                        ship.organicsHolds += 10;
                    }
                    else if (debugCommand == "givecolonists")
                    {
                        ship.colonistHolds += 10;
                    }
                    else if (debugCommand == "addnavhaz")
                    {
                        sector.navHaz += 5.0;
                    }
                    else if (debugCommand == "createdefenderl1")
                    {
                        Player neutralPlayer = playerOps.CreateNeutralPlayer(galaxyID);

                        Ship enemyShip = neutralPlayer.CurrentShip;

                        // create enemy ship
                        enemyShip.totalHolds = galaxy.GetIntProperty("playerStartingHolds") - 5;
                        enemyShip.fighters = galaxy.GetIntProperty("playerStartingFighters") - 5;
                        enemyShip.locationType = LocationType.Core; enemyShip.currentSectorNumber = ship.currentSectorNumber;
                        enemyShip.lastLocationType = LocationType.Core; enemyShip.lastSectorNumber = ship.currentSectorNumber;

                        neutralPlayer.locationType = LocationType.Core; neutralPlayer.currentSectorNumber = enemyShip.currentSectorNumber;
                        neutralPlayer.lastLocationType = LocationType.Core; neutralPlayer.lastSectorNumber = enemyShip.lastSectorNumber;

                        Player.SavePlayer(neutralPlayer);
                        Ship.SaveShip(enemyShip);
                    }
                    else if (debugCommand == "createdis-ship")
                    {
                        Player neutralPlayer = playerOps.CreateNeutralPlayer(galaxyID);

                        Ship enemyShip = neutralPlayer.CurrentShip;

                        // create enemy ship
                        enemyShip.totalHolds = galaxy.GetIntProperty("playerStartingHolds") - 5;
                        enemyShip.fighters = galaxy.GetIntProperty("playerStartingFighters") - 5;
                        enemyShip.locationType = LocationType.Core; enemyShip.currentSectorNumber = ship.currentSectorNumber;
                        enemyShip.lastLocationType = LocationType.Core; enemyShip.lastSectorNumber = ship.currentSectorNumber;
                        enemyShip.piloted = false;
                        enemyShip.disabled = true;

                        neutralPlayer.locationType = LocationType.Core; neutralPlayer.currentSectorNumber = enemyShip.currentSectorNumber;
                        neutralPlayer.lastLocationType = LocationType.Core; neutralPlayer.lastSectorNumber = enemyShip.lastSectorNumber;

                        Player.SavePlayer(neutralPlayer);
                        Ship.SaveShip(enemyShip);

                        sector.SendSectorEntryMessage(neutralPlayer, enemyShip);
                    }
                    else if (debugCommand == "giveequipment")
                    {
                        string[] weapons = "itemQuantumTunneler,itemPlanetScanner,itemSpectrographicScanner,itemGravityScanner,itemEscapePod,itemShipScanner,itemWormDrive,itemSubspaceProbeMini,itemSubspaceProbeCarbon,itemSubspaceProbeNitro,itemSubspaceProbeBlade,itemMineDisruptor".Split(',');
                        foreach (String wkey in weapons)
                        {
                            Inventory inv = ship.GetInventory(wkey, false);

                            if (inv == null)
                            {
                                inv = Inventory.CreateInventory(wkey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                            }
                            else
                            {
                                inv.count += 1;
                            }

                            Inventory.SaveInventory(inv);
                            ship.inventory.Add(inv);
                        }
                    }
                    else if (debugCommand == "giveallcrew")
                    {
                        string[] crew = "crewScienceOfficer,crewTacticalOfficer,crewCommunicationsOfficer,crewCaptain,crewChiefEngineer,crewSecurityChief,crewHelmsman,crewMedicalOfficer,crewNavigator,crewCargoSpecialist,crewDiplomat,crewOperationsExpert,crewBountyHunter".Split(',');
                        foreach (String wkey in crew)
                        {
                            Inventory inv = ship.GetInventory(wkey, false);

                            if (inv == null)
                            {
                                inv = Inventory.CreateInventory(wkey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                                inv.itemDetails = "Crew 7 of " + rnd.Next(1000) + "|description|gorgon";
                            }

                            inv.count = 1;
                            Inventory.SaveInventory(inv);
                            ship.inventory.Add(inv);
                        }
                    }
                    else if (debugCommand == "giveweapons")
                    {
                        string[] weapons = "itemBloomMissile,itemMarkerBeacon,itemRedMatterDevice,itemCloakingDevice,itemPhotonMissile,itemSentryMine,itemTrackingMine".Split(',');
                        foreach (String wkey in weapons)
                        {
                            Inventory inv = ship.GetInventory(wkey, false);

                            if (inv == null)
                            {
                                inv = Inventory.CreateInventory(wkey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                            }

                            inv.count += 3;
                            Inventory.SaveInventory(inv);
                            ship.inventory.Add(inv);
                        }
                    }
                    else if (debugCommand == "makegod")
                    {
                        ShipClass godClass = gc.shipClasses.Values
                            .Where((sc) => sc.IsValid && !sc.IsEscapePod)
                            .OrderByDescending((sc) => sc.maxFighters + sc.maxShields + sc.maxHolds)
                            .ThenByDescending((sc) => sc.shipBaseCost)
                            .FirstOrDefault();

                        if (godClass == null)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        ship.shipClassKey = godClass.key;
                        ship.shipClass = godClass;
                        ship.totalHolds = godClass.maxHolds;
                        ship.fighters = godClass.maxFighters;
                        ship.shields = godClass.maxShields;
                        ship.fuelHolds = 0;
                        ship.organicsHolds = 0;
                        ship.equipmentHolds = 0;
                        ship.colonistHolds = 0;
                        ship.disabled = false;
                        ship.cloaked = false;
                        ship.daysCloaked = 0;
                        ship.stealthModeEnabled = godClass.stealthCapable;

                        string[] godItems = "itemQuantumTunneler,itemPlanetScanner,itemSpectrographicScanner,itemGravityScanner,itemEscapePod,itemShipScanner,itemWormDrive,itemNavSentinel,itemSubspaceProbeMini,itemSubspaceProbeCarbon,itemSubspaceProbeNitro,itemSubspaceProbeBlade,itemMineDisruptor,itemBloomMissile,itemMarkerBeacon,itemRedMatterDevice,itemCloakingDevice,itemPhotonMissile,itemSentryMine,itemTrackingMine".Split(',');

                        foreach (String itemKey in godItems)
                        {
                            if (!godClass.IsShipClassAllowedToHaveItem(itemKey))
                            {
                                continue;
                            }

                            Inventory inv = ship.GetInventory(itemKey, false);

                            if (inv == null)
                            {
                                inv = Inventory.CreateInventory(itemKey, galaxyID, shipID, 0, 0, player.playerID, "", false);
                                ship.inventory.Add(inv);
                            }

                            int max = godClass.GetInventoryItemMax(itemKey);
                            inv.count = max > 0 ? max : 100;

                            Inventory.SaveInventory(inv);
                        }
                    }
                    else if (debugCommand == "giveinventoryitem")
                    {
                        List<String> itemArr = data.Split(new string[] { "____DEBUG____" }, StringSplitOptions.RemoveEmptyEntries).ToList();
                        data = itemArr[0];
                        String itemDetails = itemArr[1];
                        if (itemDetails == "NONE")
                        {
                            itemDetails = "";
                        }
                        else
                        {
                            itemDetails = itemDetails.Replace("[PIPE]", "|");
                        }

                        if (itemDetails == "")
                        {
                            if (data.ToLower().StartsWith("crew"))
                            {
                                List<AlienClass> acArr = GetGalaxyCache(galaxyID).alienClasses.Values.ToList();
                                AlienClass ac = acArr[app.GetRandom().Next(acArr.Count)];

                                // inv.itemDetails = crewName + "|" + crewDescription + "|" + crewRace;
                                itemDetails = data + "|" + data + "|" + ac.alienClassKey;
                            }
                            else if (data.ToLower().StartsWith("artifact"))
                            {
                                // inv.itemDetails = name + "|" + description + "|" + power + "|" + powerDescription;
                                itemDetails = data + "|" + data + "|" + data + "|" + data;
                            }
                        }

                        Inventory inv = Inventory.CreateInventory(data, galaxyID, shipID, 0, 0, player.playerID, itemDetails, false);
                        Inventory.SaveInventory(inv);
                        ship.inventory.Add(inv);
                    }
                    else if (debugCommand == "dohousekeeping")
                    {
                        GetStaticWebsiteStats(true);
                        messenger.ClearExpiredMessages();
                        ClearExpiredSectors();
                        ClearExpiredPlayers();
                        ClearStagnantDockedShips();

                        playerOps.UpdatePlayerAchievements(galaxyID, null);
                        galaxyOps.UpdateGameStats(galaxyID);
                    }
                    else if (debugCommand == "mapsectors1-10")
                    {
                        for (int i = 1; i <= 10; i++)
                        {
                            Sector s = sectorOps.GetSector(galaxyID, i);
                            if (s != null)
                            {
                                playerOps.DoSectorVisitedDataUpdate(galaxy, player, s);
                            }
                        }
                    }
                    else if (debugCommand == "mapgalaxy")
                    {
                        int numberOfSectors = galaxy.GetIntProperty("numberOfSectors");
                        for (int i = 1; i <= numberOfSectors; i++)
                        {
                            Sector s = sectorOps.GetSector(galaxyID, i);
                            if (s != null)
                            {
                                playerOps.DoSectorVisitedDataUpdate(galaxy, player, s);
                            }
                        }
                    }
                    else if (debugCommand == "givefigs_shields_holds")
                    {
                        ship.EnsureValidShipClass();
                        ship.totalHolds = ship.shipClass.maxHolds;
                        ship.shields = ship.shipClass.maxShields;
                        ship.fighters = ship.shipClass.maxFighters;
                    }
                    else if (debugCommand == "givefuel_ore_equip")
                    {
                        int free = ship.totalHolds - ship.UsedHolds;
                        if (free > 0)
                        {
                            int per = free / 3;
                            ship.fuelHolds += per;
                            ship.organicsHolds += per;
                            ship.equipmentHolds += per; // any remainder is ignored
                        }
                    }
                    else if (debugCommand == "givecolonists")
                    {
                        int free = ship.totalHolds - ship.UsedHolds;
                        if (free > 0)
                        {
                            ship.colonistHolds += free;
                        }
                    }
                    else if (debugCommand == "runexturn")
                    {
                        return galaxyOps.RunGalaxyExturn(galaxy);
                    }
                    else if (debugCommand == "serverdebug1")
                    {

                    }
                    else if (debugCommand == "addnpcship")
                    {
                        if (String.Equals(data, "alien", StringComparison.OrdinalIgnoreCase))
                        {
                            List<AlienClass> acs = alienOps.GetAlienClasses(galaxyID).Values.ToList();
                            acs = ListUtil.Shuffle(acs, rnd);

                            AlienClass ac = acs[rnd.Next(acs.Count)];

                            Player aplayer = playerOps.GetPlayerByPlayerName(galaxy.galaxyID, "Alien (" + ac.alienClassName + ")");

                            alienOps.CreateAlienShip(gc, galaxy, aplayer, acs[rnd.Next(acs.Count)], sector, rnd, (int)Ship.ROLE_ROAMING_HOSTILE);
                        }
                        else if (String.Equals(data, "pirate", StringComparison.OrdinalIgnoreCase))
                        {
                            BigBangGenerator bbg = new BigBangGenerator();
                            bbg.GeneratePirate(gc, galaxy, rnd, -1, sector.sectorNumber);
                        }
                        else if (String.Equals(data, "police", StringComparison.OrdinalIgnoreCase))
                        {
                            BigBangGenerator bbg = new BigBangGenerator();
                            bbg.GeneratePoliceShip(gc, galaxy, rnd, sector);
                        }
                    }
                    else if (debugCommand == "giveturns")
                    {
                        player.turnsLeft += 1000;
                    }
                    else if (debugCommand == "addadventure")
                    {
                        List<String> adventures = Constants.ADVENTURE_TYPES.Split(',').ToList();
                        sector.adventureType = adventures[debugAdventureAddIdx++ % adventures.Count];

                        extResult = sector.adventureType;
                    }
                    else if (debugCommand == "fillplanet")
                    {
                        Planet planet = sector.GetPlanet(ship.currentPlanetID);
                        
                        if (planet == null && sector.planets.Count > 0)
                        {
                            planet = sector.planets[0];
                        }

                        if (planet != null)
                        {
                            planet.fuel = 20000;
                            planet.organics = 20000;
                            planet.equipment = 20000;
                            planet.colonistsOnFuel = 20000;
                            planet.colonistsOnOrganics = 20000;
                            planet.colonistsOnEquipment = 20000;
                            planet.fighters = 1000;
                            planet.planetaryShields = 100;
                            Planet.SavePlanet(planet);
                        }
                    }
                    else if (debugCommand == "createplanet")
                    {
                        PlanetClass selectedClass = gc.planetClasses.Values.FirstOrDefault(pc =>
                            String.Equals(pc.classKey, data, StringComparison.OrdinalIgnoreCase));

                        if (selectedClass == null)
                        {
                            return ProtocolCodes.FAILURE;
                        }

                        Planet planet = Planet.GeneratePlanet(
                            galaxyID,
                            sector.sectorNumber,
                            rnd,
                            customType: selectedClass.classKey);
                        planet.planetClass = selectedClass;
                        Planet.SavePlanet(planet);
                        sector.planets.Add(planet);
                    }
                    else if (debugCommand == "addcitadellevel")
                    {
                        Planet planet = sector.GetPlanet(ship.currentPlanetID);
                        if (planet != null)
                        {
                            if (planet.citadelLevel < 6)
                            {
                                planet.citadelLevel += 1;
                                Planet.SavePlanet(planet);
                            }
                        }
                    }
                    else if (debugCommand == "switchtolenny")
                    {
                        if (user.isAdmin)
                        {
                        }
                    }
                    else
                    {
                        return "0";
                    }

                    Player.SavePlayer(player);
                    Ship.SaveShip(ship);
                    Sector.SaveSector(sector);

                    return "1" + (extResult != "" ? ("_" + sector.adventureType) : "");
                }
            }

            return "0";
        }

        public GalaxyLog AddSystemLogEntry(long galaxyID, long playerID, String message)
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                GalaxyLog glog = new GalaxyLog();
                glog.galaxyID = galaxyID;
                glog.galaxyName = galaxyOps.GetGalaxy(galaxyID).galaxyName;
                glog.playerID = playerID;
                glog.logDate = DateTime.Now;
                glog.systemMessage = true;
                glog.message = message;

                GalaxyLog.SaveGalaxyLog(glog);

                GetGalaxyCache(galaxyID).logEntries.Insert(0, glog);
                GetGalaxyCache(galaxyID).TrimLog();

                return glog;
            }

            return null;
        }

        public GalaxyLog AddGalaxyLogEntry(long galaxyID, long playerID, bool personal, String message, bool showAtLogin = false)
        {
            if (!string.IsNullOrWhiteSpace(message))
            {
                GalaxyLog glog = new GalaxyLog();
                glog.galaxyID = galaxyID;          
                glog.galaxyName = galaxyOps.GetGalaxy(galaxyID).galaxyName;
                glog.playerID = playerID;
                glog.logDate = DateTime.Now;
                glog.systemMessage = false;
                glog.personalMessage = personal;
                glog.showAtLogin = showAtLogin;
                glog.messageViewed = false;
                glog.message = message;                

                GalaxyLog.SaveGalaxyLog(glog);

                GetGalaxyCache(galaxyID).logEntries.Insert(0, glog);
                GetGalaxyCache(galaxyID).TrimLog();

                return glog;
            }

            return null;
        }

        public String GetGalaxyLogMessages(long galaxyID, long lastMessageSeen, long playerID)
        {
            List<GalaxyLog> logs = new List<GalaxyLog>();
            DateTime yesterday = DateTime.Now.AddDays(-1.0);

            // The anonymous home-page feed must reflect the database on every
            // refresh. It has no galaxy cache or player context to use as an
            // authoritative incremental source.
            if (galaxyID == 0 && playerID == 0)
            {
                logs = galaxyOps.GetGalaxyLogsFromDatabase(0, yesterday, 0, false)
                    .Where(log => !log.systemMessage && log.galaxyLogID > lastMessageSeen)
                    .ToList();
            }
            else
            {
                foreach (GalaxyCache gc in galaxyCaches.Values)
                {
                    if (gc.galaxyID == galaxyID || galaxyID == 0)
                    {
                        if (gc.logEntries.Count == 0)
                        {
                            gc.logEntries = galaxyOps.GetGalaxyLogsFromDatabase(galaxyID, yesterday, playerID, false);
                        }

                        foreach (GalaxyLog log in gc.logEntries)
                        {
                            if (!log.systemMessage && log.galaxyLogID > lastMessageSeen)
                            {
                                if (!log.personalMessage || (log.personalMessage && log.playerID == playerID))
                                {
                                    logs.Add(log);
                                }
                            }
                        }
                    }
                }
            }

            logs = logs
                .OrderBy(log => log.logDate)
                .ThenBy(log => log.galaxyLogID)
                .ToList();

            if (logs.Count > 50)
            {
                if (lastMessageSeen == 0)
                {
                    // An initial feed needs the newest events. Incremental
                    // callers keep the first 50 unseen rows below so they do
                    // not skip a burst of activity between polls.
                    logs = logs.Skip(logs.Count - 50).ToList();
                }
                else
                {
                    logs.RemoveRange(50, logs.Count - 50);
                }
            }

            List<GalaxyLog> newLogs = new List<GalaxyLog>();

            foreach (GalaxyLog log in logs)
            {
                GalaxyLog logNew = (GalaxyLog)log.Clone();
                logNew.PrepareForSerialization();
                newLogs.Add(logNew);
            }

            return JsonConvert.SerializeObject(newLogs);
        }

        public String GetErrorLog(DateTime startDate, DateTime endDate, SectorumUser user)
        {
            if (user != null)
            {
                DataTable dt = db.ExecuteStoredProcedure("GetErrorLog", new Dictionary<string, dynamic> {
                    { "@StartDate", startDate },
                    { "@EndDate", endDate }
                });

                return JsonConvert.SerializeObject(dt);
            }

            return "0";
        }

        public String GetStaticWebsiteStats(bool forceClear = false)
        {
            if (forceClear)
            {
                websiteStats = "";
            }

            if (websiteStats == "")
            {
                DataTable dt = db.ExecuteStoredProcedure("GetStaticWebsiteStats", new Dictionary<string, dynamic> { });

                if (dt.Rows.Count > 0)
                {
                    DataRow row = dt.Rows[0];

                    String str = "";

                    str += (int)row["GalaxyCount"] + ",";
                    str += (int)row["SectorCount"] + ",";
                    str += (int)row["TerranPlanetCount"] + ",";
                    str += (int)row["AlienPlanetCount"] + ",";
                    str += (int)row["PortCount"] + ",";
                    str += (int)row["ShipCount"] + ",";
                    str += (int)row["PlayerCount"];

                    websiteStats = str;
                }
                else
                {
                    websiteStats = "NOT AVAILABLE";
                }
            }

            return websiteStats;
        }

        public String RunSQL(String sql, SectorumUser user)
        {
            if (user != null && user.isAdmin && (user.loginID == "mike" || user.loginID == "chuck"))
            {
                if (sql != null && sql.Length > 0)
                {
                    if (sql.ToLower().StartsWith("select"))
                    {
                        try
                        {
                            DataTable dt = db.ExecuteSQL(sql);

                            return JsonConvert.SerializeObject(dt);
                        }
                        catch (Exception ex)
                        {
                            LogError(0, user.userID, 0, "RUNSQL", sql, ex.Message, ex.StackTrace);

                            return "0";
                        }
                    }
                    else
                    {
                        try
                        {
                            db.ExecuteSQL(sql);

                            return "1";
                        }
                        catch (Exception ex)
                        {
                            LogError(0, user.userID, 0, "RUNSQL", sql, ex.Message, ex.StackTrace);

                            return "0";
                        }                        
                    }
                }
            }

            return "0";
        }

        #endregion

    }
}
