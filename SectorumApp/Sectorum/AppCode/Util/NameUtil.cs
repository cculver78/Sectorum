using System;
using System.Collections.Generic;
using System.Linq;
using System.Web;

namespace Sectorum.Util
{
    public class NameUtil
    {
        private const int MaxPortNameLength = 24;

        public static String GetPlanetName(Random rndObj)
        {
            string[] nm1 = {"b", "c", "ch", "d", "g", "h", "k", "l", "m", "n", "p", "r", "s", "t", "th", "v", "x", "y", "z", "", "", "", "", ""};
            string[] nm2 = { "a", "e", "i", "o", "u" };
            string[] nm3 = { "b", "bb", "br", "c", "cc", "ch", "cr", "d", "dr", "g", "gn", "gr", "l", "ll", "lr", "lm", "ln", "lv", "m", "n", "nd", "ng", "nk", "nn", "nr", "nv", "nz", "ph", "s", "str", "th", "tr", "v", "z" };
            string[] nm3b = { "b", "br", "c", "ch", "cr", "d", "dr", "g", "gn", "gr", "l", "ll", "m", "n", "ph", "s", "str", "th", "tr", "v", "z" };
            string[] nm4 = { "a", "e", "i", "o", "u", "a", "e", "i", "o", "u", "a", "e", "i", "o", "u", "ae", "ai", "ao", "au", "a", "ea", "ei", "eo", "eu", "e", "ua", "ue", "ui", "u", "ia", "ie", "iu", "io", "oa", "ou", "oi", "o" };
            string[] nm5 = { "turn", "ter", "nus", "rus", "tania", "hiri", "hines", "gawa", "nides", "carro", "rilia", "stea", "lia", "lea", "ria", "nov", "phus", "mia", "nerth", "wei", "ruta", "tov", "zuno", "vis", "lara", "nia", "liv", "tera", "gantu", "yama", "tune", "ter", "nus", "cury", "bos", "pra", "thea", "nope", "tis", "clite" };
            string[] nm6 = { "una", "ion", "iea", "iri", "illes", "ides", "agua", "olla", "inda", "eshan", "oria", "ilia", "erth", "arth", "orth", "oth", "illon", "ichi", "ov", "arvis", "ara", "ars", "yke", "yria", "onoe", "ippe", "osie", "one", "ore", "ade", "adus", "urn", "ypso", "ora", "iuq", "orix", "apus", "ion", "eon", "eron", "ao", "omia" };
            string[] nm7 = { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z", "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", "0", "1", "2", "3", "4", "5", "6", "7", "8", "9", " I", " II", " III", " IV", " V", " VI", " VII", " VIII", " IX", " XI", " MMC", " IVV", " XY", " YX" };

            int i = rndObj.Next(10);

            int rnd = 0;
            int rnd2 = 0;
            int rnd3 = 0;
            int rnd4 = 0;
            int rnd5 = 0;
            int rnd6 = 0;

            String name = "";

            if (i < 2)
            {
                rnd = (int)Math.Floor(rndObj.NextDouble() * nm1.Length);
                rnd2 = (int)Math.Floor(rndObj.NextDouble() * nm2.Length);
                rnd3 = (int)Math.Floor(rndObj.NextDouble() * nm3.Length);
                while (nm1[rnd] == nm3[rnd3])
                {
                    rnd3 = (int)Math.Floor(rndObj.NextDouble() * nm3.Length);
                }
                rnd4 = (int)Math.Floor(rndObj.NextDouble() * nm4.Length);
                rnd5 = (int)Math.Floor(rndObj.NextDouble() * nm5.Length);
                name = nm1[rnd] + nm2[rnd2] + nm3[rnd3] + nm4[rnd4] + nm5[rnd5];
            }
            else if (i < 4)
            {
                rnd = (int)Math.Floor(rndObj.NextDouble() * nm1.Length);
                rnd2 = (int)Math.Floor(rndObj.NextDouble() * nm2.Length);
                rnd3 = (int)Math.Floor(rndObj.NextDouble() * nm3.Length);
                while (nm1[rnd] == nm3[rnd3])
                {
                    rnd3 = (int)Math.Floor(rndObj.NextDouble() * nm3.Length);
                }
                rnd4 = (int)Math.Floor(rndObj.NextDouble() * nm6.Length);
                name = nm1[rnd] + nm2[rnd2] + nm3[rnd3] + nm6[rnd4];
            }
            else if (i < 6)
            {
                rnd = (int)Math.Floor(rndObj.NextDouble() * nm1.Length);
                rnd4 = (int)Math.Floor(rndObj.NextDouble() * nm4.Length);
                rnd5 = (int)Math.Floor(rndObj.NextDouble() * nm5.Length);
                name = nm1[rnd] + nm4[rnd4] + nm5[rnd5];
            }
            else if (i < 8)
            {
                rnd = (int)Math.Floor(rndObj.NextDouble() * nm1.Length);
                rnd2 = (int)Math.Floor(rndObj.NextDouble() * nm2.Length);
                rnd3 = (int)Math.Floor(rndObj.NextDouble() * nm3b.Length);
                while (nm1[rnd] == nm3b[rnd3])
                {
                    rnd3 = (int)Math.Floor(rndObj.NextDouble() * nm3b.Length);
                }
                rnd4 = (int)Math.Floor(rndObj.NextDouble() * nm2.Length);
                rnd5 = (int)Math.Floor(rndObj.NextDouble() * nm5.Length);
                name = nm3b[rnd3] + nm2[rnd2] + nm1[rnd] + nm2[rnd4] + nm5[rnd5];
            }
            else
            {
                rnd = (int)Math.Floor(rndObj.NextDouble() * nm3b.Length);
                rnd2 = (int)Math.Floor(rndObj.NextDouble() * nm6.Length);
                rnd3 = (int)Math.Floor(rndObj.NextDouble() * nm7.Length);
                rnd4 = (int)Math.Floor(rndObj.NextDouble() * nm7.Length);
                rnd5 = (int)Math.Floor(rndObj.NextDouble() * nm7.Length);
                rnd6 = (int)Math.Floor(rndObj.NextDouble() * nm7.Length);
                name = nm3b[rnd] + nm6[rnd2] + " " + nm7[rnd3] + nm7[rnd4] + nm7[rnd5] + nm7[rnd6];
            }

            if (rndObj.NextDouble() < .015)
            {
                rnd = rndObj.Next(5);

                string[] pre = { "Prime", "Canon", "Alpha", "Cyrus", "Omega" };

                name = pre[rnd] + " " + name;
            }
            else if (rndObj.NextDouble() < .015)
            {
                rnd = rndObj.Next(5);

                string[] suf = { "Minor", "Station", "Rim", "Rovi", "Delta" };

                name = name + " " + suf[rnd];
            }

            string[] arr = name.Split(',');            

            return name.ToUpper();
        }

        public static String GetPortName(Random rndObj, ISet<String> usedNames = null)
        {
            try
            {
                string dataDir = SectorumApp.Instance.dataDirectory;
                string path = System.IO.Path.Combine(dataDir, "Names", "portnames.txt");
                if (System.IO.File.Exists(path))
                {
                    string[] lines = System.IO.File.ReadAllLines(path);
                    var validLines = lines
                        .Select((l) => l.Trim().ToUpper())
                        .Where((l) => !string.IsNullOrWhiteSpace(l) && l.Length <= MaxPortNameLength && (usedNames == null || !usedNames.Contains(l)))
                        .Distinct()
                        .ToList();
                    if (validLines.Count > 0)
                    {
                        string name = validLines[rndObj.Next(validLines.Count)];
                        usedNames?.Add(name);
                        return name;
                    }
                }
            }
            catch (Exception)
            {
            }

            String fallbackName = "";
            do
            {
                fallbackName = "PORT #P-" + rndObj.Next(100000, 999999);
            } while (usedNames != null && usedNames.Contains(fallbackName));

            usedNames?.Add(fallbackName);
            return fallbackName;
        }

        public static String GetShipName()
        {
            string[] names =
        "Courage, Artemis, Seleucia, Aquitaine, The Traveler, BS Inferno, BS Nightingale, USS Trident, LWSS The Vagabond, LWSS Victoria, Event Horizon, Trident, Chronos, Seraphim, Badger, CS Cataphract, CS Caelestis, HWSS Marchana, STS Goliath, HMS Destiny, Big Momma, Termite, Twilight, Montgomery, Stormfalcon, SSE Trinity, SSE Cataphract, HWSS Shooting Star, ISS Goliath, STS Diplomat, Scythe, Rascal, Stargazer, Chimera, Millenium, ISS Carbonaria, CS Trailblazer, CS Wildcat, HWSS Tyrant, HWSS Battlestar, Determination, Reliant, New World, Avadora, Argonaut, HWSS Pelican, SSE Phoenix, BC Thunderstorm, SS Big Daddy, BS Cordoba, Andromeda, The Traveler, Conquistador, Tortoise, Relentless, SSE Despot, HWSS Euphoria, BS Invader, HWSS Thunderbolt, HMS Galactica, Emissary, Rhinoceros, Dakota, Facade, Neutron, SS Zeus, ISS Loki, HMS Relentless, CS Royal, SSE Aquitaine, Firebrand, Maria, Crusher, The Gladiator, Patriot, HWSS Cain, BS Marchana, CS Virginia, STS Ambition, SS Phalanx, Stargazer, Behemoth, Hurricane, Actium, Trafalgar, CS Tortoise, BS Prennia, SSE Unity, BS Sunder, LWSS Twilight, Fudgy, Ashaton, Facade, Tranquility, Plaiedes, SC Phalanx, USS Verminus, HWSS Totale, LWSS Kryptoria, STS Thunder, Silent, Torment, Aquitaine, Oberon, Cromwell, BS Chimera, SS Elysium, BC Malta, USS Defiance, SS Pilgrim, Unicorn, Siberia, Valkyrie, Horizon, Marchana, SC Silent Watcher, ISS Firebrand, CS Escorial, ISS Pegasus, SC Janissary, Enterprise, Steel Aurora, Deimos, Eternity, Lifebringer, BS Priestess, USS Alice, HWSS Visitor, LWSS Avius, HMS Carnage, Virginia, Revenant, Titania, Europa, Mace, CS Experience, STS Shear Razor, LWSS Vera, STS Ravager, STS Lion, Condor, Mercenary, Duke, Inquisitor, Syracuse, ISS Arcadian, STS Tourist, BC Silent, BS Spartacus, STS Fade, Rhinoceros, Karnack, Peacock, Marduk, Emissary, SSE The Liberator, STS Spectrum, BC Muriela, SS Falcon, SS Angelica, Huntress, Retribution, Starhunter, Scorpio, Striker, ISS Aquitaine, HWSS Trenxal, STS Experience, SC Churchill, HMS Evolution, Crusher, Strike, Tourist, Harlegand, Deimos, SS Europa, SC Paramount, LWSS Oregon, STS Deinonychus, SC Orion"
            .Split(',');

            Random rnd = new Random();

            return names[rnd.Next(names.Length)].Trim();
        }
    }
}
