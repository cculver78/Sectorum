import 'dart:math';

class NameUtil {
  static final _random = Random();

  static final List<String> _maleNames = 'Alden Morwen, Beckett Thorne, Caspian Ulric, Daxton Vale, Emeric Wystan, Finnian Xylon, Granger Yorick, Hadrian Zephyr, Idris Aelfric, Jaxon Balthazar, Kaelan Cadmus, Landon Draven, Maddox Evander, Nolan Faelan, Orion Gavriel, Paxton Hadriel, Quinlan Icarus, Ronan Jareth, Stellan Kael, Tristan Lysander, Ulric Maddox, Varden Nero, Wystan Orion, Xylon Paxton, Yorick Quinlan, Zephyr Ronan, Lincoln Savoy, Nikos Zahra, Valen Vilchis, Hunter Buccheri, Gael Arleth, Glen Gammon, Orion Wyse, Nolan Kirk, Darwin Rosek, Roth Grippen, Boone Graydon, Wagner Hartjen, Hoyt Tian, Sterling Avant, Xander Gray, Trenton Harcrow, Piers Vanlith, Everett Ryant, Piers Hames, Uruk Burcham, Xander Haught, Halifax Avison, Seth O\'Heron, Hayden Madigan, Jordan Jackstadt, Verner Sabine, Cory Kinton, Uruk Alder, Benedict Dering, Cormac Morgan, Everett Vangelos, Halifax Esperon, Lenard Nicolau, Brom Vanlith, Artur Quintan, Taran Blackford, Boone Ghelfi, Matias Warwick, Issac Barrick, Avery Cantos, Archer Lavanchy, Bedwyr Kader, Orson Chalet, Nikos Sharpey, Anton Wyse, Reid Vanlith, Finlay Bucanan, Orion Faulknen, Dante Arleth, Dante Zechiel, Osric Stoyer, Ahren Melchor, Aidan Volante, Willian Ryen, Drake Alegre, Monte Jackstadt, Fafnir Alcantar, Ian Avant, Liam Toten, Raphael Hyden, Harper Dituri, Valen Kerensky, Marten Smith, Gael Smith, Hayden Galven, Dylan Wakeman, Kynon Kader, Marten Alder, Garrison Callahan, Brodric Diseth'
      .split(',')
      .map((s) => s.trim())
      .toList();

  static final List<String> _femaleNames = 'Aria Blythe, Brielle Cadence, Callista Delphine, Delilah Evangeline, Elodie Faye, Freya Giselle, Gwendolyn Hazel, Harper Isolde, Isla Juliette, Jocelyn Kiera, Katarina Liora, Lillian Maeve, Mabel Niamh, Noelle Ophelia, Octavia Penelope, Phoebe Quinlan, Quinn Rhiannon, Rosalie Seraphina, Serenity Thalia, Thea Una, Una Vivienne, Victoria Willow, Wren Xanthe, Xena Yasmine, Yara Zinnia, Nyx Kiani, Jade Alegre, Deidre Weyer, Allyson Smith, Caitlan Albach, Jinny Bowdoin, Artemis Hewett, Tessa Cedeno, Elsy Winakker, Aisha Hammacher, Iria Tindal, Melina Sarratt, Zarah Chalem, Fiona Corwin, Winona Avison, Heather Wynter, Camden Phillips, Delphine Volante, Lexi Erikson, Bryana Vanlaere, Eloise Ocano, Chloe Madi, Elsa Ghelfi, Xylona Tian, Kylie Wyrick, Minerva Alken, Cayla Faulknen, Joie Yueh, Selene Nicolau, Heather Vanlaere, Quela Lavigne, Allyson Rhyne, Zelda Morgan, Eveyln Konicek, Yana Machesky, Elsa Paulsen, Diana Steiger, Chloe Winslett, Minerva Kole, Chloe Nesheim, Thalia Vasser, Trinity Vanlith, Jocasta Bancroft, Yvone Carrick, Sigun Verrill, Regine Buccheri, Yasmin Zahra, Karina Cayne, Talulah Iavarone, Ariana Melchor, Peregrine Barrick, Nyssa Albach, Kylie Machesky, Bryana Reade, Peregrine Faulknen, Tessa Woldt, Tessa Vanlaere, Kirsten Hartjen, Varina Kinnear, Hilde Tower, Windy Melchor, Hilde Meagor, Iria Foxwell, Selene Quintan, Jade Flanigan, Heather Carrick, Deidre Harcrow, Mieke Drayton, Portia Llewellyn, Necole Sharpey'
      .split(',')
      .map((s) => s.trim())
      .toList();

