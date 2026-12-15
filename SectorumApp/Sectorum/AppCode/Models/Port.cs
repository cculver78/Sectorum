using Microsoft.Ajax.Utilities;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Runtime.ExceptionServices;
using System.Runtime.Remoting.Messaging;
using System.Web;
using System.Web.UI.WebControls;
using Sectorum.Services;
using Sectorum.Util;
using System.Numerics;

namespace Sectorum.Models
{
    public class Port : Entity, ICloneable
    {
        public long portID = 0;
        public long galaxyID = 0;
        public int sectorNumber = 0;
        public String portName = "";
        public int portType = 0;
        public String portClassification = "";
        public long owningPlayerID = 0;
        public int fuelMarketType = 0;
        public int organicsMarketType = 0;
        public int equipmentMarketType = 0;
        public int holdsMarketType = 0;
        public int fightersMarketType = 0;
        public int shieldsMarketType = 0;
        public int fuelOnPort = 0;
        public int organicsOnPort = 0;
        public int equipmentOnPort = 0;
        public long creditsOnPort = 0;
        public long robbableCredits = 0;
        public long ownerProfitCredits = 0;
        public DateTime lastEconomyExturnAt = new DateTime(2000, 1, 1);

        public int fuelPriceVariance = 0;
        public int organicsPriceVariance = 0;
        public int equipmentPriceVariance = 0;

        public int fuelMaxHolds = 0;
        public int organicsMaxHolds = 0;
        public int equipmentMaxHolds = 0;
        public double  productivityPct = 0;

        public long currentShipID = 0;
        public long lastShipID = 0;
        public long lastPlayerToSteal = 0;
        public double pendingUpgrades = 0.0;
        public double pendingFuelUpgrades = 0.0;
        public double pendingOrganicsUpgrades = 0.0;
        public double pendingEquipmentUpgrades = 0.0;
        public double portBuildDaysRemaining = 0.0;
        public int portSecurityLevel = 0;
        public int portDefenseLevel = 0;
        public String mercs = ""; // this will contain the mercs that are available for hire at this port (currently only stardock); it will also contain data on who has hired who for the day (so we can limit the number of hires a ship can have per day)
        

        // pulled in from some queries / also some temporary variables
        public String owningPlayerName = "";
        public int fuelPrice = 0;
        public int organicsPrice = 0;
        public int equipmentPrice = 0;
        public int fightersPrice = 0;
        public int shieldsPrice = 0;
        public int holdsPrice = 0;

        public int fuelBuyPrice = 0;
        public int fuelSellPrice = 0;
        public int organicsBuyPrice = 0;
        public int organicsSellPrice = 0;
        public int equipmentBuyPrice = 0;
        public int equipmentSellPrice = 0;

        // Server-calculated trade preview for the current player's ship.
        public int fuelPreviewQuantity = 0;
        public long fuelPreviewTotal = 0;
        public int organicsPreviewQuantity = 0;
        public long organicsPreviewTotal = 0;
        public int equipmentPreviewQuantity = 0;
        public long equipmentPreviewTotal = 0;

        public int numberOfShipsAtPort = 0;

        public List<Inventory> inventory = new List<Inventory>();

        public Port() : base()
        {
        }

        [JsonIgnore]
        private Galaxy galaxy => SectorumApp.Instance.galaxyManager.galaxyOps.GetGalaxy(galaxyID);

        // The market date and daily percentage variance are deterministic and
        // stable for the full UTC game day. Prices remain server-authoritative.
        public int DayVarianceAmount
        {
            get
            {
                return 0;
            }
        }

        // returns an offer for player to buy an amount of holds
        public int GetHoldsPrice()
        {
            int basePrice = galaxy.GetIntProperty("holdsBasePrice") + DayVarianceAmount;

            return basePrice;
        }

        //returns an offer for player to buy an amount of fighters
        public int GetFightersPrice()
        {
            int basePrice = galaxy.GetIntProperty("fightersBasePrice") + DayVarianceAmount;

            return basePrice;
        }

        //returns an offer for players to buy an amount of shields
        public int GetShieldsPrice()
        {
            int basePrice = galaxy.GetIntProperty("shieldsBasePrice") + DayVarianceAmount;

            return basePrice;

        }

        public int GetFuelPrice()
        {
            return PortEconomy.GetOneUnitPrice(galaxy, this, "fuel", fuelMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER);
        }

