using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;
using System.Web.UI.WebControls;

namespace Sectorum.Models
{
    public class PlanetClassLevel : ICloneable
    {
        public int levelNumber = 0;
        public int daysToConstruct = 0;
        public int colonists = 0;
        public int fuel = 0;
        public int organics = 0;
        public int equipment = 0;

        public PlanetClassLevel(String levelData)
        {
            if (levelData != null && levelData.Length > 0)
            {
                string[] arr = levelData.Split(',');
                
                levelNumber = int.Parse(arr[0]);
                daysToConstruct = int.Parse(arr[1]);
                colonists = int.Parse(arr[2]);
                fuel = int.Parse(arr[3]);
                organics = int.Parse(arr[4]);
                equipment = int.Parse(arr[5]);
            }
        }

        public String ToDatabaseString()
        {
            String str = levelNumber + "," + daysToConstruct + "," + colonists + "," + fuel + "," + organics + "," + equipment;

            return str;
        }

        public object Clone()
        {
            return (PlanetClassLevel)MemberwiseClone();
        }
    }

    public class PlanetClass : Entity, ICloneable
    {
        public long planetClassID = 0; // unique for every planet class across galaxies
        public long galaxyID = 0;
        public String classKey = "";
        public String className = "";
        public String classDescription = "";
        public int colonistsNeededForFuel = 0;
        public int colonistsNeededForOrganics = 0;
        public int colonistsNeededForEquipment = 0;
        public int maxFuel = 0;
        public int maxOrganics = 0;
        public int maxEquipment = 0;
        public int maxColonistsForFuel = 0;
        public int maxColonistsForOrganics = 0;
        public int maxColonistsForEquipment = 0;
        public int maxColonists = 0; // max TOTAL colonists
        public int maxFuelProduction = 0;
        public int maxOrganicsProduction = 0;
        public int maxEquipmentProduction = 0;
        public int maxFighterProduction = 0;
        public int fuelToMakeFighter = 0;
        public int organicsToMakeFighter = 0;
        public int equipmentToMakeFighter = 0;

        public List<PlanetClassLevel> classLevels = new List<PlanetClassLevel>();

        public static PlanetClass LoadPlanetClass(DataRow row)
        {
            PlanetClass pc = new PlanetClass();

            pc.planetClassID = (long)row["PlanetClassID"];
            pc.galaxyID = (long)row["GalaxyID"];
            pc.classKey = (string)row["ClassKey"];
            pc.className = (string)row["ClassName"];
            pc.classDescription = (string)row["ClassDescription"];
            pc.colonistsNeededForFuel = (int)row["ColonistsNeededForFuel"];
            pc.colonistsNeededForOrganics = (int)row["ColonistsNeededForOrganics"];
            pc.colonistsNeededForEquipment = (int)row["ColonistsNeededForEquipment"];
            pc.maxFuel = (int)row["MaxFuel"];
            pc.maxOrganics = (int)row["MaxOrganics"];
            pc.maxEquipment = (int)row["MaxEquipment"];
            pc.maxColonistsForFuel = (int)row["MaxColonistsForFuel"];
            pc.maxColonistsForOrganics = (int)row["MaxColonistsForOrganics"];
            pc.maxColonistsForEquipment = (int)row["MaxColonistsForEquipment"];
            pc.maxColonists = (int)row["MaxColonists"];
            pc.maxFuelProduction = (int)row["MaxFuelProduction"];
            pc.maxOrganicsProduction = (int)row["MaxOrganicsProduction"];
            pc.maxEquipmentProduction = (int)row["MaxEquipmentProduction"];
            pc.maxFighterProduction = (int)row["MaxFighterProduction"];
            pc.fuelToMakeFighter = (int)row["FuelToMakeFighter"];
            pc.organicsToMakeFighter = (int)row["OrganicsToMakeFighter"];
            pc.equipmentToMakeFighter = (int)row["EquipmentToMakeFighter"];

            for (int i = 1; i <= 6; i++)
            {
                String levelData = (string)row["Level" + i + "Data"];

                pc.classLevels.Add(new PlanetClassLevel(levelData));
            }

            return pc;
        }

        public PlanetClassLevel GetPlanetClassLevel(int lvl)
        {
            foreach (PlanetClassLevel pcl in classLevels)
            {
                if (pcl.levelNumber == lvl)
                {
                    return pcl;
                }
            }

            return null;
        }

        public static void SavePlanetClass(PlanetClass planetClass)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@PlanetClassID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = planetClass.planetClassID,
            };

