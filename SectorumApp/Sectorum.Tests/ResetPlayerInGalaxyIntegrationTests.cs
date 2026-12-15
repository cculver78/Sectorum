using System;
using System.Data;
using System.Data.SqlClient;
using NUnit.Framework;

namespace Sectorum.Tests
{
    [TestFixture]
    [Category("Integration")]
    public class ResetPlayerInGalaxyIntegrationTests
    {
        [Test]
        [Explicit("Requires SECTORUM_SQLSERVER_TEST_CONNECTION and both ResetPlayerInGalaxy and JoinGalaxy procedures.")]
        public void ResetIsAtomicGalaxyScopedAndAllowsAStandardFreshRejoin()
        {
            string connectionString = Environment.GetEnvironmentVariable("SECTORUM_SQLSERVER_TEST_CONNECTION");
            if (String.IsNullOrWhiteSpace(connectionString))
            {
                Assert.Ignore("Set SECTORUM_SQLSERVER_TEST_CONNECTION to run the SQL Server reset integration fixture.");
            }

            long salt = DateTime.UtcNow.Ticks % 100000000;
            long galaxyID = -910000000 - salt;
            long otherGalaxyID = -1010000000 - salt;
            long userID = -1200000000 - salt;
            long towingUserID = userID - 1;
            long corporateHullUserID = userID - 2;
            string suffix = Guid.NewGuid().ToString("N");
            string playerName = "Reset-" + suffix;
            string shipName = "Reset ship " + suffix;
            string triggerName = "TR_ResetRollback_" + suffix;

            long playerID = 0;
            long oldShipID = 0;
            long otherGalaxyPlayerID = 0;
            long otherGalaxyShipID = 0;
            long towingPlayerID = 0;
            long towingShipID = 0;
            long corporateHullPlayerID = 0;
            long corporateHullShipID = 0;
            long corporationID = 0;
            long personalPlanetID = 0;
            long corporatePlanetID = 0;

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                connection.Open();
                try
                {
                    AddGalaxyProperties(connection, galaxyID);
                    AddGalaxyProperties(connection, otherGalaxyID);

                    playerID = JoinGalaxy(connection, userID, galaxyID, playerName, shipName);
                    oldShipID = GetCurrentShipID(connection, galaxyID, playerID);
                    otherGalaxyPlayerID = JoinGalaxy(connection, userID, otherGalaxyID, playerName + "-Other", shipName + "-Other");
                    otherGalaxyShipID = GetCurrentShipID(connection, otherGalaxyID, otherGalaxyPlayerID);
                    towingPlayerID = JoinGalaxy(connection, towingUserID, galaxyID, playerName + "-Tow", shipName + "-Tow");
                    towingShipID = GetCurrentShipID(connection, galaxyID, towingPlayerID);
                    corporateHullPlayerID = JoinGalaxy(connection, corporateHullUserID, galaxyID, playerName + "-Corp", shipName + "-Corp");
                    corporateHullShipID = GetCurrentShipID(connection, galaxyID, corporateHullPlayerID);

                    corporationID = ExecuteScalarLong(connection, @"
INSERT INTO dbo.Corporation (GalaxyID, OwningPlayerID, CorporationName, Invites)
VALUES (@GalaxyID, 0, @CorporationName, '');
SELECT CONVERT(BIGINT, SCOPE_IDENTITY());", new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@CorporationName", "Reset Corp " + suffix));

                    ExecuteNonQuery(connection, @"
UPDATE dbo.Ship SET OwningPlayerID=@PlayerID, OwningCorporationID=@CorporationID WHERE ShipID=@ShipID;
UPDATE dbo.Ship SET TowingShipID=@TargetShipID, BeingTowedByShipID=@TargetShipID,
    TrackerAttached=1, TrackerOwningPlayerID=@PlayerID, TrackerOwningCorporationID=0 WHERE ShipID=@TowingShipID;",
                        new SqlParameter("@PlayerID", playerID), new SqlParameter("@CorporationID", corporationID),
                        new SqlParameter("@ShipID", corporateHullShipID), new SqlParameter("@TargetShipID", oldShipID),
                        new SqlParameter("@TowingShipID", towingShipID));

                    personalPlanetID = InsertPlanet(connection, galaxyID, playerID, 0, "Reset Personal " + suffix);
                    corporatePlanetID = InsertPlanet(connection, galaxyID, playerID, corporationID, "Reset Corporate " + suffix);
                    InsertSectorItem(connection, galaxyID, playerID, 0, "fighters");
                    InsertSectorItem(connection, galaxyID, playerID, corporationID, "fighters");
                    InsertPlayerState(connection, galaxyID, playerID, oldShipID);

                    ExecuteNonQuery(connection, "UPDATE dbo.Player SET CorporationID=@CorporationID WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@CorporationID", corporationID), new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID));
                    Assert.That(ResetPlayer(connection, galaxyID, playerID, userID), Is.EqualTo("PLAYER_IN_CORPORATION"));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Player WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(1));
                    ExecuteNonQuery(connection, "UPDATE dbo.Player SET CorporationID=0 WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID));

                    CreateRollbackTrigger(connection, triggerName, userID);
                    Assert.Throws<SqlException>(() => ResetPlayer(connection, galaxyID, playerID, userID));
                    DropTrigger(connection, triggerName);
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Player WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(1), "A failing delete trigger must roll back the entire reset.");
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Inventory WHERE GalaxyID=@GalaxyID AND ShipID=@ShipID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@ShipID", oldShipID)), Is.EqualTo(1));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Planet WHERE GalaxyID=@GalaxyID AND PlanetID=@PlanetID AND OwningPlayerID=@PlayerID AND Fuel=100;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlanetID", personalPlanetID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(1));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.SectorItem WHERE GalaxyID=@GalaxyID AND OwningPlayerID=@PlayerID AND OwningCorporationID=0;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(1));

                    Assert.That(ResetPlayer(connection, galaxyID, playerID, userID), Is.EqualTo("1"));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Player WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(0));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Ship WHERE GalaxyID=@GalaxyID AND OwningPlayerID=@PlayerID AND OwningCorporationID=0;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(0));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Inventory WHERE GalaxyID=@GalaxyID AND ShipID=@ShipID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@ShipID", oldShipID)), Is.EqualTo(0));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.SectorItem WHERE GalaxyID=@GalaxyID AND OwningPlayerID=@PlayerID AND OwningCorporationID=0;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(0));

                    Assert.That(ExecuteScalarLong(connection, @"
SELECT COUNT_BIG(*) FROM dbo.Planet WHERE GalaxyID=@GalaxyID AND PlanetID=@PlanetID AND OwningPlayerID=0
    AND OwningCorporationID=0 AND ColonistsOnFuel=0 AND Fuel=0 AND Fighters=0 AND CitadelLevel=0
    AND PlanetaryShields=0 AND Treasury=0 AND CitadelPassword='';",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlanetID", personalPlanetID)), Is.EqualTo(1), "Personal planets remain but are neutral and cleared.");
                    Assert.That(ExecuteScalarLong(connection, @"
SELECT COUNT_BIG(*) FROM dbo.Planet WHERE GalaxyID=@GalaxyID AND PlanetID=@PlanetID AND OwningPlayerID=0
    AND OwningCorporationID=@CorporationID AND ColonistsOnFuel=10 AND Fuel=100 AND Fighters=400 AND CitadelLevel=3
    AND RedMatterDeviceDeployedBy=0 AND RedMatterDeviceExplodes='2099-01-01';",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlanetID", corporatePlanetID), new SqlParameter("@CorporationID", corporationID)), Is.EqualTo(1), "Corporate planet progress survives while its stale captain reference is cleared.");
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.SectorItem WHERE GalaxyID=@GalaxyID AND OwningCorporationID=@CorporationID AND OwningPlayerID=0;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@CorporationID", corporationID)), Is.EqualTo(1));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Ship WHERE GalaxyID=@GalaxyID AND ShipID=@ShipID AND OwningPlayerID=0 AND OwningCorporationID=@CorporationID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@ShipID", corporateHullShipID), new SqlParameter("@CorporationID", corporationID)), Is.EqualTo(1));
                    Assert.That(ExecuteScalarLong(connection, @"
SELECT COUNT_BIG(*) FROM dbo.Ship WHERE GalaxyID=@GalaxyID AND ShipID=@ShipID AND TowingShipID=0
    AND BeingTowedByShipID=0 AND TrackerAttached=0 AND TrackerOwningPlayerID=0;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@ShipID", towingShipID)), Is.EqualTo(1), "Surviving ship relationships cannot point to the deleted character or hull.");

                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Quest WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(0));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.MapNotes WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(0));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.VisitedSectorData WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(0));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.PlayerAlienDebt WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID)), Is.EqualTo(0));

                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Player WHERE GalaxyID=@GalaxyID AND UserID=@UserID;",
                        new SqlParameter("@GalaxyID", otherGalaxyID), new SqlParameter("@UserID", userID)), Is.EqualTo(1), "The same account's character in another galaxy remains.");
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Ship WHERE GalaxyID=@GalaxyID AND ShipID=@ShipID;",
                        new SqlParameter("@GalaxyID", otherGalaxyID), new SqlParameter("@ShipID", otherGalaxyShipID)), Is.EqualTo(1));

                    long freshPlayerID = JoinGalaxy(connection, userID, galaxyID, playerName, shipName);
                    Assert.That(freshPlayerID, Is.Not.EqualTo(playerID));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Player WHERE GalaxyID=@GalaxyID AND UserID=@UserID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@UserID", userID)), Is.EqualTo(1));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Ship WHERE GalaxyID=@GalaxyID AND OwningPlayerID=@PlayerID AND OwningCorporationID=0;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", freshPlayerID)), Is.EqualTo(1));
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Ship WHERE GalaxyID=@GalaxyID AND ShipID=(SELECT CurrentShipID FROM dbo.Player WHERE PlayerID=@PlayerID) AND Credits=8000;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", freshPlayerID)), Is.EqualTo(1), "The ordinary JoinGalaxy path creates its configured starter ship.");

                    long repeatedPlayerID = JoinGalaxy(connection, userID, galaxyID, playerName, shipName);
                    Assert.That(repeatedPlayerID, Is.EqualTo(freshPlayerID), "An ordinary retry returns the existing character without creating a duplicate.");
                    Assert.That(ExecuteScalarLong(connection, "SELECT COUNT_BIG(*) FROM dbo.Player WHERE GalaxyID=@GalaxyID AND UserID=@UserID;",
                        new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@UserID", userID)), Is.EqualTo(1), "A repeat JoinGalaxy request must not create a duplicate character.");
                }
                finally
                {
                    DropTrigger(connection, triggerName);
                    Cleanup(connection, galaxyID, otherGalaxyID, userID, towingUserID, corporateHullUserID, corporationID);
                }
            }
        }

        private static void AddGalaxyProperties(SqlConnection connection, long galaxyID)
        {
            ExecuteNonQuery(connection, @"
INSERT INTO dbo.GalaxyProperties (GalaxyID, PropName, PropValue) VALUES
(@GalaxyID,'turnsPerDay','100'),(@GalaxyID,'playerStartingCredits','8000'),
(@GalaxyID,'playerStartingHolds','20'),(@GalaxyID,'playerStartingFighters','25');",
                new SqlParameter("@GalaxyID", galaxyID));
        }

        private static long JoinGalaxy(SqlConnection connection, long userID, long galaxyID, string playerName, string shipName)
        {
            using (SqlCommand command = new SqlCommand("dbo.JoinGalaxy", connection))
            {
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddWithValue("@UserID", userID);
                command.Parameters.AddWithValue("@GalaxyID", galaxyID);
                command.Parameters.AddWithValue("@StartPlayerName", playerName);
                command.Parameters.AddWithValue("@StartShipName", shipName);
                command.Parameters.AddWithValue("@OverrideUserRestriction", false);
                command.Parameters.AddWithValue("@CreateShip", true);
                SqlParameter playerID = command.Parameters.Add("@PlayerID", SqlDbType.BigInt);
                playerID.Direction = ParameterDirection.Output;
                command.ExecuteNonQuery();
                return Convert.ToInt64(playerID.Value);
            }
        }

        private static long GetCurrentShipID(SqlConnection connection, long galaxyID, long playerID)
        {
            return ExecuteScalarLong(connection, "SELECT CurrentShipID FROM dbo.Player WHERE GalaxyID=@GalaxyID AND PlayerID=@PlayerID;",
                new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID));
        }

        private static long InsertPlanet(SqlConnection connection, long galaxyID, long playerID, long corporationID, string name)
        {
            return ExecuteScalarLong(connection, @"
INSERT INTO dbo.Planet (
 GalaxyID,SectorNumber,PlanetName,PlanetClassKey,OwningPlayerID,LastOfficialOwningPlayerID,OwningCorporationID,
 ColonistsOnFuel,ColonistsOnOrganics,ColonistsOnEquipment,UnassignedColonists,Fuel,Organics,Equipment,Fighters,
 CitadelLevel,CitadelPassword,PlanetaryShields,Treasury,CitadelUpgrading,CitadelUpgradeDaysRemaining,
 CombatComputerPct,IonCannonSectorPct,IonCannonGroundPct,TractorBeamEnabled,FighterProductionEnabled,
 RedMatterDeviceExplodes,RedMatterDeviceDeployedBy,FuelTradePct,OrganicsTradePct,EquipmentTradePct,
 FuelBuyWeight,OrganicsBuyWeight,EquipmentBuyWeight,ImportAllocationIsPercentage,TradeAgreementActive,
 TradeAgreementLastRun,IsHomeworld,AlienClassKey,MedicalBonus,MedicalBonusSuspended,ProductionBonus,NPC,CitadelRushedToday)
VALUES (@GalaxyID,1,@PlanetName,'M',@PlayerID,@PlayerID,@CorporationID,10,20,30,40,100,200,300,400,
 3,'secret',50,600,1,4,25,15,10,1,1,'2099-01-01',@PlayerID,20,30,50,1,2,3,1,1,1,0,'',1,0,1,0,1);
SELECT CONVERT(BIGINT,SCOPE_IDENTITY());",
                new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlanetName", name),
                new SqlParameter("@PlayerID", playerID), new SqlParameter("@CorporationID", corporationID));
        }

        private static void InsertSectorItem(SqlConnection connection, long galaxyID, long playerID, long corporationID, string itemKey)
        {
            ExecuteNonQuery(connection, @"
INSERT INTO dbo.SectorItem (GalaxyID,SectorNumber,ItemKey,OwningPlayerID,OwningCorporationID,ItemCount,DamagedCount,ItemData,OwningPlayerName,OwningCorporationName,DeployDate)
VALUES (@GalaxyID,1,@ItemKey,@PlayerID,@CorporationID,10,0,'','Reset test owner','Reset test corporation',GETDATE());",
                new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@ItemKey", itemKey),
                new SqlParameter("@PlayerID", playerID), new SqlParameter("@CorporationID", corporationID));
        }

        private static void InsertPlayerState(SqlConnection connection, long galaxyID, long playerID, long shipID)
        {
            ExecuteNonQuery(connection, @"
INSERT INTO dbo.Inventory (GalaxyID,ShipID,PlanetID,PortID,OwningPlayerID,ItemKey,ItemDetails,Count,DamagedCount)
VALUES (@GalaxyID,@ShipID,0,0,@PlayerID,'artifactIntegration','',1,0);
INSERT INTO dbo.VisitedSectorData (GalaxyID,PlayerID,SectorNumber,VisitedSectorData) VALUES (@GalaxyID,@PlayerID,1,'seen');
INSERT INTO dbo.MapNotes (GalaxyID,PlayerID,SectorNumber,GoodSector,BadSector,WarningSector,Notes) VALUES (@GalaxyID,@PlayerID,1,1,0,0,'reset test');
INSERT INTO dbo.PlayerAlienDebt (GalaxyID,PlayerID,AlienClassKey,Debt) VALUES (@GalaxyID,@PlayerID,'integration',4);
INSERT INTO dbo.PvePlayerStats (PlayerID,GalaxyID,PirateKills,AlienKills,ObjectivesCleared) VALUES (@PlayerID,@GalaxyID,1,2,3);
INSERT INTO dbo.Quest (GalaxyID,PlayerID,QuestKey,QuestName,QuestImage,QuestType,CreateDate,Active,Accepted,Completed,XP,Alignment,Description,InProgressDescription,CompletedDescription,Reward,DifficultyLevel,StartLocation,EndLocation,RequiredLevel,QuestData)
VALUES (@GalaxyID,@PlayerID,'integration','Reset Integration Quest','',0,GETDATE(),1,1,0,10,0,'','','','',0,'','',1,'');
INSERT INTO dbo.EconomicRequestLedger (GalaxyID,PlayerID,RequestID,CommandName,PayloadHash,Status,StartedAt)
VALUES (@GalaxyID,@PlayerID,'reset-integration','TEST','hash','IN_PROGRESS',GETDATE());
INSERT INTO dbo.ShipOwnershipApproval (GalaxyID,ShipID,CorporationID,RequestingPlayerID,RequestedClaimAsCorporate,RequestedCorporationID,Status,ExpiresAt)
VALUES (@GalaxyID,@ShipID,0,@PlayerID,0,0,'PENDING',DATEADD(day,1,GETDATE()));",
                new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@PlayerID", playerID), new SqlParameter("@ShipID", shipID));
        }

        private static string ResetPlayer(SqlConnection connection, long galaxyID, long playerID, long userID)
        {
            using (SqlCommand command = new SqlCommand("dbo.ResetPlayerInGalaxy", connection))
            {
                command.CommandType = CommandType.StoredProcedure;
                command.Parameters.AddWithValue("@GalaxyID", galaxyID);
                command.Parameters.AddWithValue("@PlayerID", playerID);
                command.Parameters.AddWithValue("@UserID", userID);
                return Convert.ToString(command.ExecuteScalar());
            }
        }

        private static void CreateRollbackTrigger(SqlConnection connection, string triggerName, long userID)
        {
            string sql = "CREATE TRIGGER dbo.[" + triggerName + "] ON dbo.Player AFTER DELETE AS BEGIN SET NOCOUNT ON; IF EXISTS (SELECT 1 FROM deleted WHERE UserID = "
                + userID.ToString(System.Globalization.CultureInfo.InvariantCulture)
                + ") THROW 51000, 'Simulated reset failure for atomicity test.', 1; END;";
            ExecuteNonQuery(connection, sql);
        }

        private static void DropTrigger(SqlConnection connection, string triggerName)
        {
            if (connection.State != ConnectionState.Open) return;
            ExecuteNonQuery(connection, "IF OBJECT_ID(N'dbo.[" + triggerName + "]', N'TR') IS NOT NULL DROP TRIGGER dbo.[" + triggerName + "];" );
        }

        private static void Cleanup(SqlConnection connection, long galaxyID, long otherGalaxyID, long userID, long towingUserID, long corporateHullUserID, long corporationID)
        {
            if (connection.State != ConnectionState.Open) return;
            ExecuteNonQuery(connection, @"
DELETE FROM dbo.ShipOwnershipApproval WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.ItemRecovery WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.Inventory WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.PlayerAlienDebt WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.VisitedSectorData WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.MapNotes WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.Quest WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.PvePlayerStats WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.EconomicRequestLedger WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.SectorItem WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.Planet WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.Ship WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);
DELETE FROM dbo.Corporation WHERE CorporationID=@CorporationID AND @CorporationID>0;
DELETE FROM dbo.Player WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID) AND UserID IN (@UserID,@TowingUserID,@CorporateHullUserID);
DELETE FROM dbo.GalaxyProperties WHERE GalaxyID IN (@GalaxyID,@OtherGalaxyID);",
                new SqlParameter("@GalaxyID", galaxyID), new SqlParameter("@OtherGalaxyID", otherGalaxyID),
                new SqlParameter("@UserID", userID), new SqlParameter("@TowingUserID", towingUserID),
                new SqlParameter("@CorporateHullUserID", corporateHullUserID), new SqlParameter("@CorporationID", corporationID));
        }

        private static void ExecuteNonQuery(SqlConnection connection, string sql, params SqlParameter[] parameters)
        {
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddRange(parameters);
                command.ExecuteNonQuery();
            }
        }

        private static long ExecuteScalarLong(SqlConnection connection, string sql, params SqlParameter[] parameters)
        {
            using (SqlCommand command = new SqlCommand(sql, connection))
            {
                command.Parameters.AddRange(parameters);
                return Convert.ToInt64(command.ExecuteScalar());
            }
        }
    }
}
