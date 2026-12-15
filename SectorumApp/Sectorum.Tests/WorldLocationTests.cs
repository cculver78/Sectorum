using NUnit.Framework;
using Sectorum.Models;
using System;
using System.Data;

namespace Sectorum.Tests
{
    [TestFixture]
    public class WorldLocationTests
    {
        private DataTable CreateMockShipTable()
        {
            DataTable table = new DataTable();
            table.Columns.Add("ShipID", typeof(long));
            table.Columns.Add("GalaxyID", typeof(long));
            table.Columns.Add("LocationType", typeof(string));
            table.Columns.Add("CurrentSectorNumber", typeof(int));
            table.Columns.Add("CurrentOuterRimRegionID", typeof(long));
            table.Columns.Add("CurrentOuterRimSectorNumber", typeof(int));
            
            // Dummy columns to satisfy LoadShip
            table.Columns.Add("ShipName", typeof(string));
            table.Columns.Add("ShipClassID", typeof(long));
            table.Columns.Add("OwningPlayerID", typeof(long));
            table.Columns.Add("OwningCorporationID", typeof(long));
            table.Columns.Add("StagnantDockedShip", typeof(bool));
            table.Columns.Add("Disabled", typeof(bool));
            table.Columns.Add("Cloaked", typeof(bool));
            return table;
        }

        private DataRow CreateMockShipRow(DataTable table)
        {
            DataRow row = table.NewRow();
            row["ShipID"] = 1L;
            row["GalaxyID"] = 1L;
            row["ShipName"] = "Test";
            row["ShipClassID"] = 1L;
            row["OwningPlayerID"] = 1L;
            row["OwningCorporationID"] = 0L;
            row["StagnantDockedShip"] = false;
            row["Disabled"] = false;
            row["Cloaked"] = false;
            return row;
        }

        [Test]
        public void Test_CoreLocation_RoundTrip()
        {
            DataTable table = CreateMockShipTable();
            DataRow row = CreateMockShipRow(table);

            // Mock Core state from DB
            row["LocationType"] = "Core";
            row["CurrentSectorNumber"] = 42;
            row["CurrentOuterRimRegionID"] = DBNull.Value;
            row["CurrentOuterRimSectorNumber"] = DBNull.Value;
            table.Rows.Add(row);

            Ship ship = Ship.LoadShip(row);

            Assert.IsTrue(ship.Location.IsInCore);
            Assert.AreEqual(42, ship.Location.CoreSectorNumber);
            Assert.IsFalse(ship.Location.IsInOuterRim);
            
            // Verify what would be saved
            Assert.AreEqual("Core", ship.locationType.ToString());
            Assert.AreEqual(42, ship.currentSectorNumber);
            Assert.IsNull(ship.currentOuterRimRegionID);
            Assert.IsNull(ship.currentOuterRimSectorNumber);
        }

        [Test]
        public void Test_OuterRimLocation_RoundTrip()
        {
            DataTable table = CreateMockShipTable();
            DataRow row = CreateMockShipRow(table);

            // Mock OuterRim state from DB
            row["LocationType"] = "OuterRim";
            row["CurrentSectorNumber"] = DBNull.Value;
            row["CurrentOuterRimRegionID"] = 999L;
            row["CurrentOuterRimSectorNumber"] = 5;
            table.Rows.Add(row);

            Ship ship = Ship.LoadShip(row);

            Assert.IsTrue(ship.Location.IsInOuterRim);
            Assert.AreEqual(999L, ship.Location.OuterRimRegionID);
            Assert.AreEqual(5, ship.Location.OuterRimSectorNumber);
            Assert.IsFalse(ship.Location.IsInCore);

            // Verify what would be saved
            Assert.AreEqual("OuterRim", ship.locationType.ToString());
            Assert.IsNull(ship.currentSectorNumber);
            Assert.AreEqual(999L, ship.currentOuterRimRegionID);
            Assert.AreEqual(5, ship.currentOuterRimSectorNumber);
        }
    }
}
