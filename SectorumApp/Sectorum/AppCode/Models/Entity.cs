using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Web;
using Newtonsoft.Json;

using Sectorum.Database;

namespace Sectorum.Models
{
    public class Entity
    {
        static long CONSISTENCY_ID = 1;

        [JsonIgnore]
        public DateTime createdDate = DateTime.Now;

        [JsonIgnore]
        public DateTime updatedDate = DateTime.Now;
        public bool active = false;

        [JsonIgnore]
        public long consistencyCheck = 0;

        protected static DatabaseHelper db = new DatabaseHelper();

        public Entity()
        {
            consistencyCheck = Entity.CONSISTENCY_ID++;
        }

        public void UpdateConsistencyCheck()
        {
            consistencyCheck = Entity.CONSISTENCY_ID++;
        }

        public static void LoadBaseData(Entity entity, DataRow row)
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
    }
}