  static final List<String> _shipNames = 'Courage, Artemis, Seleucia, Aquitaine, The Traveler, BS Inferno, BS Nightingale, USS Trident, LWSS The Vagabond, LWSS Victoria, Event Horizon, Trident, Chronos, Seraphim, Badger, CS Cataphract, CS Caelestis, HWSS Marchana, STS Goliath, HMS Destiny, Big Momma, Termite, Twilight, Montgomery, Stormfalcon, SSE Trinity, SSE Cataphract, HWSS Shooting Star, ISS Goliath, STS Diplomat, Scythe, Rascal, Stargazer, Chimera, Millenium, ISS Carbonaria, CS Trailblazer, CS Wildcat, HWSS Tyrant, HWSS Battlestar, Determination, Reliant, New World, Avadora, Argonaut, HWSS Pelican, SSE Phoenix, BC Thunderstorm, SS Big Daddy, BS Cordoba, Andromeda, The Traveler, Conquistador, Tortoise, Relentless, SSE Despot, HWSS Euphoria, BS Invader, HWSS Thunderbolt, HMS Galactica, Emissary, Rhinoceros, Dakota, Facade, Neutron, SS Zeus, ISS Loki, HMS Relentless, CS Royal, SSE Aquitaine, Firebrand, Maria, Crusher, The Gladiator, Patriot, HWSS Cain, BS Marchana, CS Virginia, STS Ambition, SS Phalanx, Stargazer, Behemoth, Hurricane, Actium, Trafalgar, CS Tortoise, BS Prennia, SSE Unity, BS Sunder, LWSS Twilight, Fudgy, Ashaton, Facade, Tranquility, Plaiedes, SC Phalanx, USS Verminus, HWSS Totale, LWSS Kryptoria, STS Thunder, Silent, Torment, Aquitaine, Oberon, Cromwell, BS Chimera, SS Elysium, BC Malta, USS Defiance, SS Pilgrim, Unicorn, Siberia, Valkyrie, Horizon, Marchana, SC Silent Watcher, ISS Firebrand, CS Escorial, ISS Pegasus, SC Janissary, Enterprise, Steel Aurora, Deimos, Eternity, Lifebringer, BS Priestess, USS Alice, HWSS Visitor, LWSS Avius, HMS Carnage, Virginia, Revenant, Titania, Europa, Mace, CS Experience, STS Shear Razor, LWSS Vera, STS Ravager, STS Lion, Condor, Mercenary, Duke, Inquisitor, Syracuse, ISS Arcadian, STS Tourist, BC Silent, BS Spartacus, STS Fade, Rhinoceros, Karnack, Peacock, Marduk, Emissary, SSE The Liberator, STS Spectrum, BC Muriela, SS Falcon, SS Angelica, Huntress, Retribution, Starhunter, Scorpio, Striker, ISS Aquitaine, HWSS Trenxal, STS Experience, SC Churchill, HMS Evolution, Crusher, Strike, Tourist, Harlegand, Deimos, SS Europa, SC Paramount, LWSS Oregon, STS Deinonychus, SC Orion'
      .split(',')
      .map((s) => s.trim())
      .toList();

  static final List<String> _galaxyNames = 'Andromeda, Stardust, Astrora, Phoenix, Lyra, Seraphina, Lyrics, Astronoid, Astrafire, Celestria, Galaxaris, Celestia, Astronoid, Novastralis, Nebulosia, Hyperia, Serenalia, Nebulus, Astera, Nebula Nova, Lunastra, Astralis, Andromeda, Stellar, Cosmosia, Astronimbus, Orionis Prime, Stellaris, Draco, Orionis, Solara Prime, Nebula Nova, Nebula, Compare, Phoenixia, Nebulus Maximus, Galactica, Stella Nova, Lunaris Prime, Celestine, Nebulosa, Compare, Supernova, Galaxiora, Nebulonix, Stellara, Orionix, Astralux, Nebulight, Galaxion, Celestix, Starluna, Astranova, Nebulora, Galaxara, Stellarix, Orionova, Astralara, Nebulix, Galaxionis, Celestara, Starionix, Lunastara, Astralix, Nebulora, Galaxionova, Stellarara, Orionixis, Astraluna, Nebulonova, Galaxara, Stellarixis, Orionara'
      .split(',')
      .map((s) => s.trim())
      .toList();

  static String getRandomName([String race = '']) {
    return _random.nextBool() ? getMaleName(race) : getFemaleName(race);
  }

  static String getMaleName([String race = '']) {
    final firstEntry = _maleNames[_random.nextInt(_maleNames.length)];
    final lastEntry = _maleNames[_random.nextInt(_maleNames.length)];

    final firstName = firstEntry.split(' ')[0];
    final lastName = lastEntry.split(' ')[1];

    return '$firstName $lastName';
  }

  static String getFemaleName([String race = '']) {
    final firstEntry = _femaleNames[_random.nextInt(_femaleNames.length)];
    final lastEntry = _femaleNames[_random.nextInt(_femaleNames.length)];

    final firstName = firstEntry.split(' ')[0];
    final lastName = lastEntry.split(' ')[1];

    return '$firstName $lastName';
  }

  static String getShipName() {
    return _shipNames[_random.nextInt(_shipNames.length)];
  }

  static String getGalaxyName() {
    return _galaxyNames[_random.nextInt(_galaxyNames.length)];
  }
}