        public int GetOrganicsPrice()
        {
            return PortEconomy.GetOneUnitPrice(galaxy, this, "organics", organicsMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER);
        }

        public int GetEquipmentPrice()
        {
            return PortEconomy.GetOneUnitPrice(galaxy, this, "equipment", equipmentMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER);
        }

        public int GetPortGoodsMarketType(int goodsType)
        {
            return goodsType == 1 ? fuelMarketType : goodsType == 2 ? organicsMarketType : equipmentMarketType;
        }

        public int GetPortGoodsPrice(int goodsType)
        {
            return goodsType == 1 ? GetFuelPrice() : goodsType == 2 ? GetOrganicsPrice() : GetEquipmentPrice();
        }

        public long GetMarginalGoodsPrice(String goodsType, int quantity, bool sellsToPlayer)
        {
            return PortEconomy.GetMarginalTotal(galaxy, this, goodsType, quantity, sellsToPlayer);
        }

        public static Port LoadPort(DataRow row)
        {
            Port port = new Port();

            port.portID = (long)row["PortID"];
            port.galaxyID = (long)row["GalaxyID"];
            port.sectorNumber = (int)row["SectorNumber"];
            port.portName = (string)row["PortName"];
            port.portType = (int)row["PortType"];
            port.portClassification = ((string)row["PortClassification"]).Trim();
            port.owningPlayerID = (long)row["OwningPlayerID"];
            port.fuelMarketType = (int)row["FuelMarketType"];
            port.organicsMarketType = (int)row["OrganicsMarketType"];
            port.equipmentMarketType = (int)row["EquipmentMarketType"];
            port.holdsMarketType = (int)row["HoldsMarketType"];
            port.fightersMarketType = (int)row["FightersMarketType"];
            port.shieldsMarketType = (int)row["ShieldsMarketType"];
            port.creditsOnPort = (long)row["CreditsOnPort"];
            port.robbableCredits = row.Table.Columns.Contains("RobbableCredits") ? (long)row["RobbableCredits"] : Math.Max(0, port.creditsOnPort);
            port.ownerProfitCredits = row.Table.Columns.Contains("OwnerProfitCredits") ? (long)row["OwnerProfitCredits"] : 0;
            port.lastEconomyExturnAt = row.Table.Columns.Contains("LastEconomyExturnAt") && row["LastEconomyExturnAt"] != DBNull.Value
                ? (DateTime)row["LastEconomyExturnAt"]
                : new DateTime(2000, 1, 1);
            port.fuelOnPort = (int)row["FuelOnPort"];
            port.organicsOnPort = (int)row["OrganicsOnPort"];
            port.equipmentOnPort = (int)row["EquipmentOnPort"];
            port.fuelPriceVariance = (int)row["FuelPriceVariance"];
            port.organicsPriceVariance = (int)row["OrganicsPriceVariance"];
            port.equipmentPriceVariance = (int)row["EquipmentPriceVariance"];
            port.fuelMaxHolds = (int)row["FuelMaxHolds"];
            port.organicsMaxHolds = (int)row["OrganicsMaxHolds"];
            port.equipmentMaxHolds = (int)row["EquipmentMaxHolds"];
            port.productivityPct = (double)row["ProductivityPct"];
            port.currentShipID = (long)row["CurrentShipID"];
            port.lastShipID = (long)row["LastShipID"];
            port.lastPlayerToSteal = (long)row["LastPlayerToSteal"];
            port.pendingUpgrades = (double)row["PendingUpgrades"];
            port.pendingFuelUpgrades = row.Table.Columns.Contains("PendingFuelUpgrades") ? (double)row["PendingFuelUpgrades"] : 0.0;
            port.pendingOrganicsUpgrades = row.Table.Columns.Contains("PendingOrganicsUpgrades") ? (double)row["PendingOrganicsUpgrades"] : 0.0;
            port.pendingEquipmentUpgrades = row.Table.Columns.Contains("PendingEquipmentUpgrades") ? (double)row["PendingEquipmentUpgrades"] : 0.0;
            port.portBuildDaysRemaining = (double)row["PortBuildDaysRemaining"];
            port.portSecurityLevel = (int)row["PortSecurityLevel"];
            port.portDefenseLevel = (int)row["PortDefenseLevel"];
            port.mercs = (string)row["Mercs"];

            if (row.Table.Columns.Contains("OwningPlayerName"))
            {
                port.owningPlayerName = row["OwningPlayerName"] != DBNull.Value ? (string)row["OwningPlayerName"] : "";
            }

            return port;
        }