            db.ExecuteStoredProcedure("SavePlanetClass", new Dictionary<String, dynamic>() {
                { "@GalaxyID", planetClass.galaxyID },
                { "@ClassKey", planetClass.classKey },
                { "@ClassName", planetClass.className },
                { "@ClassDescription", planetClass.classDescription },
                { "@ColonistsNeededForFuel", planetClass.colonistsNeededForFuel },
                { "@ColonistsNeededForOrganics", planetClass.colonistsNeededForOrganics },
                { "@ColonistsNeededForEquipment", planetClass.colonistsNeededForEquipment },
                { "@MaxFuel", planetClass.maxFuel },
                { "@MaxOrganics", planetClass.maxOrganics },
                { "@MaxEquipment", planetClass.maxEquipment },
                { "@MaxColonistsForFuel", planetClass.maxColonistsForFuel },
                { "@MaxColonistsForOrganics", planetClass.maxColonistsForOrganics },
                { "@MaxColonistsForEquipment", planetClass.maxColonistsForEquipment },
                { "@MaxColonists", planetClass.maxColonists },
                { "@MaxFuelProduction", planetClass.maxFuelProduction },
                { "@MaxOrganicsProduction", planetClass.maxOrganicsProduction },
                { "@MaxEquipmentProduction", planetClass.maxEquipmentProduction },
                { "@MaxFighterProduction", planetClass.maxFighterProduction },
                { "@FuelToMakeFighter", planetClass.fuelToMakeFighter },
                { "@OrganicsToMakeFighter", planetClass.organicsToMakeFighter },
                { "@EquipmentToMakeFighter", planetClass.equipmentToMakeFighter },
                { "@Level1Data", planetClass.GetPlanetClassLevel(1).ToDatabaseString() },
                { "@Level2Data", planetClass.GetPlanetClassLevel(2).ToDatabaseString() },
                { "@Level3Data", planetClass.GetPlanetClassLevel(3).ToDatabaseString() },
                { "@Level4Data", planetClass.GetPlanetClassLevel(4).ToDatabaseString() },
                { "@Level5Data", planetClass.GetPlanetClassLevel(5).ToDatabaseString() },
                { "@Level6Data", planetClass.GetPlanetClassLevel(6).ToDatabaseString() },
            }, new List<SqlParameter>() {
                            sp1
            }
            );

            if (planetClass.planetClassID == 0)
            {
                planetClass.planetClassID = (long)sp1.Value;
            }
        }

        public object Clone()
        {
            PlanetClass pc = (PlanetClass)MemberwiseClone();

            pc.classLevels = new List<PlanetClassLevel>();

            foreach (PlanetClassLevel pcl in classLevels)
            {
                pc.classLevels.Add((PlanetClassLevel)pcl.Clone());
            }

            return pc;

        }
    }

    public static class BloomPlanetClassPicker
    {
        private static readonly Dictionary<string, double> BaseWeights = new Dictionary<string, double>
        {
            { "M", 14.0 }, // Earth-like
            { "K", 22.0 }, // Desert
            { "O", 7.0 },  // Oceanic
            { "L", 12.0 }, // Mountainous
            { "C", 20.0 }, // Glacial
            { "H", 7.0 },  // Volcanic
            { "U", 18.0 }  // Gaseous
        };

        public static string RollBloomClass(int existingPlanetCount, Random random)
        {
            if (random == null)
                throw new ArgumentNullException(nameof(random));

            Dictionary<string, double> weights = new Dictionary<string, double>(BaseWeights);

            ApplyCrowdingEffect(weights, existingPlanetCount);

            return WeightedPick(weights, random);
        }

        private static void ApplyCrowdingEffect(
            Dictionary<string, double> weights,
            int existingPlanetCount)
        {
            if (existingPlanetCount <= 2)
            {
                // No crowding effect. Use the Base weights exactly.
                return;
            }

            if (existingPlanetCount <= 4)
            {
                // Mild junk drift.
                // Gaseous and Glacial become more common.
                // Valuable planet classes become slightly less common.
                weights["M"] *= 0.80;
                weights["K"] *= 0.85;
                weights["O"] *= 0.70;
                weights["L"] *= 0.80;
                weights["H"] *= 0.70;

                weights["C"] *= 1.30;
                weights["U"] *= 1.60;

                return;
            }

            if (existingPlanetCount == 5)
            {
                // Strong skew.
                // The final normalized chance for Gaseous is about 45%.
                weights["M"] = 15.0;
                weights["K"] = 10.0;
                weights["O"] = 3.0;
                weights["L"] = 8.0;
                weights["C"] = 18.0;
                weights["H"] = 1.0;
                weights["U"] = 45.0;

                return;
            }

            // Six or more existing planets.
            // Heavy skew with an 80% Gaseous chance.
            weights["M"] = 5.0;
            weights["K"] = 4.0;
            weights["O"] = 1.0;
            weights["L"] = 2.0;
            weights["C"] = 7.0;
            weights["H"] = 1.0;
            weights["U"] = 80.0;
        }

        private static string WeightedPick(
            Dictionary<string, double> weights,
            Random random)
        {
            double totalWeight = weights.Values.Sum();
            double roll = random.NextDouble() * totalWeight;
            double cumulativeWeight = 0;

            foreach (KeyValuePair<string, double> entry in weights)
            {
                cumulativeWeight += entry.Value;

                if (roll < cumulativeWeight)
                    return entry.Key;
            }

            // Floating-point safety fallback.
            return weights.Keys.Last();
        }
    }
}