using Sectorum.Models;
using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Web;

namespace Sectorum.Models
{
    public class AlienClass : Entity, ICloneable
    {
        public long alienClassID = 0;
        public long galaxyID = 0;
        public String alienClassKey = "";
        public String alienClassName = "";
        public int alienClassType = 0;

        public int homeworldSectorNumber = 0;
        public long homeworldPlanetID = 0;

        public bool staysAtHome = false;
        public bool staysInTerritory = false;
        public bool expandsTerritory = false;
        public bool wandersMap = false;

        public bool isAggressive = false;
        public bool isPassive = false;
        public String alignment = "neutral";

        public String homeworldClass = "";
        public String homeworldName = "";

        public String commonShipClass = "";
        public String rareShipClass = "";

        public String artifactName = ""; // each alien homeworld will have an artifact you can buy from them and trade to others (for achievements and archaeology careers)
        public String artifactBuyers = "";
        public String artifactsWanted = "";

        public object Clone()
        {
            AlienClass at = (AlienClass)MemberwiseClone();

            return at;
        }

        public static AlienClass LoadAlienClass(DataRow row)
        {
            AlienClass alienClass = new AlienClass();

            alienClass.alienClassID = (long)row["AlienClassID"];
            alienClass.galaxyID = (long)row["GalaxyID"];
            alienClass.alienClassKey = (String)row["AlienClassKey"];
            alienClass.alienClassName = (String)row["AlienClassName"];
            alienClass.alienClassType = (int)row["AlienClassType"];
            alienClass.homeworldSectorNumber = (int)row["HomeworldSectorNumber"];
            alienClass.homeworldPlanetID = (long)row["HomeworldPlanetID"];
            alienClass.staysAtHome = (bool)row["StaysAtHome"];
            alienClass.staysInTerritory = (bool)row["StaysInTerritory"];
            alienClass.expandsTerritory = (bool)row["ExpandsTerritory"];
            alienClass.wandersMap = (bool)row["WandersMap"];
            alienClass.isAggressive = (bool)row["IsAggressive"];
            alienClass.isPassive = (bool)row["IsPassive"];
            alienClass.alignment = (String)row["Alignment"];
            alienClass.homeworldClass = (String)row["HomeworldClass"];
            alienClass.homeworldName = (String)row["HomeworldName"];
            alienClass.commonShipClass = (String)row["CommonShipClass"];
            alienClass.rareShipClass = (String)row["RareShipClass"];
            alienClass.artifactName = (String)row["ArtifactName"];
            alienClass.artifactBuyers = (String)row["ArtifactBuyers"];
            alienClass.artifactsWanted = (String)row["ArtifactsWanted"];

            return alienClass;
        }

        public static void SaveAlienClass(AlienClass alienClass)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@AlienClassID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = alienClass.alienClassID,
            };

            db.ExecuteStoredProcedure("SaveAlienClass", new Dictionary<String, dynamic>() {

                { "@GalaxyID", alienClass.galaxyID },
                { "@AlienClassKey", alienClass.alienClassKey },
                { "@AlienClassName", alienClass.alienClassName },
                { "@AlienClassType", alienClass.alienClassType },
                { "@HomeworldSectorNumber", alienClass.homeworldSectorNumber },
                { "@HomeworldPlanetID", alienClass.homeworldPlanetID },
                { "@StaysAtHome", alienClass.staysAtHome },
                { "@StaysInTerritory", alienClass.staysInTerritory },
                { "@ExpandsTerritory", alienClass.expandsTerritory },
                { "@WandersMap", alienClass.wandersMap },
                { "@IsAggressive", alienClass.isAggressive },
                { "@IsPassive", alienClass.isPassive },
                { "@Alignment", alienClass.alignment },
                { "@HomeworldClass", alienClass.homeworldClass },
                { "@HomeworldName", alienClass.homeworldName },
                { "@CommonShipClass", alienClass.commonShipClass },
                { "@RareShipClass", alienClass.rareShipClass },
                { "@ArtifactName", alienClass.artifactName },
                { "@ArtifactBuyers", alienClass.artifactBuyers },
                { "@ArtifactsWanted", alienClass.artifactsWanted },
                    }, new List<SqlParameter>() {
                        sp1
                    });

            if (alienClass.alienClassID == 0)
            {
                alienClass.alienClassID = (long)sp1.Value;
            }
        }

        public bool ClassLikesPlayer(Player player)
        {
            if (player.CurrentShip != null && player.CurrentShip.HasAlienOnBoard(alienClassKey))
            {
                return true;
            }

            foreach (String str in artifactsWanted.Split(','))
            {
                if (player.CurrentShip != null)
                {
                    if (player.CurrentShip.ShipHasInventory("tradegood" + str, false))
                    {
                        return true;
                    }
                }
            }

            return ClassLikesPlayerWithoutShipModifiers(player);
        }

        /// <summary>
        /// Returns the player's persistent diplomatic standing with this species.
        /// Unlike ClassLikesPlayer, this deliberately ignores the currently piloted
        /// ship's crew, cargo, and artifacts. Automated defenses must use this view
        /// because those assets protect only the ship carrying them.
        /// </summary>
        public bool ClassLikesPlayerWithoutShipModifiers(Player player)
        {
            // Enemy status takes precedence over earned friendship. Ship-specific
            // protections are handled by ClassLikesPlayer before reaching this method.
            if (player.enemyAliens.Contains(alienClassKey))
            {
                return false;
            }

            if (player.tradeAllies.Contains(alienClassKey))
            {
                return true;
            }

            if (alignment == "good")
            {
                if (player.alignment >= 1000)
                {
                    return true;
                }
            }
            else if (alignment == "evil")
            {
                if (player.alignment <= -1000)
                {
                    return true;
                }
            }
            else
            {
                if (player.experience >= 1000)
                {
                    return true;
                }
            }

            return false;
        }

        public bool ClassDislikesPlayerWithoutShipModifiers(Player player)
        {
            if (!ClassLikesPlayerWithoutShipModifiers(player))
            {
                if (player.enemyAliens.Contains(alienClassKey))
                {
                    return true;
                }

                if (alignment == "good")
                {
                    return player.experience >= 100 && player.alignment <= -100;
                }

                if (alignment == "evil")
                {
                    return player.experience >= 100 && player.alignment >= 100;
                }

                if (alignment == "neutral")
                {
                    return player.experience < 100;
                }
            }

            return false;
        }

        public bool ClassDislikesPlayer(Player player)
        {
            // "like" takes precedence over "dislike"
            if (!ClassLikesPlayer(player))
            {
                // you are on their "shit" list (probably attacked them)
                if (player.enemyAliens.Contains(alienClassKey))
                {
                    return true;
                }

                if (alignment == "good")
                {
                    if (player.experience >= 100 && player.alignment <= -100)
                    {
                        return true;
                    }
                }
                else if (alignment == "evil")
                {
                    if (player.experience >= 100 && player.alignment >= 100)
                    {
                        return true;
                    }
                }
                else
                {
                    if (player.experience < 100)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        public bool IsGood
        {
            get
            {
                return alignment == "good";
            }
        }

        public bool IsNeutral
        {
            get
            {
                return alignment == "neutral";
            }
        }

        public bool IsEvil
        {
            get
            {
                return alignment == "evil";
            }
        }
    }
}
