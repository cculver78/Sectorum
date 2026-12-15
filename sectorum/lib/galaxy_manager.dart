import 'dart:convert';

import 'package:flame/extensions.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/bounty.dart';
import 'package:sectorum/models/email.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/message.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/planet_class.dart';
import 'package:sectorum/models/pve_contract.dart';
import 'package:sectorum/models/pve_corporation_objective.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/server.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/utils/ifile_util.dart';
import 'package:sectorum/utils/name_util.dart';

class GalaxyManager {
  late SectorumApp app;
  Map<int, Galaxy>? galaxies;
  List<Galaxy> galaxyNames = [];
  bool loadingGalaxy = false;
  bool loadingGalaxies = false;
  bool creatingGalaxy = false;
  bool runningBigBang = false;
  bool joiningGalaxy = false;
  bool resettingGalaxy = false;

  dynamic runningProcessArg = 0;

  GalaxyManager(this.app);

  void resetGalaxyManager() {
    galaxies = null;
    galaxyNames = [];
    loadingGalaxy = false;
    loadingGalaxies = false;
    creatingGalaxy = false;
    runningBigBang = false;
    joiningGalaxy = false;
    resettingGalaxy = false;

    runningProcessArg = 0;
  }

  bool isLoggedOut(String result) {
    if (result == '-12345') {
      app.sendLogOutMessage();
      return true;
    }

    if (result == 'INTERNET CONNECTION PROBABLY UNAVAILABLE') {
      app.showFlushbarMessage('UNABLE TO COMPLETE TRANSACTION. SERVER MAY BE DOWN.');
      //return true;
    }

    return false;
  }

  // ================================================
  // SERVER
  // ================================================

  Future getGalaxyLogMessages(int galaxyID, int lastMessageSeen, int playerID, Function(String) callbackFn) async {
    await Server.runCommand('getgalaxylogmessages', galaxyID, lastMessageSeen, playerID, (result) {
      callbackFn(result);
    });
  }

  Future resetPassword(String loginID, String securityAnswer, String newPassword, Function(String) callbackFn) async {
    await Server.runCommand('resetpassword', loginID, securityAnswer, newPassword, (result) {
      callbackFn(result);
    });
  }

  Future changeLoginID(String oldLoginID, String securityAnswer, String newLoginID, Function(String) callbackFn) async {
    await Server.runCommand('changeloginid', oldLoginID, securityAnswer, newLoginID, (result) {
      callbackFn(result);
    });
  }

  Future<String> getServerVersion() async {
    return await Server.runCommand('getserverversion');
  }

  void getFeedback(Function(String) callbackFn) {
    Server.runCommand('getfeedback', (result) {
      callbackFn(result);
    });
  }

  void deleteFeedback(int feedbackID, Function(String) callbackFn) {
    Server.runCommand('deletefeedback', feedbackID, (result) {
      callbackFn(result);
    });
  }

  Future<String> getSeedForLoginID(String loginID) async {
    return await Server.runCommand('getseedforloginid', loginID);
  }

  Future<String> getSeedAndSecurityQuestionForLoginID(String loginID) async {
    return await Server.runCommand('getseedandsecurityquestionforloginid', loginID);
  }

  Future<String> validateSecurityQuestionResponseForLoginID(String loginID, String securityQuestionResponse) async {
    return await Server.runCommand('validatesecurityquestionresponseforloginid', loginID, securityQuestionResponse);
  }

  Future resetForgottenPassword(String loginID, String securityAnswer, String newPassword, Function(String) callbackFn) async {
    await Server.runCommand('resetforgottenpassword', loginID, securityAnswer, newPassword, (result) {
      callbackFn(result);
    });
  }

  Future requestPasswordResetEmail(String loginID, Function(String) callbackFn) async {
    await Server.runCommand('requestpasswordresetemail', loginID, (result) {
      callbackFn(result);
    });
  }

  Future getErrorLog(String startDate, String endDate, Function(String) callbackFn) async {
    await Server.runCommand('geterrorlog', startDate, endDate, (result) {
      callbackFn(result);
    });
  }

  Future updateServerStatus(bool locked, bool closed, String textMessage, String alertMessage, Function(String) callbackFn) async {
    await Server.postCommand('updateserverstatus', locked ? 1 : 0, closed ? 1 : 0, textMessage, alertMessage, (result) {
      callbackFn(result);
    });
  }

  Future<String> getServerStatus() async {
    return await Server.runCommand('getserverstatus');
  }

