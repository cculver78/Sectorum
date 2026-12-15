using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace Sectorum.Casino
{
    public class CasinoGameFactory
    {
        public static CasinoGame GetCasinoGame(String game)
        {
            switch (game)
            {
                case "procyon": return new ProcyonGame();
                case "korvasvault": return new KorvasVaultGame();
                case "zygonsgambit": return new ZygonsGambitGame();
                case "driftracer": return new DriftRacerGame();
                case "blorkflorkscimitars": return new BlorkFlorkScimitarsGame();
                case "zetronawheel": return new ZetronaWheelGame();
                default: return null;
            }
        }
    }
}