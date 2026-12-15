using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Data;
using System.Linq;
using System.Web;
using Sectorum.Util;

namespace Sectorum.Models
{
    public class MapNote : Entity, ICloneable
    {
        public long mapNoteID = 0;
        public long galaxyID = 0;
        public long playerID = 0;
        public int sectorNumber = 0;
        public bool goodSector = false;
        public bool badSector = false;
        public bool warningSector = false;
        public String notes = "";

        public MapNote() : base()
        {
        }

        public static MapNote LoadMapNote(DataRow row)
        {
            MapNote mapNote = new MapNote();

            mapNote.mapNoteID = (long)row["MapNoteID"];
            mapNote.galaxyID = (long)row["GalaxyID"];
            mapNote.playerID = (long)row["PlayerID"];
            mapNote.sectorNumber = (int)row["SectorNumber"];
            mapNote.goodSector = (bool)row["GoodSector"];
            mapNote.badSector = (bool)row["BadSector"];
            mapNote.warningSector = (bool)row["WarningSector"];
            mapNote.notes = (string)row["Notes"];

            return mapNote;
        }

        public static void SaveMapNote(MapNote mapNote)
        {
            SqlParameter sp1 = new SqlParameter
            {
                ParameterName = "@MapNoteID",
                SqlDbType = SqlDbType.BigInt,
                Direction = ParameterDirection.InputOutput,
                Value = mapNote.mapNoteID,
            };

            db.ExecuteStoredProcedure("SaveMapNote", new Dictionary<String, dynamic>() {
                { "@GalaxyID", mapNote.galaxyID },
                { "@PlayerID", mapNote.playerID },
                { "@SectorNumber", mapNote.sectorNumber },
                { "@GoodSector", mapNote.goodSector },
                { "@BadSector", mapNote.badSector },
                { "@WarningSector", mapNote.warningSector },
                { "@Notes", mapNote.notes },
                    }, new List<SqlParameter>() {
                        sp1
                    });

            if (mapNote.mapNoteID == 0)
            {
                mapNote.mapNoteID = (long)sp1.Value;
            }
        }

        public object Clone()
        {
            MapNote mapNote = (MapNote)MemberwiseClone();

            return mapNote;
        }

        public void PrepareForSerialization()
        {
            notes = StringUtil.StrongEscape(notes, false);
        }
    }
}


