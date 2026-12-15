using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using Sectorum.Database;
using Sectorum;
using System.Data;
using System.Data.SqlClient;

using Sectorum.Models;
using System.Diagnostics;
using WebGrease.Activities;
using System.Numerics;

namespace Sectorum.Services
{
    public class SectorumService
    {
        protected SectorumApp app;
        protected DatabaseHelper db;

        public SectorumService()
        {
            app = SectorumApp.Instance;
            db = new DatabaseHelper();
        }

        public void LoadBaseData(Entity entity, DataRow row)
        {
            if (row.Table.Columns.Contains("CreatedDate"))
            {
                entity.createdDate = (DateTime)row["CreatedDate"];
            }

            if (row.Table.Columns.Contains("UpdatedDate"))
            {
                entity.updatedDate = (DateTime)row["UpdatedDate"];
            }

            if (row.Table.Columns.Contains("Active"))
            {
                entity.active = (bool)row["Active"];
            }
        }

        public void LogError(long galaxyID, long userID, long playerID, String url, String args, String errorMessage, String stackTrace)
        {
            db.ExecuteStoredProcedure("LogError", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@UserID", userID },
                { "@PlayerID", playerID },
                { "@Url", url ?? "" },
                { "@Args", args ?? "" },
                { "@ErrorMessage", errorMessage ?? "" },
                { "@StackTrace", stackTrace ?? "" },
            });
        }

        protected void RunPostCommitSafely(long galaxyID, long userID, long playerID, string operation, Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                try
                {
                    LogError(galaxyID, userID, playerID, operation, "post-commit", ex.Message, ex.StackTrace);
                }
                catch
                {
                    // The economic transaction is already committed. Reporting failure here
                    // must never turn a successful mutation into a failed client response.
                }
            }
        }

        protected void LockEconomicRows(
            SqlConnection connection,
            SqlTransaction transaction,
            long galaxyID,
            long portID,
            long shipID,
            long playerID,
            params int[] sectorNumbers)
        {
            LockEconomicRowsForPlayers(
                connection,
                transaction,
                galaxyID,
                portID,
                shipID,
                new[] { playerID },
                sectorNumbers);
        }

        protected void LockEconomicRowsForPlayers(
            SqlConnection connection,
            SqlTransaction transaction,
            long galaxyID,
            long portID,
            long shipID,
            IEnumerable<long> playerIDs,
            params int[] sectorNumbers)
        {
            foreach (long playerID in (playerIDs ?? Enumerable.Empty<long>()).Where(value => value > 0).Distinct().OrderBy(value => value))
            {
                db.ExecuteSQL(connection, transaction, @"
SELECT PlayerID FROM Player WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;", new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@PlayerID", playerID }
                });
            }

            if (shipID > 0)
            {
                db.ExecuteSQL(connection, transaction, @"
SELECT ShipID FROM Ship WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID;", new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@ShipID", shipID }
                });
            }

            if (portID > 0)
            {
                db.ExecuteSQL(connection, transaction, @"
SELECT PortID FROM Port WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PortID = @PortID;", new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@PortID", portID }
                });
            }

            foreach (int sectorNumber in (sectorNumbers ?? new int[0]).Distinct().OrderBy(value => value))
            {
                db.ExecuteSQL(connection, transaction, @"
SELECT SectorNumber FROM Sector WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber;", new Dictionary<string, object>
                {
                    { "@GalaxyID", galaxyID },
                    { "@SectorNumber", sectorNumber }
                });
            }
        }

        protected Ship LoadLockedShip(SqlConnection connection, SqlTransaction transaction, long galaxyID, long shipID)
        {
            DataTable shipRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Ship WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND ShipID = @ShipID;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@ShipID", shipID }
            });
            if (shipRows.Rows.Count == 0)
            {
                return null;
            }

            Ship ship = Ship.LoadShip(shipRows.Rows[0]);
            ship.EnsureValidShipClass();
            DataTable inventoryRows = db.ExecuteStoredProcedure(connection, transaction, "GetInventoryForShip", new Dictionary<string, dynamic>
            {
                { "@ShipID", ship.shipID }
            });
            foreach (DataRow row in inventoryRows.Rows)
            {
                ship.inventory.Add(Inventory.LoadInventory(row));
            }
            return ship;
        }

        protected Corporation LoadLockedCorporation(SqlConnection connection, SqlTransaction transaction, long galaxyID, long corporationID)
        {
            if (corporationID <= 0)
            {
                return null;
            }

            DataTable corporationRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Corporation WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND CorporationID = @CorporationID;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@CorporationID", corporationID }
            });
            return corporationRows.Rows.Count == 0 ? null : Corporation.LoadCorporation(corporationRows.Rows[0]);
        }

        protected Player LoadLockedPlayer(SqlConnection connection, SqlTransaction transaction, long galaxyID, long playerID)
        {
            DataTable playerRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Player WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlayerID = @PlayerID;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@PlayerID", playerID }
            });
            return playerRows.Rows.Count == 0 ? null : Player.LoadPlayer(playerRows.Rows[0]);
        }

        protected Port LoadLockedPort(SqlConnection connection, SqlTransaction transaction, long galaxyID, long portID)
        {
            DataTable portRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Port WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PortID = @PortID;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@PortID", portID }
            });
            return portRows.Rows.Count == 0 ? null : Port.LoadPort(portRows.Rows[0]);
        }

        protected Planet LoadLockedPlanet(SqlConnection connection, SqlTransaction transaction, long galaxyID, long planetID)
        {
            DataTable planetRows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Planet WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND PlanetID = @PlanetID;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@PlanetID", planetID }
            });
            if (planetRows.Rows.Count == 0)
            {
                return null;
            }

            Planet planet = Planet.LoadPlanet(planetRows.Rows[0]);
            GalaxyCache galaxyCache = app.galaxyManager.GetGalaxyCache(galaxyID);
            if (galaxyCache != null && galaxyCache.planetClasses.ContainsKey(planet.planetClassKey))
            {
                planet.planetClass = galaxyCache.planetClasses[planet.planetClassKey];
            }

            DataTable inventoryRows = db.ExecuteStoredProcedure(connection, transaction, "GetInventoryForPlanet", new Dictionary<string, dynamic>
            {
                { "@PlanetID", planet.planetID }
            });
            foreach (DataRow row in inventoryRows.Rows)
            {
                planet.inventory.Add(Inventory.LoadInventory(row));
            }
            return planet;
        }

        protected Sector LoadLockedSector(SqlConnection connection, SqlTransaction transaction, long galaxyID, int sectorNumber)
        {
            DataTable rows = db.ExecuteSQL(connection, transaction, @"
SELECT * FROM Sector WITH (UPDLOCK, ROWLOCK, HOLDLOCK)
WHERE GalaxyID = @GalaxyID AND SectorNumber = @SectorNumber;", new Dictionary<string, object>
            {
                { "@GalaxyID", galaxyID },
                { "@SectorNumber", sectorNumber }
            });
            return rows.Rows.Count == 0 ? null : Sector.LoadSector(rows.Rows[0]);
        }
    }
}