        /// <summary>
        /// Picks class index 1..8 with probability given by Constants.PORT_CLASSIFICATION_PERCENTAGES.
        /// </summary>
        private static int PickStandardPortClassByWeight(Random rnd)
        {
            double r = rnd.NextDouble();
            double acc = 0;
            for (int i = 1; i <= 8; i++)
            {
                acc += Constants.PORT_CLASSIFICATION_PERCENTAGES[i];
                if (r < acc)
                {
                    return i;
                }
            }

            return 8;
        }

        public static Port GeneratePort(long galaxyID, int sn, Random rnd, String customName = "", int customType = 0)
        {
            Port port = new Port();
            port.galaxyID = galaxyID;
            port.sectorNumber = sn;
            port.portName = customName.IsNullOrWhiteSpace() ? NameUtil.GetPlanetName(rnd) : customName;
            port.portType = customType > 0 ? customType : Constants.PORT_TYPE_STANDARD;

            if (port.portType == Constants.PORT_TYPE_STANDARD)
            {
                // One weighted draw (sums to 1.0) — the old shuffle + Bernoulli loop did not match
                // PORT_CLASSIFICATION_PERCENTAGES and favored whichever class appeared first in a random order.
                int c = PickStandardPortClassByWeight(rnd);
                port.portClassification = Constants.PORT_CLASSIFICATION_MAP[c];

                port.fuelMarketType = port.portClassification[0] == 'B' ? Constants.MARKET_TYPE_BUY_FROM_PLAYER : Constants.MARKET_TYPE_SELL_TO_PLAYER;
                port.fuelPriceVariance = port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 40 + rnd.Next(51) : -90 + rnd.Next(51);
                port.organicsMarketType = port.portClassification[1] == 'B' ? Constants.MARKET_TYPE_BUY_FROM_PLAYER : Constants.MARKET_TYPE_SELL_TO_PLAYER;
                port.organicsPriceVariance = port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 30 + rnd.Next(46) : -75 + rnd.Next(46);
                port.equipmentMarketType = port.portClassification[2] == 'B' ? Constants.MARKET_TYPE_BUY_FROM_PLAYER : Constants.MARKET_TYPE_SELL_TO_PLAYER;
                port.equipmentPriceVariance = port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 20 + rnd.Next(46) : -65 + rnd.Next(46);

                port.equipmentOnPort = (port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? rnd.Next(351) + 50 : rnd.Next(501) + 250) + rnd.Next(25);
                port.organicsOnPort = (port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? rnd.Next(351) + 50 : rnd.Next(501) + 250) + rnd.Next(25);
                port.fuelOnPort = (port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? rnd.Next(351) + 50 : rnd.Next(501) + 250) + rnd.Next(25);

                port.equipmentMaxHolds = port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? port.equipmentOnPort * 10 : port.equipmentOnPort * 10;
                port.organicsMaxHolds = port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? port.organicsOnPort * 10 : port.organicsOnPort * 10;
                port.fuelMaxHolds = port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? port.fuelOnPort * 10 : port.fuelOnPort * 10;

                int numberOfSellMarkets = 0;
                numberOfSellMarkets += port.fuelMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER ? 1 : 0;
                numberOfSellMarkets += port.organicsMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER ? 1 : 0;
                numberOfSellMarkets += port.equipmentMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER ? 1 : 0;

                int numberOfBuyMarkets = 0;
                numberOfBuyMarkets += port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 1 : 0;
                numberOfBuyMarkets += port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 1 : 0;
                numberOfBuyMarkets += port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER ? 1 : 0;

                numberOfSellMarkets = numberOfSellMarkets + 1;
                numberOfBuyMarkets = numberOfBuyMarkets + 1;

                port.creditsOnPort = (1000 * numberOfSellMarkets) + rnd.Next(1000 * numberOfSellMarkets);
                port.creditsOnPort += (2000 * numberOfBuyMarkets) + rnd.Next(2000 * numberOfBuyMarkets);

                port.productivityPct = rnd.Next(5) + 8;
            }
            else if (port.portType == Constants.PORT_TYPE_CLASS_0)
            {
                port.portClassification = "CLASS-0";
                port.productivityPct = 10;
            }
            else if (port.portType == Constants.PORT_TYPE_STARDOCK)
            {
                port.portClassification = "STARDOCK";
                port.productivityPct = 10;
            }
            else if (port.portType == Constants.PORT_TYPE_ARTIFACT_EXCHANGE)
            {
                port.portClassification = "ARTIFACT-EXCHANGE";
                port.productivityPct = 0;
            }
            else if (port.portType == Constants.PORT_TYPE_VOID_MARKET)
            {
                port.portClassification = "VOID-MARKET";
                port.productivityPct = 0;
                // It buys all goods (from players) and sells them back (inflated).
                port.fuelMarketType = Constants.MARKET_TYPE_BUY_FROM_PLAYER;
                port.organicsMarketType = Constants.MARKET_TYPE_BUY_FROM_PLAYER;
                port.equipmentMarketType = Constants.MARKET_TYPE_BUY_FROM_PLAYER;
                port.holdsMarketType = Constants.MARKET_TYPE_BUY_FROM_PLAYER;
                port.fightersMarketType = Constants.MARKET_TYPE_BUY_FROM_PLAYER;
                port.shieldsMarketType = Constants.MARKET_TYPE_BUY_FROM_PLAYER;

                port.fuelPriceVariance = 50; 
                port.organicsPriceVariance = 50;
                port.equipmentPriceVariance = 50;

                port.equipmentOnPort = 0;
                port.organicsOnPort = 0;
                port.fuelOnPort = 0;

                port.equipmentMaxHolds = 10000;
                port.organicsMaxHolds = 10000;
                port.fuelMaxHolds = 10000;

                port.creditsOnPort = 1000000;
            }

            return port;
        }

