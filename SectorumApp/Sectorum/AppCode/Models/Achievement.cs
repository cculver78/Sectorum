using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;
using System.Xml.Linq;

namespace Sectorum.Models
{
    public class Achievement : Entity, ICloneable
    {
        public String key = "";
        public String name = "";

        public String current = "";
        public String goal = "";
        public String progressPct = "";
        public bool completed = false;

        public Achievement(String key, String name) 
        {
            this.key = key;
            this.name = name;
        }

        public int Score
        {
            get
            {
                return completed ? 1 : 0;
            }
        }

        public object Clone()
        {
            Achievement ach = (Achievement)MemberwiseClone();

            return ach;
        }
    }
}