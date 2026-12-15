using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace Sectorum.Models
{
    public class DamageAssignmentResult
    {
        public int shieldsLost = 0;
        public int fightersLost = 0;
        public int damageRemaining = 0;
        public bool shipDestroyed = false;
        public bool shipDisabled = false;

        public DamageAssignmentResult(int shieldsLost, int fightersLost, int damageRemaining, bool shipDestroyed, bool shipDisabled)
        {
            this.shieldsLost = shieldsLost;
            this.fightersLost = fightersLost;
            this.damageRemaining = damageRemaining;
            this.shipDestroyed = shipDestroyed;
            this.shipDisabled = shipDisabled;
        }

        public static DamageAssignmentResult Empty
        {
            get
            {
                return new DamageAssignmentResult(0, 0, 0, false, false);
            }
        }
    }
}