        public static void SavePort(Port port)
        {
            SavePort(port, null, null);
        }

        public static void SavePort(Port port, SqlConnection connection, SqlTransaction transaction)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@PortID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = port.portID,
            };

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "@GalaxyID", port.galaxyID },
                { "@SectorNumber", port.sectorNumber },
                { "@PortName", port.portName },
                { "@PortType", port.portType },
                { "@PortClassification", port.portClassification },
                { "@OwningPlayerID", port.owningPlayerID },
                { "@FuelMarketType", port.fuelMarketType },
                { "@OrganicsMarketType", port.organicsMarketType},
                { "@equipmentMarketType", port.equipmentMarketType},
                { "@HoldsMarketType", port.holdsMarketType },
                { "@FightersMarketType", port.fightersMarketType },
                { "@ShieldsMarketType", port.shieldsMarketType },
                { "@CreditsOnPort", port.creditsOnPort },
                { "@RobbableCredits", port.robbableCredits },
                { "@OwnerProfitCredits", port.ownerProfitCredits },
                { "@LastEconomyExturnAt", port.lastEconomyExturnAt },
                { "@FuelOnPort", port.fuelOnPort },
                { "@OrganicsOnPort", port.organicsOnPort },
                { "@EquipmentOnPort", port.equipmentOnPort },
                { "@FuelPriceVariance", port.fuelPriceVariance },
                { "@OrganicsPriceVariance", port.organicsPriceVariance },
                { "@EquipmentPriceVariance", port.equipmentPriceVariance },
                { "@FuelMaxHolds", port.fuelMaxHolds },
                { "@OrganicsMaxHolds", port.organicsMaxHolds },
                { "@EquipmentMaxHolds", port.equipmentMaxHolds },
                { "@ProductivityPct", port.productivityPct },
                { "@CurrentShipID", port.currentShipID },
                { "@LastShipID", port.lastShipID },
                { "@LastPlayerToSteal", port.lastPlayerToSteal },
                { "@PendingUpgrades", port.pendingUpgrades },
                { "@PendingFuelUpgrades", port.pendingFuelUpgrades },
                { "@PendingOrganicsUpgrades", port.pendingOrganicsUpgrades },
                { "@PendingEquipmentUpgrades", port.pendingEquipmentUpgrades },
                { "@PortBuildDaysRemaining", port.portBuildDaysRemaining },
                { "@PortSecurityLevel", port.portSecurityLevel },
                { "@PortDefenseLevel", port.portDefenseLevel },
                { "@Mercs", port.mercs },
            };

            List<SqlParameter> outputParameters = new List<SqlParameter>() { sp1 };

            if (connection == null)
            {
                db.ExecuteStoredProcedure("SavePort", parameters, outputParameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "SavePort", parameters, outputParameters);
            }

            if (port.portID == 0)
            {
                port.portID = (long)sp1.Value;
            }
        }

        public static void DeletePort(long galaxyID, long portID)
        {
            DataTable dt = db.ExecuteStoredProcedure("DeletePort", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@PortID", portID }
            });            
        }

        public int GetNumberOfShipsAtPort()
        {
            int shipCount = 0;

            DataTable dt = db.ExecuteStoredProcedure("GetNumberOfShipsAtPort", new Dictionary<String, dynamic>() {
                { "@GalaxyID", galaxyID },
                { "@SectorNumber", sectorNumber },
                { "@PortID", portID }
            });

            if (dt.Rows.Count > 0)
            {
                shipCount = (int)dt.Rows[0]["ShipCount"];
            }

            return shipCount;
        }

        public void DoExturn(Galaxy galaxy, double exturnPct)
        {
            DoPortProgress(galaxy, exturnPct);
            DoDirectionalEconomy(galaxy, exturnPct);
        }

        public void DoPortProgress(Galaxy galaxy, double exturnPct)
        {
            if (portBuildDaysRemaining > 0)
            {
                double prevBuildDays = portBuildDaysRemaining;
                portBuildDaysRemaining -= exturnPct;

                if (portBuildDaysRemaining < 0)
                {
                    portBuildDaysRemaining = 0;
                }
                Sectorum.Services.ExturnLogger.Log(galaxyID, $"Port '{portName}' (ID: {portID}) in Sector {sectorNumber} construction progressed from {prevBuildDays:F2} to {portBuildDaysRemaining:F2} days remaining.");
            }

            if (portBuildDaysRemaining > 0)
            {
                return;
            }

            if (pendingUpgrades > 0)
            {
                double pctToUpgrade = 0;

                if (pendingUpgrades >= exturnPct)
                {
                    pctToUpgrade = exturnPct;
                }
                else
                {
                    pctToUpgrade = pendingUpgrades;
                }

                if (portType == Constants.PORT_TYPE_STANDARD)
                {
                    fuelMaxHolds += Convert.ToInt32(Math.Floor(fuelMaxHolds * (pctToUpgrade / 100.0)));
                    organicsMaxHolds += Convert.ToInt32(Math.Floor(organicsMaxHolds * (pctToUpgrade / 100.0)));
                    equipmentMaxHolds += Convert.ToInt32(Math.Floor(equipmentMaxHolds * (pctToUpgrade / 100.0)));
                }

                productivityPct += pctToUpgrade;

                if (productivityPct > 100.0)
                {
                    productivityPct = 100.0;
                }

                pendingUpgrades -= pctToUpgrade;
                Sectorum.Services.ExturnLogger.Log(galaxyID, $"Port '{portName}' (ID: {portID}) in Sector {sectorNumber} productivity/holds upgraded (New Productivity: {productivityPct:F1}%). Pending general upgrades: {pendingUpgrades:F2} days.");
            }

            if (pendingFuelUpgrades > 0)
            {
                DoTargetedUpgrade(ref pendingFuelUpgrades, ref fuelMaxHolds, exturnPct);
                Sectorum.Services.ExturnLogger.Log(galaxyID, $"Port '{portName}' (ID: {portID}) in Sector {sectorNumber} upgraded fuel holds (New Max: {fuelMaxHolds}). Fuel upgrades remaining: {pendingFuelUpgrades:F2} days.");
            }

            if (pendingOrganicsUpgrades > 0)
            {
                DoTargetedUpgrade(ref pendingOrganicsUpgrades, ref organicsMaxHolds, exturnPct);
                Sectorum.Services.ExturnLogger.Log(galaxyID, $"Port '{portName}' (ID: {portID}) in Sector {sectorNumber} upgraded organics holds (New Max: {organicsMaxHolds}). Organics upgrades remaining: {pendingOrganicsUpgrades:F2} days.");
            }

            if (pendingEquipmentUpgrades > 0)
            {
                DoTargetedUpgrade(ref pendingEquipmentUpgrades, ref equipmentMaxHolds, exturnPct);
                Sectorum.Services.ExturnLogger.Log(galaxyID, $"Port '{portName}' (ID: {portID}) in Sector {sectorNumber} upgraded equipment holds (New Max: {equipmentMaxHolds}). Equipment upgrades remaining: {pendingEquipmentUpgrades:F2} days.");
            }

            if (portType == Constants.PORT_TYPE_STARDOCK)
            {
                Random rnd = SectorumApp.Instance.GetRandom();

                // make new mercs! each day, 3 new mercs will be available for purchase, one for 75K, one for 90K, and one for 105K
                List<string> items = new List<string>();
                items.AddRange(Constants.CREW_ROLES_LIST);

                // Use helper method to get crew members by role (handles case conversion)

                List<(string, string, string)> mercList = new List<(string, string, string)>();
                List<String> mercRoles = new List<string>();
                List<String> usedNames = new List<String>();

                bool listValid = true;

                do
                {
                    listValid = true;

                    mercList = new List<(string, string, string)>();
                    usedNames = new List<string>();
                    mercRoles = new List<string>();

                    for (int i = 0; i < 3; i++)
                    {
                        int randomIndex = rnd.Next(items.Count);
                        String crewRoleKey = items[randomIndex];

                        // Retrieve the corresponding crew members using helper method (handles case conversion)
                        List<(string, string, string)> crewMembers = Constants.GetCrewMembersByRole(crewRoleKey);

                        // Randomly select a crew member from the retrieved list
                        int randomMemberIndex = rnd.Next(crewMembers.Count);
                        var randomCrewMember = crewMembers[randomMemberIndex];

                        String crewName = randomCrewMember.Item1;

                        if (usedNames.Contains(crewName))
                        {
                            listValid = false;
                        }

                        mercList.Add(randomCrewMember);
                        mercRoles.Add(crewRoleKey);
                        usedNames.Add(crewName);
                    }
                } while (!listValid);

                // now we have 3 different crew members for hire
                String newCrewStr = "";

                for (int i = 0; i < 3; i++)
                {
                    if (i > 0)
                    {
                        newCrewStr += Constants.TW_SEPARATOR;
                    }

                    newCrewStr += (mercList[i].Item1 + "|" + mercRoles[i].Replace("Crew", "crew") + "|" + mercList[i].Item2 + "|" + mercList[i].Item3 + "|" + (75000 + (15000 * i)) + "|0");
                }

                mercs = newCrewStr;
            }
        }

        public void DoDirectionalEconomy(Galaxy galaxy, double exturnPct)
        {
            if (portType != Constants.PORT_TYPE_STANDARD || portBuildDaysRemaining > 0)
            {
                return;
            }

            ApplyDirectionalCommodityEconomy(ref fuelOnPort, fuelMaxHolds, fuelMarketType, exturnPct, "fuel");
            ApplyDirectionalCommodityEconomy(ref organicsOnPort, organicsMaxHolds, organicsMarketType, exturnPct, "organics");
            ApplyDirectionalCommodityEconomy(ref equipmentOnPort, equipmentMaxHolds, equipmentMarketType, exturnPct, "equipment");
        }

        public int ApplyDueDirectionalEconomy(Galaxy galaxy, double exturnPct, DateTime nowUtc, TimeSpan scheduledInterval)
        {
            int dueIntervals = 1;
            bool hasPriorTimestamp = lastEconomyExturnAt > new DateTime(2000, 1, 2);
            if (hasPriorTimestamp && scheduledInterval > TimeSpan.Zero)
            {
                double elapsedIntervals = (nowUtc - lastEconomyExturnAt).TotalSeconds / scheduledInterval.TotalSeconds;
                dueIntervals = Math.Max(1, Convert.ToInt32(Math.Floor(elapsedIntervals)));
            }

            int appliedIntervals = Math.Min(3, dueIntervals);
            if (dueIntervals > appliedIntervals)
            {
                ExturnLogger.Log(galaxyID, $"CATCHUP_CAPPED: Port '{portName}' (ID: {portID}) had {dueIntervals} due economy intervals; applied {appliedIntervals}.");
            }

            for (int i = 0; i < appliedIntervals; i++)
            {
                DoDirectionalEconomy(galaxy, exturnPct);
            }

            return appliedIntervals;
        }

        private void ApplyDirectionalCommodityEconomy(ref int inventory, int capacity, int marketType, double exturnPct, string goodsType)
        {
            if (capacity <= 0)
            {
                return;
            }

            int amount = Convert.ToInt32(Math.Floor(capacity * (productivityPct / 100.0) * exturnPct));
            if (amount <= 0)
            {
                return;
            }

            if (marketType == Constants.MARKET_TYPE_SELL_TO_PLAYER)
            {
                inventory = Math.Min(capacity, inventory + amount);
                ExturnLogger.Log(galaxyID, $"Port '{portName}' (ID: {portID}) produced up to {amount} {goodsType} for its sell market.");
            }
            else if (marketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER)
            {
                inventory = Math.Max(0, inventory - amount);
                ExturnLogger.Log(galaxyID, $"Port '{portName}' (ID: {portID}) consumed up to {amount} {goodsType} for its buy market.");
            }
        }

        private void DoTargetedUpgrade(ref double pending, ref int maxHolds, double exturnPct)
        {
            if (pending <= 0 || portType != Constants.PORT_TYPE_STANDARD)
            {
                return;
            }

            double pctToUpgrade = pending >= exturnPct ? exturnPct : pending;
            maxHolds += Convert.ToInt32(Math.Floor(maxHolds * (pctToUpgrade / 100.0)));
            pending -= pctToUpgrade;
        }

        public object Clone()
        {
            Port port = (Port)MemberwiseClone();

            port.inventory = new List<Inventory>();

            foreach (Inventory inv in inventory)
            {
                port.inventory.Add((Inventory)inv.Clone());
            }

            return port;
        }

        public void PrepareForSerialization()
        {
            portName = StringUtil.StrongEscape(portName, false);
            owningPlayerName = StringUtil.StrongEscape(owningPlayerName, false);
        }

        public void CleanHiddenData(bool shipIsDocked)
        {
            if (shipIsDocked)
            {
                // for now, docked ships can see everything
                return;
            }

            inventory.Clear();
        }

        public long getPortValue()
        {
            long value = 0;

            SectorumApp app = SectorumApp.Instance;
            Galaxy galaxy = app.galaxyManager.GetGalaxyCache(galaxyID).galaxy;

            value += 10000; // base price
            value += fuelOnPort * galaxy.GetIntProperty("fuelBasePrice");
            value += organicsOnPort * galaxy.GetIntProperty("organicsBasePrice");
            value += equipmentOnPort * galaxy.GetIntProperty("equipmentBasePrice");
            value += creditsOnPort;

            value += fuelMaxHolds;
            value += organicsMaxHolds;
            value += equipmentMaxHolds;

            // at 10% productivity, the average port (with 10K max goods) produces 1000 goods per day
            // with an average price of $50/good, that means a port makes $50K goods per day
            // we use "1 week's output" as the cost for productivity

            value += Convert.ToInt64(Math.Floor(35000 * productivityPct));

            return value;
        }

        public Inventory GetInventoryItemByID(long inventoryID)
        {
            foreach (Inventory inv in inventory)
            {
                if (inv.inventoryID == inventoryID)
                {
                    return inv;
                }
            }

            return null;
        }

        public int GetInventoryCount(String itemKey, bool countDamaged)
        {
            int cnt = 0;

            foreach (Inventory inv in inventory)
            {
                if (itemKey.IsNullOrWhiteSpace() || String.Equals(inv.itemKey, itemKey, StringComparison.OrdinalIgnoreCase))
                {
                    if (countDamaged)
                    {
                        return inv.TotalCount;
                    }
                    else
                    {
                        return inv.count;
                    }
                }
            }

            return cnt;
        }

        public bool PlanetHasInventory(String itemKey, bool countDamaged)
        {
            return GetInventoryCount(itemKey, countDamaged) > 0;
        }

        public Inventory GetInventory(String itemKey, bool includeDamaged)
        {
            foreach (Inventory inv in inventory)
            {
                if (String.Equals(inv.itemKey, itemKey, StringComparison.OrdinalIgnoreCase))
                {
                    if (inv.TotalCount > 0)
                    {
                        if (includeDamaged)
                        {
                            return inv;
                        }
                        else
                        {
                            if (inv.count > 0)
                            {
                                return inv;
                            }
                        }
                    }
                }
            }

            return null;
        }

        public bool HasAlienOnPort(String alienClassKey)
        {
            foreach (Inventory inv in inventory)
            {
                if (inv.itemDetails.EndsWith(alienClassKey))
                {
                    return true;
                }
            }

            return false;
        }

        public void RemoveInventory(long inventoryID)
        {
            Inventory inv = GetInventoryItemByID(inventoryID);

            if (inv != null)
            {
                inventory.Remove(inv);
            }
        }
    }
}
