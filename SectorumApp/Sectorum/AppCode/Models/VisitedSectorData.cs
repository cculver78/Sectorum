using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Drawing;
using Microsoft.Ajax.Utilities;

namespace Sectorum.Models
{
    public class VisitedSectorData : Entity
    {
        public long galaxyID = 0;
        public long playerID = 0;
        public int sectorNumber = 0;
        public Point sectorCoord = new Point(-1, -1);
        public String portTypeAndDisposition = "";
        public String portClassification = "";
        public String planets ="";
        public bool dangerInSector = false;
        public long territoryID = 0;
        public int wormhole = 0;
        public List<int> warps = new List<int>();

        // calculated data
        public int portType = 0;
        public int portDisposition = 0;

        public VisitedSectorData(long galaxyID, long playerID, int sectorNumber)
        {
            this.galaxyID = galaxyID;
            this.playerID = playerID;
            this.sectorNumber = sectorNumber;
        }

        public override String ToString()
        {
            String vsd = "S" + sectorNumber + ".";
            vsd += (int)sectorCoord.X + ":" + (int)sectorCoord.Y + ".";
            vsd += portTypeAndDisposition + ".";
            vsd += portClassification + ".";
            vsd += (planets != null && planets.Trim().Length > 0 ? planets : "_") + ".";
            vsd += (dangerInSector ? "1" : "0") + ".";
            vsd += territoryID + ".";
            vsd += wormhole + ".";

            if (warps.Count > 0)
            {
                for (int i = 0; i < warps.Count; i++)
                {
                    int w = warps[i];

                    if (i > 0)
                    {
                        vsd += "_";
                    }

                    vsd += w;
                }
            }
            else
            {
                vsd += "_";
            }                       

            return vsd;
        }

        public void importString(String vsd)
        {
            if (!string.IsNullOrWhiteSpace(vsd))
            {
                string[] arr = vsd.Split('.');

                int x = 0;

                sectorNumber = Convert.ToInt32(arr[x++].Substring(1));
                String scoordStr = arr[x++];
                string[] scoordStrArr = scoordStr.Split(':');
                sectorCoord = new Point(Convert.ToInt32(scoordStrArr[0]), Convert.ToInt32(scoordStrArr[1]));
                portTypeAndDisposition = arr[x++];
                portClassification = arr[x++];
                String pstr = arr[x++];
                planets = pstr != "_" ? pstr : "";
                dangerInSector = arr[x++] == "1";
                territoryID = Convert.ToInt64(arr[x++]);
                wormhole = Convert.ToInt32(arr[x++]);                

                String warpsStr = arr[x++];
                if (warpsStr != "_")
                {
                    string[] warpsStrArr = warpsStr.Split('_');

                    foreach (String str in warpsStrArr)
                    {
                        warps.Add(Convert.ToInt32(str));
                    }                    
                }

                // add in calculated values
                if (portTypeAndDisposition.Length > 1)
                {
                    portType = Convert.ToInt32(portTypeAndDisposition.Substring(0, portTypeAndDisposition.Length - 1));
                    portDisposition = Convert.ToInt32(portTypeAndDisposition.Substring(portTypeAndDisposition.Length - 1));
                }
                else
                {
                    portType = 0;
                    portDisposition = 0;
                }
            }
        }
    }
}