  Future runSQL(String sql, Function(String) callbackFn) async {
    await Server.postCommand('runsql', sql, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // GALAXY
  // ================================================

  Galaxy? getGalaxy(int galaxyID) {
    if (galaxies != null && galaxies!.containsKey(galaxyID)) {
      return galaxies![galaxyID]!;
    } else {
      return null;
    }
  }

  Future<Galaxy> reloadGalaxy(int galaxyID, bool loadWithProperties, String saveToFileName) async {
    Galaxy galaxy = Galaxy();

    String json = await Server.runCommand('getgalaxy', galaxyID, loadWithProperties ? 1 : 0);

    if (isLoggedOut(json)) {
      return Galaxy();
    }

    if (json != ProtocolCodes.FAILURE) {
      dynamic d = jsonDecode(json);
      galaxy = Galaxy.fromJson(d);

      if (galaxies == null) {
        galaxies = {};
      }

      if (galaxy.properties.isEmpty && galaxies!.containsKey(galaxyID)) {
        galaxy.properties = Map.from(galaxies![galaxyID]!.properties);
        galaxy.propertyTypes = Map.from(galaxies![galaxyID]!.propertyTypes);
      }

      galaxies![galaxyID] = galaxy;

      if (saveToFileName.isNotEmpty) {
        SectorumApp.instance.getFileUtil().saveFile(saveToFileName, json);
      }
    }

    return galaxy;
  }

  Future<Galaxy> getGalaxyFromFile(String fileName) async {
    String json = await SectorumApp.instance.getFileUtil().readFile(fileName);

    if (json.isNotEmpty) {
      dynamic map = jsonDecode(json);

      Galaxy galaxy = Galaxy.fromJson(map);

      return galaxy;
    } else {
      return Galaxy();
    }
  }

  Future loadGalaxies() async {
    if (galaxies == null) {
      loadingGalaxies = true;

      String json = await Server.runCommand('getgalaxies');

      if (isLoggedOut(json)) {
        return;
      }

      if (json != ProtocolCodes.FAILURE) {
        List<dynamic> list = jsonDecode(json);

        galaxies = {};

        for (var d in list) {
          Galaxy g = Galaxy.fromJson(d);
          galaxies![g.galaxyID] = g;
        }
      } else {
        galaxies = {};
      }

      loadingGalaxies = false;

      app.notifier.rebuildAll();
    }

    return galaxies;
  }

  Future getGalaxyNames([bool forceRefresh = false]) async {
    if (galaxyNames.isEmpty || forceRefresh) {
      loadingGalaxies = true;

      String json = await Server.runCommand('getgalaxynames');

      if (json == 'INTERNET CONNECTION PROBABLY UNAVAILABLE' || json == ProtocolCodes.FAILURE) {
        Future.delayed(Duration(milliseconds: 1000), () {
          getGalaxyNames();
        });
        return;
      }

      galaxyNames.clear();

      if (isLoggedOut(json)) {
        return;
      }

      if (json != ProtocolCodes.FAILURE) {
        List<dynamic> list = jsonDecode(json);

        for (var d in list) {
          Galaxy g = Galaxy.fromJson(d);
          galaxyNames.add(g);
        }

        if (galaxyNames.isNotEmpty) {
          cleanOldData();
        }
      }

      loadingGalaxies = false;

      app.notifier.rebuildAll();
    }
  }

  Future cleanOldData() async {
    if (galaxyNames.isEmpty) {
      return;
    }

    List<String> allowedFiles = ['session.json', 'settings.json'];

    String versionSuffix = '_' + Constants.APP_VERSION.replaceAll('.', '_');
    for (Galaxy galaxy in galaxyNames) {
      allowedFiles.add('sectorum_gx' + galaxy.galaxyID.toString() + '_' + galaxy.dataVersion.toString() + versionSuffix + '.json');
      allowedFiles.add('sectorum_gx' + galaxy.galaxyID.toString() + '_' + galaxy.dataVersion.toString() + versionSuffix + '_shipclasses.json');
      allowedFiles.add('sectorum_gx' + galaxy.galaxyID.toString() + '_' + galaxy.dataVersion.toString() + versionSuffix + '_planetclasses.json');
      allowedFiles.add('sectorum_gx' + galaxy.galaxyID.toString() + '_' + galaxy.dataVersion.toString() + versionSuffix + '_alienclasses.json');
      allowedFiles.add('sectorum_gx' + galaxy.galaxyID.toString() + '_vsd.json');
    }

    IFileUtil fileUtil = app.getFileUtil();

    List<String> files = await fileUtil.getAppDataFileNames();

    for (String fname in files) {
      if (!allowedFiles.contains(fname)) {
        await fileUtil.deleteFile(fname);
      }
    }
  }

  Future createGalaxy() async {
    creatingGalaxy = true;

    String result = await Server.runCommand('creategalaxy', NameUtil.getGalaxyName());

    galaxies = null;
    creatingGalaxy = false;

    if (isLoggedOut(result)) {
      return result;
    }

    getGalaxyNames(true);

    app.notifier.rebuildHomeScreen();
  }

  Future runBigBang(int galaxyID, Function callbackFn) async {
    runningBigBang = true;
    runningProcessArg = galaxyID;

    await Server.runCommand('runbigbang', galaxyID.toString(), (result) {
      galaxies = null;
      runningBigBang = false;
      runningProcessArg = 0;

      if (result == '-12345') {
        app.sendLogOutMessage();
        return;
      }

      getGalaxyNames(true);

      callbackFn();
    });
  }

  Future resetGalaxy(int galaxyID, Function callbackFn) async {
    resettingGalaxy = true;
    runningProcessArg = galaxyID;

    await Server.runCommand('resetgalaxy', galaxyID.toString(), (result) async {
      galaxies = null;

      await getGalaxyNames(true);

      resettingGalaxy = false;
      runningProcessArg = 0;

      callbackFn();
    });
  }

  Future deleteGalaxy(int galaxyID, Function(String) callbackFn) async {
    resettingGalaxy = true;
    runningProcessArg = galaxyID;

    await Server.runCommand('deletegalaxy', galaxyID.toString(), (result) async {
      galaxies = null;

      await getGalaxyNames(true);

      resettingGalaxy = false;
      runningProcessArg = 0;

      callbackFn(result);
    });
  }

  Future validateGalaxyPassword(int galaxyID, String password, Function(String) callbackFn) async {
    await Server.postCommand('validategalaxypassword', galaxyID, password, (result) {
      callbackFn(result);
    });
  }

  Future<String> updatePrivateGalaxyPassword(int galaxyID, String password) async {
    return await Server.postCommand('updateprivategalaxypassword', galaxyID, password);
  }

  Future activateGalaxy(int galaxyID, Function callbackFn) async {
    await Server.runCommand('activategalaxy', galaxyID.toString(), (result) {
      galaxies = null;
      runningBigBang = false;
      runningProcessArg = 0;

      if (result == '-12345') {
        app.sendLogOutMessage();
        return;
      }

      getGalaxyNames(true);

      callbackFn();
    });
  }

  Future joinGalaxy(int galaxyID, String playerName, String shipName, String password, String originStory, Function(String) callbackFn) async {
    joiningGalaxy = true;

    String result = await Server.postCommand('joingalaxy', galaxyID, playerName + Constants.TW_SEPARATOR + playerName, shipName, password, originStory);

    joiningGalaxy = false;

    if (isLoggedOut(result)) {
      return;
    }

    if (result == 'SUCCESS') {
      app.user.galaxies.add(galaxyID);
      app.notifier.rebuildHomeScreen();

      callbackFn(result);
    } else {
      callbackFn(result);
    }
  }

  Future<Player> getPlayer(int galaxyID) async {
    String json = await Server.runCommand('getplayer', galaxyID);

    if (isLoggedOut(json)) {
      return Player();
    }

    if (json != ProtocolCodes.FAILURE) {
      var map = jsonDecode(json);

      Player p = Player.fromJson(map);

      return p;
    } else {
      return Player();
    }
  }

  Future clearPlayerArrivalMessage(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('clearplayerarrivalmessage', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future setPlayerName(int galaxyID, String playerName, Function(String) callbackFn) async {
    await Server.postCommand('setplayername', galaxyID, playerName, (result) {
      callbackFn(result);
    });
  }

  Future executeAdminDebugMenuCommand(int galaxyID, int shipID, int sectorNumber, String debugCommand, String data, Function(String) callbackFn) async {
    await Server.runCommand('eadmc', galaxyID, shipID, sectorNumber, debugCommand, data, (result) {
      callbackFn(result);
    });
  }

  Future updateGalaxy(int galaxyID, String data, Function(String) callbackFn) async {
    await Server.postCommand('updategalaxy', data, (result) {
      callbackFn(result);
    });
  }

  Future<Map<String, ShipClass>> getShipClasses(int galaxyID, String saveToFileName) async {
    String json = await Server.runCommand('getshipclasses', galaxyID);

    if (isLoggedOut(json)) {
      return {};
    }

    if (json != ProtocolCodes.FAILURE) {
      dynamic map = jsonDecode(json);

      Map<String, ShipClass> shipClasses = {};

      for (String key in map.keys) {
        dynamic d = map[key]!;

        shipClasses[key] = ShipClass.fromJson(d);
      }

      if (saveToFileName.isNotEmpty) {
        SectorumApp.instance.getFileUtil().saveFile(saveToFileName, json);
      }

      return shipClasses;
    } else {
      return {};
    }
  }

  Future<Map<String, ShipClass>> getShipClassesFromFile(String fileName) async {
    String json = await SectorumApp.instance.getFileUtil().readFile(fileName);

    if (json.isNotEmpty) {
      dynamic map = jsonDecode(json);

      Map<String, ShipClass> shipClasses = {};

      for (String key in map.keys) {
        dynamic d = map[key]!;

        shipClasses[key] = ShipClass.fromJson(d);
      }

      return shipClasses;
    } else {
      return {};
    }
  }

  Future<Map<String, PlanetClass>> getPlanetClasses(int galaxyID, String saveToFileName) async {
    String json = await Server.runCommand('getplanetclasses', galaxyID);

    if (isLoggedOut(json)) {
      return {};
    }

    if (json != ProtocolCodes.FAILURE) {
      dynamic map = jsonDecode(json);

      Map<String, PlanetClass> planetClasses = {};

      for (String key in map.keys) {
        dynamic d = map[key]!;

        planetClasses[key] = PlanetClass.fromJson(d);
      }

      if (saveToFileName.isNotEmpty) {
        SectorumApp.instance.getFileUtil().saveFile(saveToFileName, json);
      }

      return planetClasses;
    } else {
      return {};
    }
  }

  Future<Map<String, PlanetClass>> getPlanetClassesFromFile(String fileName) async {
    String json = await SectorumApp.instance.getFileUtil().readFile(fileName);

    if (json.isNotEmpty) {
      dynamic map = jsonDecode(json);

      Map<String, PlanetClass> planetClasses = {};

      for (String key in map.keys) {
        dynamic d = map[key]!;

        planetClasses[key] = PlanetClass.fromJson(d);
      }

      return planetClasses;
    } else {
      return {};
    }
  }

  Future clearPlayerMessages(int galaxyID, int playerID) async {
    await Server.runCommand('clearplayermessages', galaxyID, playerID);
  }

  Future clearGalaxyCache(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('cleargalaxycache', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future getPlayerMessages(int galaxyID, int playerID, Function(String) callbackFn) async {
    await Server.runCommand('getplayermessages', galaxyID, playerID, (result) {
      callbackFn(result);
    });
  }

  Future<String> checkExturn(int galaxyID) async {
    try {
      String result = await Server.runCommand('checkexturn');
      return result;
    } catch (ex) {
      app.log('ERROR CHECKING EXTURN: ' + ex.toString());
      return 'Error checking exturn: ' + ex.toString();
    }
  }

  Future runExturn(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('runexturn', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future getActivePlayerData(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getactiveplayerdata', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future logRoadmapVote(String topic, Function(String) callbackFn) async {
    await Server.postCommand('logroadmapvote', topic, (result) {
      callbackFn(result);
    });
  }

  Future getRoadmapVotes(Function(String) callbackFn) async {
    await Server.runCommand('getroadmapvotes', (result) {
      callbackFn(result);
    });
  }

  Future postFeedback(int galaxyID, String feedback, Function(String) callbackFn) async {
    await Server.postCommand('postfeedback', galaxyID, feedback, (result) {
      callbackFn(result);
    });
  }

  Future playerLaunchedGalaxy(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('playerlaunchedgalaxy', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future playerLeftGalaxy(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('playerleftgalaxy', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future searchGalaxyLog(int galaxyID, String dateString, String displayType, Function(String) callbackFn) async {
    await Server.postCommand('searchgalaxylog', galaxyID, dateString, displayType, (result) {
      callbackFn(result);
    });
  }

  Future newsSinceLastLogin(int galaxyID, Function(String) callbackFn) async {
    await Server.postCommand('newssincelastlogin', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future updateGalaxyStatus(int galaxyID, bool locked, bool closed, String textMessage, String staticAlert, Function(String) callbackFn) async {
    await Server.postCommand('updategalaxystatus', galaxyID, locked ? 1 : 0, closed ? 1 : 0, textMessage, staticAlert, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // SECTOR
  // ================================================

  Future getCorpFightersAndMines(int galaxyID, int playerID, int corporationID, Function(String) callbackFn) async {
    await Server.postCommand('getcorpfightersandmines', galaxyID, playerID, corporationID, (result) {
      callbackFn(result);
    });
  }

  Future<Sector> getSector(int galaxyID, int sectorNumber) async {
    String json = await Server.runCommand('getsector', galaxyID, sectorNumber);

    if (isLoggedOut(json)) {
      return Sector.empty;
    }

    if (json != ProtocolCodes.FAILURE) {
      var d = jsonDecode(json);

      return Sector.fromJson(d);
    } else {
      return Sector.empty;
    }
  }

  Future<List<Ship>> getShipsInSector(int galaxyID, int sectorNumber, bool includeShipsAtPort, bool includeShipsOnPlanets, bool includeShipsInSpace) async {
    String json = await Server.runCommand('getshipsinsector', galaxyID, sectorNumber, includeShipsAtPort ? 1 : 0, includeShipsOnPlanets ? 1 : 0, includeShipsInSpace ? 1 : 0);

    if (isLoggedOut(json)) {
      return [];
    }

    if (json != ProtocolCodes.FAILURE) {
      var list = jsonDecode(json);

      List<Ship> ships = [];

      for (dynamic d in list) {
        Ship ship = Ship.fromJson(d);

        if (SectorumApp.instance.game.player.currentShip.hasInventory('artifactVoltaicStone')) {
          ship.scanned = true;
        }

        ships.add(ship);
      }

      return ships;
    } else {
      return [];
    }
  }

  Future<Ship> getShipInSector(int galaxyID, int sectorNumber, int shipID) async {
    String json = await Server.runCommand('getshipinsector', galaxyID, sectorNumber, shipID);

    if (isLoggedOut(json)) {
      return Ship();
    }

    if (json != ProtocolCodes.FAILURE) {
      var map = jsonDecode(json);

      return Ship.fromJson(map);
    } else {
      return Ship();
    }
  }

  Future doesPlayerHaveFighterBeaconInSector(int galaxyID, int sectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('doesplayerhavefighterbeaconinsector', galaxyID, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future doesPlayerHaveWormDriveBeaconInSector(int galaxyID, int sectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('doesplayerhavewormdrivebeaconinsector', galaxyID, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future getShortestPath(int galaxyID, int startSector, int endSector, bool hasQuantumTunneler, Function(String) callbackFn, {bool allowRedSectors = false}) async {
    await Server.runCommand('getshortestpath', galaxyID, startSector, endSector, hasQuantumTunneler ? 1 : 0, allowRedSectors ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future saveMapNote(int mapNoteID, int galaxyID, int sectorNumber, bool goodSector, bool warningSector, bool badSector, String notes, Function(String) callbackFn) async {
    await Server.postCommand('savemapnote', mapNoteID, galaxyID, sectorNumber, goodSector ? 1 : 0, warningSector ? 1 : 0, badSector ? 1 : 0, notes, (result) {
      callbackFn(result);
    });
  }

  Future deleteMapNote(int mapNoteID, int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('deletemapnote', mapNoteID, galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future getMapNotes(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getmapnotes', galaxyID, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // PLAYER
  // ================================================

  Future deductTurnsFromPlayer(int galaxyID, int turns, Function(String) callbackFn) async {
    await Server.runCommand('deductturnsfromplayer', galaxyID, turns, (result) {
      callbackFn(result);
    });
  }

  Future addEventToPlayer(int galaxyID, String evt, Function(String) callbackFn) async {
    await Server.runCommand('addeventtoplayer', galaxyID, evt, (result) {
      callbackFn(result);
    });
  }

  Future assumePlayer(int galaxyID, String userLoginID, Function(String) callbackFn) async {
    await Server.runCommand('apl', galaxyID, userLoginID, (result) {
      callbackFn(result);
    });
  }

  Future getPortsOwnedByPlayer(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getportsownedbyplayer', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future reRegisterName(int galaxyID, int shipID, String newName, Function(String) callbackFn) async {
    await Server.postCommand('reregistername', galaxyID, shipID, newName, (result) {
      callbackFn(result);
    });
  }

  Future getPlayerFightersAndMines(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getplayerfightersandmines', galaxyID, (result) {
      callbackFn(result);
    });
  }

  void setTipPreference(int galaxyID, bool showTips, Function(String) callbackFn) {
    Server.runCommand('settippreference', galaxyID, showTips ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future redeemUnionVoucher(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('redeemunionvoucher', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future getHoloPrediction(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getholoprediction', galaxyID, (result) {
      callbackFn(result);
    });
  }


  Future getPlayerList(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getplayerlist', galaxyID, (result) {
      if (result != null) {
        List<Player> players = [];

        var list = jsonDecode(result);

        for (dynamic d in list) {
          players.add(Player.fromJson(d));
        }

        players.removeWhere((p) => p.npc);

        players.sort((p1, p2) => p1.playerName.compareTo(p2.playerName));

        app.game.completedAchievementsCount = 0;
        for (Player p in players) {
          app.game.completedAchievementsCount += p.achievementsCount;
        }

        app.game.allPlayers = players;
      }

      callbackFn(result);
    });
  }

  Future getActivePlayerList(int galaxyID, Function(String) callbackFn) async {
    Server.runCommand('getactiveplayerlist', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future<String> getVisitedSectorData(int galaxyID) async {
    return await Server.runCommand('getvisitedsectordata', galaxyID);
  }

  Future<String> getPlayerKnownObjectives(int galaxyID) async {
    return await Server.runCommand('getplayerknownobjectives', galaxyID);
  }

  Future getUpdatedExperienceAndAlignment(int galaxyID, [Function(String)? callbackFn]) async {
    await Server.runCommand('getupdatedexperienceandalignment', galaxyID, (result) {
      if (result != ProtocolCodes.FAILURE) {
        app.game.player.experience = int.parse(result.split('|')[0]);
        app.game.player.alignment = int.parse(result.split('|')[1]);
        app.game.player.turnsLeft = int.parse(result.split('|')[2]);

        if (callbackFn != null) {
          callbackFn(result);
        }
      }
    });
  }

  void startCasinoGame(int galaxyID, String game, int wager, Function(String) callbackFn) {
    Server.postCommand('startcasinogame', galaxyID, game, wager, (result) {
      callbackFn(result);
    });
  }

  void saveCasinoGameData(int galaxyID, String game, String data, Function(String) callbackFn) {
    Server.postCommand('savecasinogamedata', galaxyID, game, data, (result) {
      callbackFn(result);
    });
  }

  void playerEndsCasinoGame(int galaxyID, int shipID, String game, int creditsWon, Function(String) callbackFn) {
    Server.postCommand('playerendscasinogame', galaxyID, shipID, game, creditsWon, (result) {
      callbackFn(result);
    });
  }

  void getPlayerPlanets(int galaxyID, Function(String) callbackFn) {
    Server.runCommand('getplayerplanets', galaxyID, (result) {
      callbackFn(result);
    });
  }

  void saveAdventureReward(int galaxyID, int playerID, int shipID, String reward, int quantity, Function(String) callbackFn) {
    Server.runCommand('saveadventurereward', galaxyID, playerID, shipID, reward, quantity, (result) {
      callbackFn(result);
    });
  }

  void goOnAdventure(int galaxyID, int shipID, int sectorNumber, bool navHazAdventure, Function(String) callbackFn) {
    Server.runCommand('goonadventure', galaxyID, shipID, sectorNumber, navHazAdventure ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future getQuestsForPlayer(int galaxyID, int playerID, Function(String) callbackFn) async {
    await Server.runCommand('getquestsforplayer', galaxyID, playerID, (result) {
      callbackFn(result);
    });
  }

  Future deleteQuestByID(int galaxyID, int playerID, int questID, Function(String) callbackFn) async {
    await Server.runCommand('deletequestbyid', galaxyID, playerID, questID, (result) {
      callbackFn(result);
    });
  }

  Future changeActiveQuest(int galaxyID, int playerID, int questID, Function(String) callbackFn) async {
    await Server.runCommand('changeactivequest', galaxyID, playerID, questID, (result) {
      callbackFn(result);
    });
  }

  Future assignNewQuest(int galaxyID, int playerID, String questName, Function(String) callbackFn) async {
    await Server.runCommand('assignnewquest', galaxyID, playerID, questName, (result) {
      callbackFn(result);
    });
  }

  void acceptQuest(int galaxyID, int questID, Function(String) callbackFn) {
    Server.runCommand('acceptquest', galaxyID, questID, (result) {
      callbackFn(result);
    });
  }

  void updateQuestData(int galaxyID, int questID, String questData, Function(String) callbackFn) {
    Server.postCommand('updatequestdata', galaxyID, questID, questData, (result) {
      callbackFn(result);
    });
  }

  Future evaluateQuests(int galaxyID, int playerID, Function(String) callbackFn) async {
    await Server.runCommand('evaluatequests', galaxyID, playerID, (result) {
      callbackFn(result);
    });
  }

  Future rewardQuest(int galaxyID, int questID, Function(String) callbackFn) async {
    await Server.runCommand('rewardquest', galaxyID, questID, (result) {
      callbackFn(result);
    });
  }

  Future revivePlayer(int galaxyID, int playerIDOverride, Function(String) callbackFn) async {
    await Server.runCommand('rvp', galaxyID, playerIDOverride, (result) {
      callbackFn(result);
    });
  }

  Future rezPlayer(int galaxyID, String playerName, Function(String) callbackFn) async {
    await Server.runCommand('rzp', galaxyID, playerName, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // CORPORATION
  // ================================================

  Future getCorporationsList(int galaxyID, Function(String) callbackFn) async {
    await Server.postCommand('getcorporationslist', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future formCorporation(int galaxyID, String name, Function(String) callbackFn) async {
    await Server.postCommand('formcorporation', galaxyID, name, (result) {
      callbackFn(result);
    });
  }

  Future sendShareholderInvite(int galaxyID, int corporationID, String playerInvited, Function(String) callbackFn) async {
    await Server.postCommand('sendshareholderinvite', galaxyID, corporationID, playerInvited, (result) {
      callbackFn(result);
    });
  }

  Future getPlayerShareholderInvites(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getplayershareholderinvites', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future answerShareholderInvite(int galaxyID, int corporationID, bool accept, Function(String) callbackFn) async {
    await Server.runCommand('answershareholderinvite', galaxyID, corporationID, accept ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future clearShareholderInvite(int galaxyID, int corporationID, String inviteToClear, Function(String) callbackFn) async {
    await Server.postCommand('clearshareholderinvite', galaxyID, corporationID, inviteToClear, (result) {
      callbackFn(result);
    });
  }

  Future leaveCorporation(int galaxyID, int corporationID, int leavingPlayerID, Function(String) callbackFn) async {
    await Server.runCommand('leavecorporation', galaxyID, corporationID, leavingPlayerID, (result) {
      callbackFn(result);
    });
  }

  Future getCorporationMembers(int galaxyID, int corporationID, Function(String) callbackFn) async {
    await Server.runCommand('getcorporationmembers', galaxyID, corporationID, (result) {
      callbackFn(result);
    });
  }

  Future getCorporationPlanets(int galaxyID, int corporationID, Function(String) callbackFn) async {
    await Server.runCommand('getcorporationplanets', galaxyID, corporationID, (result) {
      callbackFn(result);
    });
  }

  Future electNewCeo(int galaxyID, int corporationID, int newCeoPlayerID, Function(String) callbackFn) async {
    await Server.runCommand('electnewceo', galaxyID, corporationID, newCeoPlayerID, (result) {
      callbackFn(result);
    });
  }

  Future dissolveCorporation(int galaxyID, int corporationID, Function(String) callbackFn) async {
    await Server.runCommand('dissolvecorporation', galaxyID, corporationID, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // PLANET
  // ================================================

  Future movePlanetAndShipsOnPlanet(int galaxyID, int planetID, int currentSector, int destinationSector, int fuelCost, int turnsNeeded, Function(String) callbackFn) async {
    await Server.runCommand('moveplanetandshipsonplanet', galaxyID, planetID, currentSector, destinationSector, fuelCost, turnsNeeded, (result) {
      callbackFn(result);
    });
  }

  Future toggleTractorBeam(int galaxyID, int sectorNumber, int planetID, String tractorBeamMode, Function(String) callbackFn) async {
    await Server.runCommand('toggletractorbeam', galaxyID, sectorNumber, planetID, tractorBeamMode, (result) {
      callbackFn(result);
    });
  }

  Future setCombatComputerPct(int galaxyID, int sectorNumber, int planetID, int pct, Function(String) callbackFn) async {
    await Server.runCommand('setcombatcomputerpct', galaxyID, sectorNumber, planetID, pct, (result) {
      callbackFn(result);
    });
  }

  Future setFighterProductionEnabled(int galaxyID, int sectorNumber, int planetID, bool enabled, Function(String) callbackFn) async {
    await Server.runCommand('setfighterproductionenabled', galaxyID, sectorNumber, planetID, enabled ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future setIonCannonMode(int galaxyID, int sectorNumber, int planetID, int sectorPct, int groundPct, Function(String) callbackFn) async {
    await Server.runCommand('setioncannonmode', galaxyID, sectorNumber, planetID, sectorPct, groundPct, (result) {
      callbackFn(result);
    });
  }

  Future savePlanetClaim(int galaxyID, int sectorNumber, int planetID, bool personal, bool corporate, Function(String) callbackFn) async {
    await Server.runCommand('saveplanetclaim', galaxyID, sectorNumber, planetID, personal ? 1 : 0, corporate ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future upgradeCitadel(int galaxyID, int sectorNumber, int planetID, Function(String) callbackFn) async {
    await Server.runCommand('upgradecitadel', galaxyID, sectorNumber, planetID, (result) {
      callbackFn(result);
    });
  }

  Future rushCitadel(int galaxyID, int sectorNumber, int planetID, Function(String) callbackFn) async {
    await Server.runCommand('rushcitadel', galaxyID, sectorNumber, planetID, (result) {
      callbackFn(result);
    });
  }

  Future moveColonistsOnPlanet(int galaxyID, int shipID, int sectorNumber, int planetID, String from, String to, int numberToMove, Function(String) callbackFn) async {
    await Server.runCommand('movecolonistsonplanet', galaxyID, shipID, sectorNumber, planetID, from, to, numberToMove, (result) {
      callbackFn(result);
    });
  }

  Future moveGoodsOnPlanet(int galaxyID, int shipID, int sectorNumber, int planetID, String from, String to, int numberToMove, Function(String) callbackFn) async {
    await Server.runCommand('movegoodsonplanet', galaxyID, shipID, sectorNumber, planetID, from, to, numberToMove, (result) {
      callbackFn(result);
    });
  }

  Future transferCredits(int galaxyID, int shipID, int sectorNumber, int planetID, String from, String to, int numberToMove, Function(String) callbackFn) async {
    await Server.runCommand('transfercredits', galaxyID, shipID, sectorNumber, planetID, from, to, numberToMove, (result) {
      callbackFn(result);
    });
  }

  Future attackColonists(int galaxyID, int shipID, int sectorNumber, int planetID, int fightersToUse, Function(String) callbackFn) async {
    await Server.runCommand('attackcolonists', galaxyID, shipID, sectorNumber, planetID, fightersToUse, (result) {
      callbackFn(result);
    });
  }

  void getPlanetsWithCitadelInRange(int galaxyID, int sectorNumber, Function(String) callbackFn) {
    Server.runCommand('getplanetswithcitadelinrange', galaxyID, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future deployRedMatterDevice(int galaxyID, int shipID, int sectorNumber, int planetID, int deviceID, Function(String) callbackFn) async {
    await Server.runCommand('deployredmatterdevice', galaxyID, shipID, sectorNumber, planetID, deviceID, (result) {
      callbackFn(result);
    });
  }

  Future deactivateRedMatterDevice(int galaxyID, int shipID, int sectorNumber, int planetID, Function(String) callbackFn) async {
    await Server.runCommand('deactivateredmatterdevice', galaxyID, shipID, sectorNumber, planetID, (result) {
      callbackFn(result);
    });
  }

  Future setCitadelPassword(int galaxyID, int shipID, int sectorNumber, int planetID, String password, Function(String) callbackFn) async {
    await Server.postCommand('setcitadelpassword', galaxyID, shipID, sectorNumber, planetID, password, (result) {
      callbackFn(result);
    });
  }

  Future validateCitadelPassword(int galaxyID, int shipID, int sectorNumber, int planetID, String password, Function(String) callbackFn) async {
    await Server.postCommand('validatecitadelpassword', galaxyID, shipID, sectorNumber, planetID, password, (result) {
      callbackFn(result);
    });
  }

  Future enterCitadel(int galaxyID, int shipID, int sectorNumber, int planetID, Function(String) callbackFn) async {
    await Server.runCommand('entercitadel', galaxyID, shipID, sectorNumber, planetID, (result) {
      callbackFn(result);
    });
  }

  Future renamePlanet(int galaxyID, int shipID, int sectorNumber, int planetID, String newPlanetName, Function(String) callbackFn) async {
    await Server.postCommand('renameplanet', galaxyID, shipID, sectorNumber, planetID, newPlanetName, (result) {
      callbackFn(result);
    });
  }

  Future setTradeAgreementDetails(int galaxyID, int shipID, int sectorNumber, int planetID, int fuelTradePct, int organicsTradePct, int equipmentTradePct, bool tradeAgreementActive, Function(String) callbackFn, [int fuelBuyWeight = 0, int organicsBuyWeight = 0, int equipmentBuyWeight = 0]) async {
    String buyWeights = '$fuelBuyWeight,$organicsBuyWeight,$equipmentBuyWeight';
    await Server.runCommand('settradeagreementdetails', galaxyID, shipID, sectorNumber, planetID, fuelTradePct, organicsTradePct, equipmentTradePct, tradeAgreementActive ? 1 : 0, buyWeights, _economicRequestID(), (result) {
      callbackFn(result);
    });
  }

  Future<Planet> getPlanetFromSector(int galaxyID, int sectorNumber, int planetID) async {
    String json = await Server.runCommand('getplanetfromsector', galaxyID, sectorNumber, planetID);

    Planet planet = Planet();

    if (isLoggedOut(json)) {
      return planet;
    }

    if (json != ProtocolCodes.FAILURE) {
      var map = jsonDecode(json);

      return Planet.fromJson(map);
    }

    return planet;
  }

  void transferInventoryBetweenShipAndPlanet(int galaxyID, int shipID, int sectorNumber, int planetID, String itemKey, int amountToTransfer, bool shipSourceMode, int sourceInventoryID, Function(String) callbackFn) {
    Server.runCommand('transferinventorybetweenshipandplanet', galaxyID, shipID, sectorNumber, planetID, itemKey, amountToTransfer, shipSourceMode ? 1 : 0, sourceInventoryID, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // PORT
  // ================================================

  String _economicRequestID() => DateTime.now().microsecondsSinceEpoch.toRadixString(36);

  String newEconomicRequestID() => _economicRequestID();

  Future getPortTradeQuote(int galaxyID, int shipID, int portID, int sectorNumber, String goodsType, int quantity, bool buying, Function(String) callbackFn) async {
    await Server.runCommand('getporttradequote', galaxyID, shipID, portID, sectorNumber, goodsType, quantity, buying ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future transactWithBank(int galaxyID, int shipID, int sectorNumber, int portID, String action, int amountToMove, int destinationPlayerID, Function(String) callbackFn) async {
    await Server.runCommand('transactwithbank', galaxyID, shipID, sectorNumber, portID, action, amountToMove, destinationPlayerID, (result) {
      callbackFn(result);
    });
  }

  Future withdrawPortOwnerProfit(int galaxyID, int shipID, int portID, int sectorNumber, int amount, Function(String) callbackFn) async {
    await Server.runCommand('withdrawportownerprofit', galaxyID, shipID, portID, sectorNumber, amount, _economicRequestID(), (result) {
      callbackFn(result);
    });
  }

  Future getPendingPortCommissionHistory(int galaxyID, int portID, Function(String) callbackFn) async {
    await Server.runCommand('getpendingportcommissionhistory', galaxyID, portID, (result) {
      callbackFn(result);
    });
  }

  Future getGameStats(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getgamestats', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future getPortsForSector(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getportsforsector', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future takeLoan(int galaxyID, int loanAmountRequested, Function(String) callbackFn) async {
    await Server.runCommand('takeloan', galaxyID, loanAmountRequested, (result) {
      callbackFn(result);
    });
  }

  Future repayLoan(int galaxyID, int paybackAmount, Function(String) callbackFn) async {
    await Server.runCommand('repayloan', galaxyID, paybackAmount, (result) {
      callbackFn(result);
    });
  }

  Future grantCommission(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('grantcommission', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future buyInventoryItem(int galaxyID, int shipID, int sectorNumber, int portID, String itemKey, String itemDetails, int amountToBuy, Function(String) callbackFn) async {
    await Server.postCommand('buyinventoryitem', galaxyID, shipID, sectorNumber, portID, itemKey, itemDetails, amountToBuy, (result) {
      callbackFn(result);
    });
  }

  Future sellInventoryItem(int galaxyID, int shipID, int sectorNumber, int portID, int inventoryID, int amountToSell, Function(String) callbackFn) async {
    await Server.runCommand('sellinventoryitem', galaxyID, shipID, sectorNumber, portID, inventoryID, amountToSell, (result) {
      callbackFn(result);
    });
  }

  Future<Map<String, int>> getRepoItems(int galaxyID) async {
    Map<String, int> repoItems = {};
    String result = await Server.runCommand('getrepoitems', galaxyID);
    if (result != ProtocolCodes.FAILURE && result.isNotEmpty) {
      try {
        Map<String, dynamic> json = jsonDecode(result);
        json.forEach((key, value) {
          repoItems[key] = value as int;
        });
      } catch (e) {
        // Handle parse errors
      }
    }
    return repoItems;
  }

  Future buyRepoItem(int galaxyID, int shipID, int sectorNumber, int portID, String itemKey, int amountToBuy, Function(String) callbackFn) async {
    await Server.runCommand('buyrepoitem', galaxyID, shipID, sectorNumber, portID, itemKey, amountToBuy, (result) {
      callbackFn(result);
    });
  }

  Future sellArtifact(int galaxyID, int shipID, int sectorNumber, int portID, int inventoryID, Function(String) callbackFn) async {
    await Server.runCommand('sellartifact', galaxyID, shipID, sectorNumber, portID, inventoryID, (result) {
      callbackFn(result);
    });
  }

  Future<List<Map<String, dynamic>>> getArtifactExchangeInventory(int galaxyID, int shipID) async {
    List<Map<String, dynamic>> artifacts = [];
    String result = await Server.runCommand('getartifactexchangeinventory', galaxyID, shipID);
    if (result != ProtocolCodes.FAILURE && result.isNotEmpty) {
      try {
        List<dynamic> list = jsonDecode(result);
        for (dynamic d in list) {
          artifacts.add(Map<String, dynamic>.from(d));
        }
      } catch (e) {
        // Handle parse errors
      }
    }
    return artifacts;
  }

  Future<List<Map<String, dynamic>>> getItemRecoveries(int galaxyID, int shipID) async {
    List<Map<String, dynamic>> recoveries = [];
    String result = await Server.runCommand('getitemrecoveries', galaxyID, shipID);
    if (result.isNotEmpty && result != ProtocolCodes.FAILURE) {
      for (dynamic item in jsonDecode(result)) {
        recoveries.add(Map<String, dynamic>.from(item));
      }
    }
    return recoveries;
  }

  Future<String> purchaseItemRecovery(int galaxyID, int shipID, int recoveryID) async {
    return await Server.runCommand('purchaseitemrecovery', galaxyID, shipID, recoveryID);
  }

  Future<String> voidMarketGetData(int galaxyID, int shipID, int sectorNumber) async {
    return await Server.runCommand('voidmarketgetdata', galaxyID, shipID, sectorNumber);
  }

  Future<String> voidMarketCreateListing(int galaxyID, int shipID, int sectorNumber, int inventoryID, int quantity, int price) async {
    return await Server.runCommand('voidmarketcreatelisting', galaxyID, shipID, sectorNumber, inventoryID, quantity, price);
  }

  Future<String> voidMarketPurchaseListing(int galaxyID, int shipID, int sectorNumber, int listingID) async {
    return await Server.runCommand('voidmarketpurchaselisting', galaxyID, shipID, sectorNumber, listingID);
  }

  Future<String> voidMarketCollectPayouts(int galaxyID, int shipID, int sectorNumber) async {
    return await Server.runCommand('voidmarketcollectpayouts', galaxyID, shipID, sectorNumber);
  }

  Future<String> voidMarketLeaveTip(int galaxyID, int shipID, int sectorNumber, String message, bool isAnonymous) async {
    return await Server.postCommand('voidmarketleavetip', galaxyID, shipID, sectorNumber, message, isAnonymous ? 1 : 0);
  }

  Future makeBuyFromPortOffer(int galaxyID, int shipID, int portID, int sectorNumber, String goodsType, int quantity, int totalPrice, Function(String) callbackFn, [String? requestID, String quoteVersion = '']) async {
    await Server.runCommand('makebuyfromportoffer', galaxyID, shipID, portID, sectorNumber, goodsType, quantity, totalPrice, requestID ?? '', quoteVersion, (result) {
      callbackFn(result);
    });
  }

  Future makeSellToPortOffer(int galaxyID, int shipID, int portID, int sectorNumber, String goodsType, int quantity, int totalPrice, Function(String) callbackFn, [String? requestID, String quoteVersion = '']) async {
    await Server.runCommand('makeselltoportoffer', galaxyID, shipID, portID, sectorNumber, goodsType, quantity, totalPrice, requestID ?? '', quoteVersion, (result) {
      callbackFn(result);
    });
  }

  Future robPortCredits(int galaxyID, int shipID, int portID, int sectorNumber, int creditsToRob, Function(String) callbackFn) async {
    await Server.runCommand('robportcredits', galaxyID, shipID, portID, sectorNumber, creditsToRob, (result) {
      callbackFn(result);
    });
  }

  Future stealPortHolds(int galaxyID, int shipID, int portID, int sectorNumber, int fuelToSteal, int organicsToSteal, int equipmentToSteal, Function(String) callbackFn) async {
    await Server.runCommand('stealportholds', galaxyID, shipID, portID, sectorNumber, fuelToSteal, organicsToSteal, equipmentToSteal, (result) {
      callbackFn(result);
    });
  }

  Future upgradePort(int galaxyID, int shipID, int portID, int sectorNumber, int fuelUpgrades, int organicsUpgrades, int equipmentUpgrades, Function(String) callbackFn) async {
    await Server.runCommand('upgradeport', galaxyID, shipID, portID, sectorNumber, fuelUpgrades, organicsUpgrades, equipmentUpgrades, (result) {
      callbackFn(result);
    });
  }

  Future upgradePortSecurity(int galaxyID, int shipID, int portID, int sectorNumber, int upgrades, Function(String) callbackFn) async {
    await Server.runCommand('upgradeportsecurity', galaxyID, shipID, portID, sectorNumber, upgrades, (result) {
      callbackFn(result);
    });
  }

  Future upgradePortDefense(int galaxyID, int shipID, int portID, int sectorNumber, int upgrades, Function(String) callbackFn) async {
    await Server.runCommand('upgradeportdefense', galaxyID, shipID, portID, sectorNumber, upgrades, (result) {
      callbackFn(result);
    });
  }

  Future buyPort(int galaxyID, int shipID, int portID, int sectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('buyport', galaxyID, shipID, portID, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future sellPort(int galaxyID, int shipID, int portID, int sectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('sellport', galaxyID, shipID, portID, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future buildPort(int galaxyID, int shipID, int sectorNumber, int portClassification, int startProductivity, int startCredits, Function(String) callbackFn) async {
    await Server.runCommand('buildport', galaxyID, shipID, sectorNumber, portClassification, startProductivity, startCredits, (result) {
      callbackFn(result);
    });
  }

  Future renamePort(int galaxyID, int shipID, int sectorNumber, int portID, String newPortName, Function(String) callbackFn) async {
    await Server.postCommand('renameport', galaxyID, shipID, sectorNumber, portID, newPortName, (result) {
      callbackFn(result);
    });
  }

  Future attackPort(int galaxyID, int shipID, int sectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('attackport', galaxyID, shipID, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future postBounty(int galaxyID, int shipID, int sectorNumber, int bountySource, int bountyType, int reward, String targetName, int expireDays, String jobDetails, Function(String) callbackFn) async {
    await Server.postCommand('postbounty', galaxyID, shipID, sectorNumber, bountySource, bountyType, reward, targetName, expireDays, jobDetails, (result) {
      callbackFn(result);
    });
  }

  Future getActiveBounties(int galaxyID, bool targetRed, bool targetBlue, Function(String) callbackFn) async {
    await Server.runCommand('getactivebounties', galaxyID, targetRed ? 1 : 0, targetBlue ? 1 : 0, (result) {
      if (result != null) {
        List<Bounty> bounties = [];

        var list = jsonDecode(result);

        for (dynamic d in list) {
          bounties.add(Bounty.fromJson(d));
        }

        if (targetRed) {
          app.game.redBounties = bounties;
        } else {
          app.game.blueBounties = bounties;
        }
      }

      callbackFn(result);
    });
  }

  Future doesPlayerHaveActiveUnclaimedBounties(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('doesplayerhaveactiveunclaimedbounties', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future claimBounty(int galaxyID, int bountyID, Function(String) callbackFn) async {
    await Server.runCommand('claimbounty', galaxyID, bountyID, (result) {
      callbackFn(result);
    });
  }

  Future withdrawBounty(int galaxyID, int bountyID, Function(String) callbackFn) async {
    await Server.runCommand('withdrawbounty', galaxyID, bountyID, (result) {
      callbackFn(result);
    });
  }

  Future<Map<String, List<PveContract>>?> getPveContracts(int galaxyID, int shipID, int portID) async {
    String result = await Server.runCommand('pvecontractgetdata', galaxyID, shipID, portID);
    if (result == ProtocolCodes.FAILURE || isLoggedOut(result)) return null;
    Map<String, dynamic> data = jsonDecode(result);
    return {
      'available': (data['available'] as List).map((item) => PveContract.fromJson(item)).toList(),
      'active': (data['active'] as List).map((item) => PveContract.fromJson(item)).toList(),
    };
  }

  Future<String> acceptPveContract(int galaxyID, int shipID, int contractID) async {
    return await Server.runCommand('pvecontractaccept', galaxyID, shipID, contractID);
  }

  Future<String> claimPveContract(int galaxyID, int shipID, int contractID) async {
    return await Server.runCommand('pvecontractclaim', galaxyID, shipID, contractID);
  }

  Future<String> cancelPveContract(int galaxyID, int shipID, int contractID) async {
    return await Server.runCommand('pvecontractcancel', galaxyID, shipID, contractID);
  }

  Future<List<PveCorporationObjective>?> getPveCorporationObjectives(int galaxyID, int shipID) async {
    String result = await Server.runCommand('pvecorpobjectivegetdata', galaxyID, shipID);
    if (result == ProtocolCodes.FAILURE || isLoggedOut(result)) return null;
    List<dynamic> data = jsonDecode(result);
    return data.map((item) => PveCorporationObjective.fromJson(item)).toList();
  }

  Future<String> claimPveCorporationObjective(int galaxyID, int shipID, int objectiveID) async {
    return await Server.runCommand('pvecorpobjectiveclaim', galaxyID, shipID, objectiveID);
  }

  Future postTavernWallMessage(int galaxyID, int tavernPortID, int tavernSource, String message, Function(String) callbackFn) async {
    await Server.postCommand('posttavernwallmessage', galaxyID, tavernPortID, tavernSource, message, (result) {
      callbackFn(result);
    });
  }

  Future deleteTavernWallMessage(int galaxyID, int tavernWallMessageID, Function(String) callbackFn) async {
    await Server.runCommand('deletetavernwallmessage', galaxyID, tavernWallMessageID, (result) {
      callbackFn(result);
    });
  }

  Future getTavernWallMessages(int galaxyID, int tavernPortID, int tavernSource, Function(String) callbackFn) async {
    await Server.runCommand('gettavernwallmessages', galaxyID, tavernPortID, tavernSource, (result) {
      callbackFn(result);
    });
  }

  Future buyShip(int galaxyID, int shipID, int sectorNumber, String shipClassKey, bool tradeIn, bool transferItems, Function(String) callbackFn) async {
    await Server.runCommand('buyship', galaxyID, shipID, sectorNumber, shipClassKey, tradeIn ? 1 : 0, NameUtil.getShipName(), transferItems ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future sellShip(int galaxyID, int shipIDToSell, int sectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('sellship', galaxyID, shipIDToSell, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future repairShip(int galaxyID, int shipIDToRepair, int sectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('repairship', galaxyID, shipIDToRepair, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future playerWinsOrLosesMoney(int galaxyID, int portID, int amount, String validationString, Function(String) callbackFn) async {
    await Server.postCommand('playerwinsorlosesmoney', galaxyID, portID, amount, validationString, (result) {
      callbackFn(result);
    });
  }

  Future casinoCommand(int galaxyID, int shipID, int sectorNumber, String game, String arg1, String arg2, String arg3, String arg4, String arg5, Function(String) callbackFn) async {
    if (arg1.isEmpty) {
      arg1 = '_E_';
    }

    if (arg2.isEmpty) {
      arg2 = '_E_';
    }

    if (arg3.isEmpty) {
      arg3 = '_E_';
    }

    if (arg4.isEmpty) {
      arg4 = '_E_';
    }

    if (arg5.isEmpty) {
      arg5 = '_E_';
    }

    await Server.postCommand('casinocommand', galaxyID, shipID, sectorNumber, game, arg1, arg2, arg3, arg4, arg5, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // SHIP
  // ================================================

  Future deployMarkerBeacon(int galaxyID, int playerID, int sectorNumber, int shipID, int inventoryID, String message, Function(String) callbackFn) async {
    await Server.postCommand('deploymarkerbeacon', galaxyID, playerID, sectorNumber, shipID, inventoryID, message, (result) {
      callbackFn(result);
    });
  }

  Future getTrackedShips(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('gettrackedships', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future destroySectorItem(int galaxyID, int playerID, int sectorNumber, int shipID, int sectorItemID, Function(String) callbackFn) async {
    await Server.runCommand('destroysectoritem', galaxyID, playerID, sectorNumber, shipID, sectorItemID, (result) {
      callbackFn(result);
    });
  }

  Future runGravityScanner(int galaxyID, int shipID, int targetSectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('rungravityscanner', galaxyID, shipID, targetSectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future runSpectrographicScanner(int galaxyID, int shipID, int targetSectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('runspectrographicscanner', galaxyID, shipID, targetSectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future deployMines(int galaxyID, int playerID, int sectorNumber, int shipID, String itemKey, int deployCount, String ownership, Function(String) callbackFn) async {
    await Server.runCommand('deploymines', galaxyID, playerID, sectorNumber, shipID, itemKey, deployCount, ownership, (result) {
      callbackFn(result);
    });
  }

  Future deployFighters(int galaxyID, int playerID, int sectorNumber, int shipID, String itemKey, int deployCount, String ownership, String mode, Function(String) callbackFn) async {
    await Server.runCommand('deployfighters', galaxyID, playerID, sectorNumber, shipID, itemKey, deployCount, ownership, mode, (result) {
      callbackFn(result);
    });
  }

  Future recoverFighters(int galaxyID, int playerID, int sectorNumber, int shipID, int sectorItemID, int count, Function(String) callbackFn) async {
    await Server.runCommand('recoverfighters', galaxyID, playerID, sectorNumber, shipID, sectorItemID, count, (result) {
      callbackFn(result);
    });
  }

  Future recoverMines(int galaxyID, int playerID, int sectorNumber, int shipID, int sectorItemID, Function(String) callbackFn) async {
    await Server.runCommand('recovermines', galaxyID, playerID, sectorNumber, shipID, sectorItemID, (result) {
      callbackFn(result);
    });
  }

  Future removeTrackingMine(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.runCommand('removetrackingmine', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future setShipName(int galaxyID, int playerID, int shipID, String shipName, Function(String) callbackFn) async {
    await Server.runCommand('setshipname', galaxyID, playerID, shipID, shipName, (result) {
      callbackFn(result);
    });
  }

  Future moveShip(int galaxyID, int shipID, int toSn, bool usingWormDrive, bool usingAutopilot, String preferredPath, String apMode, bool usingCompass, Function(String) callbackFn, {bool allowRedSectors = false, int requestedDestinationSector = 0}) async {
    await Server.runCommand('moveship', galaxyID, shipID, toSn, usingWormDrive ? 1 : 0, usingAutopilot ? 1 : 0, preferredPath.isEmpty ? 'NONE' : preferredPath, apMode, usingCompass ? 1 : 0, allowRedSectors ? 1 : 0, requestedDestinationSector, (result) {
      callbackFn(result);
    });
  }

  Future continueShipMove(int galaxyID, int shipID, int toSN, int startStatus, String stepAction, Function(String) callbackFn) async {
    await Server.runCommand('continueshipmove', galaxyID, shipID, toSN, startStatus, stepAction, (result) {
      callbackFn(result);
    });
  }

  Future clearSectorEntryReport(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.runCommand('clearsectorentryreport', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future clearLandingReport(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.runCommand('clearlandingreport', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future doCommunicationsOfficerChecks(int galaxyID, int shipID, int sectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('docommunicationsofficerchecks', galaxyID, shipID, sectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future navSentinelScan(int galaxyID, int shipID, int targetSectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('navsentinelscan', galaxyID, shipID, targetSectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future dockShip(int galaxyID, int shipID, int sectorNumber, int portID, Function(String) callbackFn) async {
    await Server.runCommand('dockship', galaxyID, shipID, sectorNumber, portID, (result) {
      callbackFn(result);
    });
  }

  Future landShip(int galaxyID, int shipID, int sectorNumber, int planetID, Function(String) callbackFn) async {
    await Server.runCommand('landship', galaxyID, shipID, sectorNumber, planetID, (result) {
      callbackFn(result);
    });
  }

  Future launchShip(int galaxyID, int shipID, int sectorNumber, int planetID, Function(String) callbackFn) async {
    await Server.runCommand('launchship', galaxyID, shipID, sectorNumber, planetID, (result) {
      callbackFn(result);
    });
  }

  Future disembarkShip(int galaxyID, int shipID, int sectorNumber, int portID, Function(String) callbackFn) async {
    await Server.runCommand('disembarkship', galaxyID, shipID, sectorNumber, portID, (result) {
      callbackFn(result);
    });
  }

  Future fireBloomMissile(int galaxyID, int shipID, int sectorNumber, int inventoryID, int claimAsCorporate, Function(String) callbackFn) async {
    await Server.runCommand('firebloommissile', galaxyID, shipID, sectorNumber, inventoryID, claimAsCorporate, (result) {
      callbackFn(result);
    });
  }

  Future launchSubspaceProbe(int galaxyID, int shipID, int sectorNumber, int inventoryID, int startSector, Function(String) callbackFn) async {
    await Server.runCommand('launchsubspaceprobe', galaxyID, shipID, sectorNumber, inventoryID, startSector, (result) {
      callbackFn(result);
    });
  }

  Future updateSectorItemData(int galaxyID, int sectorNumber, int sectorItemID, String ownership, String mode, Function(String) callbackFn) async {
    await Server.runCommand('updatesectoritemdata', galaxyID, sectorNumber, sectorItemID, ownership, mode, (result) {
      callbackFn(result);
    });
  }

  Future buyShipInventoryItem(int galaxyID, int shipID, int sectorNumber, String itemKey, int amountToBuy, Function(String) callbackFn) async {
    await Server.runCommand('buyshipinventoryitem', galaxyID, shipID, sectorNumber, itemKey, amountToBuy, (result) {
      callbackFn(result);
    });
  }

  Future sellShipInventoryItem(int galaxyID, int shipID, int inventoryID, int sellPrice, int amountToSell, Function(String) callbackFn) async {
    await Server.runCommand('sellshipinventoryitem', galaxyID, shipID, inventoryID, sellPrice, amountToSell, (result) {
      callbackFn(result);
    });
  }

  Future<List<Ship>> getPlayerShips(int galaxyID) async {
    List<Ship> ships = [];

    String json = await Server.runCommand('getplayerships', galaxyID);

    if (isLoggedOut(json)) {
      return [];
    }

    if (json != ProtocolCodes.FAILURE) {
      var list = jsonDecode(json);

      for (dynamic d in list) {
        Ship ship = Ship.fromJson(d);

        ships.add(ship);
      }
    }

    return ships;
  }

  Future<Ship> getPlayerShip(int galaxyID, int shipID) async {
    String json = await Server.runCommand('getplayership', galaxyID, shipID);

    Ship ship = Ship();

    if (isLoggedOut(json)) {
      return ship;
    }

    if (json != ProtocolCodes.FAILURE) {
      var map = jsonDecode(json);

      return Ship.fromJson(map);
    }

    return ship;
  }

  Future activateCloakingDevice(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.runCommand('activatecloakingdevice', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future deactivateCloakingDevice(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.runCommand('deactivatecloakingdevice', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future setStealthMode(int galaxyID, int shipID, bool enabled, Function(String) callbackFn) async {
    await Server.runCommand('setstealthmode', galaxyID, shipID, enabled ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future fireMineDisruptors(int galaxyID, int shipID, int targetSectorNumber, int cnt, String ownership, Function(String) callbackFn) async {
    await Server.runCommand('fireminedisruptors', galaxyID, shipID, targetSectorNumber, cnt, ownership, (result) {
      callbackFn(result);
    });
  }

  Future launchPhotonMissiles(int galaxyID, int shipID, int targetSectorNumber, int cnt, String ownership, Function(String) callbackFn) async {
    await Server.runCommand('launchphotonmissiles', galaxyID, shipID, targetSectorNumber, cnt, ownership, (result) {
      callbackFn(result);
    });
  }

  Future reRegisterShip(int galaxyID, int shipID, String shipName, Function(String) callbackFn) async {
    await Server.postCommand('reregistership', galaxyID, shipID, shipName, (result) {
      callbackFn(result);
    });
  }

  Future scanShip(int galaxyID, int sourceShipID, int targetShipID, Function(String) callbackFn) async {
    await Server.runCommand('scanship', galaxyID, sourceShipID, targetShipID, (result) {
      callbackFn(result);
    });
  }

  Future attackFighters(int galaxyID, int shipID, int sectorNumber, int sectorItemID, Function(String) callbackFn) async {
    await Server.runCommand('attackfighters', galaxyID, shipID, sectorNumber, sectorItemID, (result) {
      callbackFn(result);
    });
  }

  Future attackShip(int galaxyID, int attackingShipID, int defendingShipID, int attackingFighters, bool alienAttacking, Function(String) callbackFn) async {
    await Server.runCommand('attackship', galaxyID, attackingShipID, defendingShipID, attackingFighters, alienAttacking ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future raidShip(int galaxyID, int raidingShipID, int defendingShipID, String raidType, bool alienRaiding, Function(String) callbackFn) async {
    await Server.runCommand('raidship', galaxyID, raidingShipID, defendingShipID, raidType, alienRaiding ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future transferInventoryBetweenShips(int galaxyID, int fromShipID, int toShipID, int toPlayerID, String itemKey, int amountToTransfer, int sourceInventoryID, Function(String) callbackFn) async {
    await Server.runCommand('transferinventorybetweenships', galaxyID, fromShipID, toShipID, toPlayerID, itemKey, amountToTransfer, sourceInventoryID, (result) {
      callbackFn(result);
    });
  }

  Future setShipPassword(int galaxyID, int shipID, String newPassword, Function(String) callbackFn) async {
    await Server.runCommand('setshippassword', galaxyID, shipID, newPassword, (result) {
      callbackFn(result);
    });
  }

  Future boardShip(int galaxyID, int shipToBoardID, int sectorNumber, String oldPassword, String newPassword, int claimAsCorporate, Function(String) callbackFn) async {
    await Server.runCommand('boardship', galaxyID, shipToBoardID, sectorNumber, oldPassword, newPassword, claimAsCorporate, (result) {
      callbackFn(result);
    });
  }

  Future validateShipBoardPassword(int galaxyID, int shipToBoardID, int sectorNumber, String oldPassword, Function(String) callbackFn) async {
    await Server.runCommand('validateshipboardpassword', galaxyID, shipToBoardID, sectorNumber, oldPassword, (result) {
      callbackFn(result);
    });
  }

  Future towShip(int galaxyID, int shipToTowID, int sectorNumber, String password, Function(String) callbackFn) async {
    await Server.runCommand('towShip', galaxyID, shipToTowID, sectorNumber, password, (result) {
      callbackFn(result);
    });
  }

  Future releaseTow(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.runCommand('releaseTow', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future breakTow(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.runCommand('breaktow', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future placeShip(int galaxyID, int shipID, int toSectorNumber, Function(String) callbackFn) async {
    await Server.runCommand('placeship', galaxyID, shipID, toSectorNumber, (result) {
      callbackFn(result);
    });
  }

  Future jettisonCargo(int galaxyID, int shipID, int sectorNumber, String itemKey, int invID, int amount, Function(String) callbackFn) async {
    await Server.runCommand('jettisoncargo', galaxyID, shipID, sectorNumber, itemKey, invID, amount, (result) {
      callbackFn(result);
    });
  }

  Future saveTradeRoute(int galaxyID, int shipID, String tradeRouteName, String goodsAllocation, String tradeRoutePath, Function(String) callbackFn) async {
    await Server.postCommand('savetraderoute', galaxyID, shipID, tradeRouteName, goodsAllocation, tradeRoutePath, (result) {
      callbackFn(result);
    });
  }

  Future deleteTradeRoute(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.postCommand('deletetraderoute', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future saveColonyRoute(int galaxyID, int shipID, String colonyRouteName, String colonyRoutePath, int colonyRoutePlanetID, Function(String) callbackFn) async {
    await Server.postCommand('savecolonyroute', galaxyID, shipID, colonyRouteName, colonyRoutePath, colonyRoutePlanetID, (result) {
      callbackFn(result);
    });
  }

  Future deleteColonyRoute(int galaxyID, int shipID, Function(String) callbackFn) async {
    await Server.postCommand('deletecolonyroute', galaxyID, shipID, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // ALIEN
  // ================================================

  Future<Map<String, AlienClass>> getAlienClasses(int galaxyID, String saveToFileName) async {
    String json = await Server.runCommand('getalienclasses', galaxyID);

    if (isLoggedOut(json)) {
      return {};
    }

    if (json != ProtocolCodes.FAILURE) {
      dynamic map = jsonDecode(json);

      Map<String, AlienClass> alienClasses = {};

      for (String key in map.keys) {
        dynamic d = map[key]!;

        alienClasses[key] = AlienClass.fromJson(d);
      }

      if (saveToFileName.isNotEmpty) {
        SectorumApp.instance.getFileUtil().saveFile(saveToFileName, json);
      }

      return alienClasses;
    } else {
      return {};
    }
  }

  Future<Map<String, AlienClass>> getAlienClassesFromFile(String fileName) async {
    String json = await SectorumApp.instance.getFileUtil().readFile(fileName);

    if (json.isNotEmpty) {
      dynamic map = jsonDecode(json);

      Map<String, AlienClass> alienClasses = {};

      for (String key in map.keys) {
        dynamic d = map[key]!;

        alienClasses[key] = AlienClass.fromJson(d);
      }

      return alienClasses;
    } else {
      return {};
    }
  }

  void alienShipsWarpedAway(int galaxyID, int sectorNumber, String shipIDs, Function(String) callbackFn) {
    Server.runCommand('alienshipswarpedaway', galaxyID, sectorNumber, shipIDs, (result) {
      callbackFn(result);
    });
  }

  void alienTradeGoodPurchased(int galaxyID, int playerShipID, int alienShipID, Function(String) callbackFn) {
    Server.runCommand('alientradegoodpurchased', galaxyID, playerShipID, alienShipID, (result) {
      callbackFn(result);
    });
  }

  // ================================================
  // COMMUNICATIONS
  // ================================================

  void sendEmail(int galaxyID, String toPlayerName, String toCorporationName, String subject, String text, Function(String) callbackFn) {
    Server.postCommand('sendemail', galaxyID, toPlayerName, toCorporationName, subject, text, (result) {
      callbackFn(result);
    });
  }

  Future loadPlayerEmails(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('getemailforplayer', galaxyID, (result) {
      if (result != null) {
        List<Email> emails = [];

        var list = jsonDecode(result);

        for (dynamic d in list) {
          emails.add(Email.fromJson(d));
        }

        app.game.playerEmails = emails;
      }

      callbackFn(result);
    });
  }

  Future setEmailOpenStatus(int galaxyID, int emailID, bool opened, Function(String) callbackFn) async {
    await Server.runCommand('setemailopenstatus', galaxyID, emailID, opened ? 1 : 0, (result) {
      callbackFn(result);
    });
  }

  Future deleteEmail(int galaxyID, int emailID, Function(String) callbackFn) async {
    await Server.runCommand('deleteemail', galaxyID, emailID, (result) {
      callbackFn(result);
    });
  }

  Future sendChatMessage(int galaxyID, int fromPlayerID, int toPlayerID, String text, Function(String) callbackFn) async {
    await Server.postCommand('sendchatmessage', galaxyID, fromPlayerID, toPlayerID, text, (result) {
      callbackFn(result);
    });
  }

  Future getChatMessages(int galaxyID, int lastChatMessageSeenID, Function(String) callbackFn) async {
    await Server.runCommand('getchatmessages', galaxyID, lastChatMessageSeenID, (result) {
      callbackFn(result);
    });
  }

  Future sendHail(int galaxyID, int sourceShipID, int targetShipID, String text, Function(String) callbackFn) async {
    await Server.postCommand('sendhail', galaxyID, sourceShipID, targetShipID, text, (result) {
      callbackFn(result);
    });
  }

  Future playerHasUnreadEmail(int galaxyID, Function(String) callbackFn) async {
    await Server.runCommand('playerhasunreademail', galaxyID, (result) {
      callbackFn(result);
    });
  }

  Future clearShipPassword(int galaxyID, int playerID, int shipID, Function(String) callbackFn) async {
    await Server.runCommand('clearshippassword', galaxyID, playerID, shipID, (result) {
      callbackFn(result);
    });
  }

  Future<String> startCheckout(String planKey) async {
    return await Server.startCheckout(planKey);
  }

  Future<String> billingPortal() async {
    return await Server.billingPortal();
  }

  Future<String> getUserBillingStatus() async {
    return await Server.getUserBillingStatus();
  }

  Future<String> getPrivateGalaxyStatus() async {
    return await Server.getPrivateGalaxyStatus();
  }

  Future<String> createPrivateGalaxy(String name, String password, String preset) async {
    return await Server.createPrivateGalaxy(name, password, preset);
  }

  Future getAccountLogoStatus(Function(String) callbackFn) async {
    await Server.runCommand('getaccountlogostatus', (result) {
      callbackFn(result);
    });
  }

  Future applyLogoToCorporation(int galaxyID, int corporationID, Function(String) callbackFn) async {
    await Server.runCommand('applylogotocorporation', galaxyID, corporationID, (result) {
      callbackFn(result);
    });
  }

  Future removeLogoFromCorporation(int galaxyID, int corporationID, Function(String) callbackFn) async {
    await Server.runCommand('removelogofromcorporation', galaxyID, corporationID, (result) {
      callbackFn(result);
    });
  }

  Future deleteAccountLogo(Function(String) callbackFn) async {
    await Server.runCommand('deleteaccountlogo', (result) {
      callbackFn(result);
    });
  }
}
