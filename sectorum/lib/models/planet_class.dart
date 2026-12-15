import 'package:sectorum/constants.dart';
import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';

class PlanetClassLevel {
  int levelNumber = 0;
  int daysToConstruct = 0;
  int colonists = 0;
  int fuel = 0;
  int organics = 0;
  int equipment = 0;

  PlanetClassLevel([String str = '']) {
    if (str.isNotEmpty) {
      List<String> arr = str.split(',');

      levelNumber = int.parse(arr[0]);
      daysToConstruct = int.parse(arr[1]);
      colonists = int.parse(arr[2]);
      fuel = int.parse(arr[3]);
      organics = int.parse(arr[4]);
      equipment = int.parse(arr[5]);
    }
  }

  static PlanetClassLevel fromJson(Map<String, dynamic> map) {
    PlanetClassLevel pcl = PlanetClassLevel();

    pcl.levelNumber = JsonUtil.getIntValue('levelNumber', map);
    pcl.daysToConstruct = JsonUtil.getIntValue('daysToConstruct', map);
    pcl.colonists = JsonUtil.getIntValue('colonists', map);
    pcl.fuel = JsonUtil.getIntValue('fuel', map);
    pcl.organics = JsonUtil.getIntValue('organics', map);
    pcl.equipment = JsonUtil.getIntValue('equipment', map);

    return pcl;
  }
}

class PlanetClass extends Entity {
  int planetClassID = 0; // unique for every planet class across galaxies
  int galaxyID = 0;
  String classKey = "";
  String className = "";
  String classDescription = "";
  int colonistsNeededForFuel = 0;
  int colonistsNeededForOrganics = 0;
  int colonistsNeededForEquipment = 0;
  int maxFuel = 0;
  int maxOrganics = 0;
  int maxEquipment = 0;
  int maxColonistsForFuel = 0;
  int maxColonistsForOrganics = 0;
  int maxColonistsForEquipment = 0;
  int maxColonists = 0; // the max for ALL colonists
  int maxFuelProduction = 0;
  int maxOrganicsProduction = 0;
  int maxEquipmentProduction = 0;
  int maxFighterProduction = 0;
  int fuelToMakeFighter = 0;
  int organicsToMakeFighter = 0;
  int equipmentToMakeFighter = 0;

  List<PlanetClassLevel> classLevels = [];

  static PlanetClass fromJson(Map<String, dynamic> map) {
    PlanetClass pc = PlanetClass();

    pc.planetClassID = JsonUtil.getIntValue('planetClassID', map);
    pc.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    pc.classKey = JsonUtil.getStringValue('classKey', map);
    pc.className = JsonUtil.getStringValue('className', map);
    pc.classDescription = JsonUtil.getStringValue('classDescription', map);
    pc.colonistsNeededForFuel = JsonUtil.getIntValue('colonistsNeededForFuel', map);
    pc.colonistsNeededForOrganics = JsonUtil.getIntValue('colonistsNeededForOrganics', map);
    pc.colonistsNeededForEquipment = JsonUtil.getIntValue('colonistsNeededForEquipment', map);
    pc.maxFuel = JsonUtil.getIntValue('maxFuel', map);
    pc.maxOrganics = JsonUtil.getIntValue('maxOrganics', map);
    pc.maxEquipment = JsonUtil.getIntValue('maxEquipment', map);
    pc.maxColonistsForFuel = JsonUtil.getIntValue('maxColonistsForFuel', map);
    pc.maxColonistsForOrganics = JsonUtil.getIntValue('maxColonistsForOrganics', map);
    pc.maxColonistsForEquipment = JsonUtil.getIntValue('maxColonistsForEquipment', map);
    pc.maxColonists = JsonUtil.getIntValue('maxColonists', map);
    pc.maxFuelProduction = JsonUtil.getIntValue('maxFuelProduction', map);
    pc.maxOrganicsProduction = JsonUtil.getIntValue('maxOrganicsProduction', map);
    pc.maxEquipmentProduction = JsonUtil.getIntValue('maxEquipmentProduction', map);
    pc.maxFighterProduction = JsonUtil.getIntValue('maxFighterProduction', map);
    pc.fuelToMakeFighter = JsonUtil.getIntValue('fuelToMakeFighter', map);
    pc.organicsToMakeFighter = JsonUtil.getIntValue('organicsToMakeFighter', map);
    pc.equipmentToMakeFighter = JsonUtil.getIntValue('equipmentToMakeFighter', map);

    dynamic dlist = map['classLevels'];

    for (dynamic d in dlist) {
      pc.classLevels.add(PlanetClassLevel.fromJson(d));
    }

    return pc;
  }

  PlanetClassLevel getPlanetClassLevel(int level) {
    for (PlanetClassLevel pcl in classLevels) {
      if (pcl.levelNumber == level) {
        return pcl;
      }
    }

    return PlanetClassLevel();
  }

  String get image => Constants.PLANET_CLASS_IMAGE_MAP.containsKey(classKey.toUpperCase()) ? 'assets/images/map/' + Constants.PLANET_CLASS_IMAGE_MAP[classKey.toUpperCase()]! : 'assets/images/map/classm.png';
}
