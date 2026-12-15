using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using System.Web.UI.WebControls;

namespace Sectorum.Models
{
    public class Inventory : Entity, ICloneable
    {
        public long inventoryID = 0;
        public long galaxyID = 0;
        public long shipID = 0;
        public long planetID = 0;
        public long portID = 0;
        public long owningPlayerID = 0;
        public String itemKey = "";
        public String itemDetails = "";
        public int count = 0;
        public int damagedCount = 0;

        [JsonIgnore]
        public int TotalCount => count + damagedCount;

        public static Inventory LoadInventory(DataRow row)
        {
            Inventory inventory = new Inventory();

            inventory.inventoryID = (long)row["InventoryID"];
            inventory.galaxyID = (long)row["GalaxyID"];
            inventory.shipID = (long)row["ShipID"];
            inventory.planetID = (long)row["PlanetID"];
            inventory.portID = (long)row["PortID"];
            inventory.owningPlayerID = (long)row["OwningPlayerID"];
            inventory.itemKey = (string)row["ItemKey"];
            inventory.itemDetails = (string)row["ItemDetails"];
            inventory.count = (int)row["Count"];
            inventory.damagedCount = (int)row["DamagedCount"];

            return inventory;
        }

        public static void SaveInventory(Inventory inventory)
        {
            SaveInventory(inventory, null, null);
        }

        public static void SaveInventory(Inventory inventory, SqlConnection connection, SqlTransaction transaction)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@InventoryID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = inventory.inventoryID,
            };

            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "@GalaxyID", inventory.galaxyID },
                { "@ShipID", inventory.shipID },
                { "@PlanetID", inventory.planetID },
                { "@PortID", inventory.portID },
                { "@OwningPlayerID", inventory.owningPlayerID },
                { "@ItemKey", inventory.itemKey },
                { "@ItemDetails", inventory.itemDetails },
                { "@Count", inventory.count },
                { "@DamagedCount", inventory.damagedCount },
            };
            List<SqlParameter> outputParameters = new List<SqlParameter>() { sp1 };

            if (connection == null)
            {
                db.ExecuteStoredProcedure("SaveInventory", parameters, outputParameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "SaveInventory", parameters, outputParameters);
            }

            if (inventory.inventoryID == 0)
            {
                inventory.inventoryID = (long)sp1.Value;
            }
        }

        public static void DeleteInventory(long inventoryID)
        {
            DeleteInventory(inventoryID, null, null);
        }

        public static void DeleteInventory(long inventoryID, SqlConnection connection, SqlTransaction transaction)
        {
            Dictionary<String, dynamic> parameters = new Dictionary<String, dynamic>() {
                { "@InventoryID", inventoryID },
            };
            if (connection == null)
            {
                db.ExecuteStoredProcedure("DeleteInventory", parameters);
            }
            else
            {
                db.ExecuteStoredProcedure(connection, transaction, "DeleteInventory", parameters);
            }
        }

        public static Inventory CreateInventory(String itemKey, long galaxyID, long shipID, long planetID, long portID, long owningPlayerID, String itemDetails, bool damaged)
        {
            Inventory inv = new Inventory();
            inv.itemKey = itemKey;
            inv.itemDetails = itemDetails;
            inv.galaxyID = galaxyID;
            inv.shipID = shipID;
            inv.planetID = planetID;
            inv.portID = portID;
            inv.owningPlayerID = owningPlayerID;
            inv.count = 1;

            return inv;
        }

        public void decrementCount(int amount, bool damagedFirst = true)
        {
            if (damagedFirst)
            {
                // sell of damaged items first
                if (amount > damagedCount)
                {
                    amount -= damagedCount;
                    damagedCount = 0;
                }
                else
                {
                    damagedCount -= amount;
                    amount = 0;
                }

                // if any left to sell, sell of working items
                if (amount > 0)
                {
                    if (amount > count)
                    {
                        amount -= count;
                        count = 0;
                    }
                    else
                    {
                        count -= amount;
                        amount = 0;
                    }
                }
            }
            else
            {
                // sell of working items first
                if (amount > count)
                {
                    amount -= count;
                    count = 0;
                }
                else
                {
                    count -= amount;
                    amount = 0;
                }

                // if any left to sell, sell of working items
                if (amount > 0)
                {
                    if (amount > damagedCount)
                    {
                        amount -= damagedCount;
                        damagedCount = 0;
                    }
                    else
                    {
                        damagedCount -= amount;
                        amount = 0;
                    }
                }
            }
        }

        public object Clone()
        {
            Inventory inv = (Inventory)MemberwiseClone();

            return inv;
        }
    }
}
