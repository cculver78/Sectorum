using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Web;

namespace Sectorum.Models
{
    public class ShipClass : ICloneable
    {
        public long shipClassID = 0;
        public long galaxyID = 0;
        public String name = "";
        public String key = "";
        public int basicHoldCost = 0;
        public int mainDriveCost = 0;
        public int computerCost = 0;
        public int shipHullCost = 0;
        public int shipBaseCost = 0;
        public int minHolds = 0;
        public int maxHolds = 0;
        public int maxFighters = 0;
        public int maxShields = 0;
        public int turnsPerWarp = 0;
        public double offensiveOdds = 0.0;
        public int maxMines = 0;
        public int maxMarkerBeacons = 0;
        public int maxBloomMissiles = 0;
        public int maxFightersPerAttack = 0;
        public int maxTransporterRange = 0;
        public bool longRangeScan = false;
        public bool wormDrive = false;
        public bool planetScanner = false;
        public bool photonMissiles = false;
        public bool defaultEscapePod = true;
        public bool purchasable = true;
        public bool stealthCapable = false;
        public int maxRedMatterDevices = 0;

        public bool IsValid
        {
            get
            {
                return key != "";
            }
        }

        public bool IsEscapePod
        {
            get
            {
                return key == "escapepod";
            }
        }

        public static ShipClass LoadShipClass(DataRow row)
        {
            ShipClass sc = new ShipClass();

            sc.shipClassID = (long)row["ShipClassID"];
            sc.galaxyID = (long)row["GalaxyID"];
            sc.name = (string)row["Name"];
            sc.key = (string)row["Key"];
            sc.basicHoldCost = (int)row["BasicHoldCost"];
            sc.mainDriveCost = (int)row["MainDriveCost"];
            sc.computerCost = (int)row["ComputerCost"];
            sc.shipHullCost = (int)row["ShipHullCost"];
            sc.shipBaseCost = (int)row["ShipBaseCost"];
            sc.minHolds = (int)row["MinHolds"];
            sc.maxHolds = (int)row["MaxHolds"];
            sc.maxFighters = (int)row["MaxFighters"];
            sc.maxShields = (int)row["MaxShields"];
            sc.turnsPerWarp = (int)row["TurnsPerWarp"];
            sc.offensiveOdds = (double)row["OffensiveOdds"];
            sc.maxMines = (int)row["MaxMines"];
            sc.maxMarkerBeacons = (int)row["MaxMarkerBeacons"];
            sc.maxBloomMissiles = (int)row["MaxBloomMissiles"];
            sc.maxFightersPerAttack = (int)row["MaxFightersPerAttack"];
            sc.maxTransporterRange = (int)row["MaxTransporterRange"];
            sc.longRangeScan = (bool)row["LongRangeScan"];
            sc.wormDrive = (bool)row["WormDrive"];
            sc.planetScanner = (bool)row["PlanetScanner"];
            sc.photonMissiles = (bool)row["PhotonMissiles"];
            sc.defaultEscapePod = (bool)row["DefaultEscapePod"];
            sc.purchasable = (bool)row["Purchasable"];
            sc.stealthCapable = (bool)row["StealthCapable"];
            sc.maxRedMatterDevices = (int)row["MaxRedMatterDevices"];

            return sc;
        }

        public int GetInventoryItemMax(String itemKey)
        {
            String singlePurchaseItems = "itemGravityScanner, itemSpectrographicScanner, itemPlanetScanner, itemGravityScanner, itemShipScanner, itemWormDrive, itemEscapePod, itemQuantumTunneler, itemNavSentinel";
            // NOTE: MOST INVENTORY ITEMS DON'T HAVE A MAX
            if (itemKey == "itemBloomMissile")
            {
                return maxBloomMissiles;
            }
            else if (itemKey == "itemMarkerBeacon")
            {
                return maxMarkerBeacons;
            }
            else if (itemKey == "itemSentryMine" || itemKey == "itemTrackingMine")
            {
                return maxMines;
            }
            else if (itemKey == "itemRedMatterDevice")
            {
                return maxRedMatterDevices;
            }
            else if (singlePurchaseItems.Contains(itemKey))
            {
                return 1;
            }

            return 0;
        }

        public bool IsShipClassAllowedToHaveItem(String itemKey)
        {
            // A FEW ITEMS ARE CLASS RESTRICTED
            if (itemKey == "itemPhotonMissile")
            {
                return photonMissiles;
            }
            else if ((itemKey == "itemSentryMine" || itemKey == "itemTrackingMine") && maxMines == 0)
            {
                return false;
            }
            else if (itemKey == "itemGravityScanner")
            {
                return longRangeScan || IsEscapePod;
            }
            else if (itemKey == "itemSpectrographicScanner")
            {
                return longRangeScan;
            }
            else if (itemKey == "itemEscapePod")
            {
                return defaultEscapePod;
            }
            else
            {
                return true;
            }
        }

        public object Clone()
        {
            ShipClass sc = (ShipClass)MemberwiseClone();

            return sc;
        }
    }
}