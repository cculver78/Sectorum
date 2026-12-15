import 'dart:convert';
import 'dart:math';

import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/dialog_args.dart';
import 'package:sectorum/managers/autopilot_manager.dart';
import 'package:sectorum/managers/casino_manager.dart';
import 'package:sectorum/managers/combat_manager.dart';
import 'package:sectorum/managers/game_state_manager.dart';
import 'package:sectorum/managers/map_manager.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/bounty.dart';
import 'package:sectorum/models/chat_message.dart';
import 'package:sectorum/models/corporation.dart';
import 'package:sectorum/models/email.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/galaxy_log.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/map_note.dart';
import 'package:sectorum/models/message.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/planet_class.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/pve_known_objective.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/quest.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/ship.dart';
import 'package:flutter/material.dart';
import 'package:sectorum/models/ship_action_result.dart';
import 'package:sectorum/models/ship_class.dart';
import 'package:sectorum/models/tavern_wall_message.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/spectographic_scanner_widget.dart';
import 'package:dijkstra/dijkstra.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/ship_class_preview_widget.dart';
import 'package:sectorum/widgets/ship_contact_widget.dart';
import 'package:sectorum/widgets/alien_communication_widget.dart';

import 'widgets/battle_report_widget.dart';

class SectorumGame {
  // Manager instances
  late GameStateManager gameState;
  late MapManager map;
  late AutopilotManager autopilot;
  late CasinoManager casino;
  late CombatManager combat;

  int activeGalaxyID = 0;
  int activeGalaxyDataVersion = 1;
  int activePlayerID = 0;

  Random rnd = Random(DateTime.now().millisecondsSinceEpoch);

  Galaxy galaxy = Galaxy(); // the galaxy that is active
  Player player = Player(); // the player in the active galaxy (each user has one player per galaxy they are in)
  List<Email>? playerEmails; // this will contain both the inbox AND the sent emails
  List<Corporation> invites = [];
  Map<String, ShipClass> shipClasses = {};
  Map<String, PlanetClass> planetClasses = {};
  Map<String, AlienClass> alienClasses = {};
  Map<int, AlienClass> alienClassesByType = {};
  List<Player> allPlayers = []; // this list will be used for player lists and such; it will not contain privileged info, and will not share objects with the main player
  int completedAchievementsCount = 0;
  List<Bounty> redBounties = [];
  List<Bounty> blueBounties = [];
  List<int> citadelsWithAccessGrantedThisSession = [];
  List<Player>? corporationMembers; // this list will be used for player lists and such; it will not contain privileged info, and will not share objects with the main player
  List<Planet>? corporationPlanets; // this list will be used for planet lists and such; it will not contain privileged info, and will not share objects with the sectors
  Map<String, dynamic> operationsData = {};
  List<CorporationListing>? corporationsList;
  Map<int, MapNote>? mapNotes;

  // first key is port id, second is tavern source
  Map<int, Map<int, List<TavernWallMessage>>> tavernWallMessages = {};

// this value is loaded separately from the main player data for finer control; it contains the active player's "map"
// we store it here because we reload the player object a lot (after combat, for example), and we don't want to reload
// the biggest piece of data (we try to load it ONCE per galaxy load)
  Map<int, VisitedSectorData> visitedSectorData = {};
  List<PveKnownObjective> knownObjectives = [];
  Map<int, double> sectorEscalation = {};
  Set<int> newMapSectors = {};
  List<String> messagesProcessed = [];
  final Map<String, Future<Sector>> _planetMoveSynchronizations = {};
  int _playerShipStateRevision = 0;
  int _operationsLoadGeneration = 0;

  String activeMenu = 'main';

  String display = 'sector';
  String displaySubMode = '';
  Map<String, dynamic> displayArgs = {};
  bool unexploredWarpWarningAccepted = false;
  int activeMfd = 1; // used for portrait more, where only one MFD is shown in the big MFD window
  String lastGalaxyAlertMessageDisplayed = ''; // these are admin messages from the server
  bool inCasino = false;
  String activeCasinoGame = '';
  bool casinoGameStarted = false;
  bool casinoGameFinished = false;
  int currentCasinoWager = 0;
  String activeOperationsTab = 'SHIPS';
  bool operationsDataOutOfDate = true; // to help the user know their operations data needs to be refreshed, we use this variable to tell them to refresh it manually, if they want to

  String mfd1 = 'nav';
  String mfd2 = 'ops';
  String mfd3 = 'status';

  int mfd3Page = 1;

  Sector currentSector = Sector.empty;
  List<Ship> currentSectorShips = [];
  int get currentSectorNumber => currentSector.sectorNumber;
  Sector sectorOverride = Sector.empty; // used for screens that need a sector but where the screen may be displaying something that isn't from the player's sector

  bool actionInProgress = false;
  bool dockingAttemptInProgress = false;
  bool disembarkingAttemptInProgress = false;
  bool checkingHoloPrediction = false;
  bool landingAttemptInProgress = false;
  bool launchAttemptInProgress = false;
  bool gameOver = false;
  bool newSubspaceMail = false;
  bool newSubspaceRadioMessage = false;
  DateTime lastEmailCheck = DateTime.now();
  int lastChatMessageSeen = 0;
  bool unclaimedBounty = false;

  Widget? customWidgetOverlay;
  bool showingCustomWidgetOverlay = false;
  bool showingBlorpFlash = false;

  Widget? customWidgetOverlay2;
  bool showingCustomWidgetOverlay2 = false;

  List<ChatMessage> globalChatMessages = []; // dm's to everyone
  List<ChatMessage> privateChatMessages = []; // dm's from/to player

  bool inboxMode = true;
  bool globalRadioMode = true;
  int currentPMPlayerID = -1; // this is the player you are PM'ing with
  String currentPMPlayerName = '';

  double mapZoomFactor = -5;
  double mapOffsetX = 0;
  double mapOffsetY = 0;
  String mapMode = 'standard';
  bool mapShowingQuests = false;
  int autopilotStartSector = 0;
  int autopilotEndSector = 0;
  List<int> autopilotPath = [];
  bool autopilotUsingGreen = true;
  bool autopilotUsingYellow = true;
  bool autopilotUsingRed = false;
  bool autopilotEngaged = false;

  bool exturnWarningActive = false;

  List<int> newTradeRouteEligibleStartSectors = [];
  int tradeRouteActiveShipID = 0;
  int tradeRouteID = 0;
  int tradeRouteStartSector = 0;
  int tradeRouteEndSector = 0;
  List<int> tradeRoutePath = [];

  List<int> newColonyRouteEligibleStartSectors = [];
  int colonyRouteActiveShipID = 0;
  int colonyRouteStartSector = 0;
  int colonyRouteEndSector = 0;
  List<int> colonyRoutePath = [];

  Function? centerMapOnShipFn;

  int _stardockSectorNumber = 0; // if the player has this value in their vsd list, they will set its

  int lastGameLogMessageSeen = 0;
  List<GalaxyLog>? gameLogMessages;
  bool showingPersonalLogMessages = true;
  String feedbackList = '';

  DateTime lastMessageRetrieval = DateTime.now();
  DateTime lastServerVersionCheck = DateTime.now();

  List<int> navHazExplored = []; // sector numbers containing nav haz that have been explored today

  bool mfdImageMode = false;

  int sectorBusinessCheckSectorNumber = 0;
  int alienAttackSectorNumber = 0;
  int alienLastAttackedInSectorNumber = 0;

  // ================================================================================================================
  // ================================================================================================================
  // ================================================================================================================

  SectorumGame() {
    gameState = GameStateManager(this);
    map = MapManager(this);
    autopilot = AutopilotManager(this);
    casino = CasinoManager(this);
    combat = CombatManager(this);
  }

  SectorumApp get app => SectorumApp.instance;

  static int getFlushbarDuration(String message) {
    const int minimumDuration = 3500;
    const int maximumDuration = 8000;
    const int baseDuration = 2000;
    const int millisecondsPerCharacter = 55;

    return min(
      maximumDuration,
      max(minimumDuration, baseDuration + (message.length * millisecondsPerCharacter)),
    );
  }

  void dismissActiveFlushbar() {
    app.dismissActiveFlushbar();
  }

  void showFlushbarMessage(BuildContext context, String message, {int? duration}) {
    app.showStatusBarMessage(message, duration: duration ?? getFlushbarDuration(message));
  }

  void clearAllActions() {
    actionInProgress = false;
    dockingAttemptInProgress = false;
    disembarkingAttemptInProgress = false;
    landingAttemptInProgress = false;
    launchAttemptInProgress = false;
  }

  void clearAutopilot([bool changeMapModeToStandard = true]) {
    if (changeMapModeToStandard) {
      mapMode = 'standard';
    }
    autopilotStartSector = 0;
    autopilotEndSector = 0;
    autopilotPath = [];
    autopilotUsingGreen = true;
    autopilotUsingYellow = true;
    autopilotUsingRed = false;
    autopilotEngaged = false;
  }

  Future showTips() async {
    String tip = Constants.GAME_TIPS[rnd.nextInt(Constants.GAME_TIPS.length)];
    app.viewedTips = true;

    app.showSimpleDialog('TIPS FROM THE UNIVERSE', tip, ['OK', 'NEXT TIP', 'HIDE TIPS'], (btn) {
      if (btn == 'HIDE TIPS') {
        player.showTips = false;

        app.galaxyManager.setTipPreference(activeGalaxyID, false, (_) {});
      } else if (btn == 'NEXT TIP') {
        showTips();
      }
    }, type: 'mediumLandscapeDialog', topLeftImage: 'assets/images/help.png', topRightImage: 'assets/images/help.png');
  }

  void resetTradeRouteArgs([bool changeMapModeToStandard = true]) {
    if (changeMapModeToStandard) {
      mapMode = 'standard';
    }
    tradeRouteActiveShipID = 0;
    newTradeRouteEligibleStartSectors = [];
    tradeRouteID = 0;
    tradeRouteStartSector = 0;
    tradeRouteEndSector = 0;
    tradeRoutePath = [];
  }

  void resetColonyRouteArgs([bool changeMapModeToStandard = true]) {
    if (changeMapModeToStandard) {
      mapMode = 'standard';
    }
    colonyRouteActiveShipID = 0;
    newColonyRouteEligibleStartSectors = [];
    colonyRouteStartSector = 0;
    colonyRouteEndSector = 0;
    colonyRoutePath = [];
  }

  void deployBeacon() {
    Ship ship = player.currentShip;

    app.showTextEntryDialog('ENTER MESSAGE:', player.playerName.toUpperCase() + ' WAS HERE!', true, (btn, value) {
      if (btn == 'DONE') {
        app.showBanner('DEPLOYING BEACON...'); // NOTE: showBanner schedules a rebuildAll in the queue

        Inventory inv = ship.getInventoryItem('itemMarkerBeacon');

        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
          app.galaxyManager.deployMarkerBeacon(activeGalaxyID, activePlayerID, currentSectorNumber, player.currentShipID, inv.inventoryID, value, (result) {
            if (result == 'NOTENOUGHTURNS') {
            } else if (result == 'NOTENOUGHBEACONS') {
            } else if (result != ProtocolCodes.FAILURE && int.tryParse(result) != null) {
              SectorItem si = SectorItem();
              si.sectorItemID = int.tryParse(result)!;
              si.galaxyID = activeGalaxyID;
              si.sectorNumber = currentSectorNumber;
              si.itemKey = inv.itemKey;
              si.owningPlayerID = activePlayerID;
              si.owningPlayerName = player.playerName;
              si.owningCorporationID = player.corporationID;
              si.itemCount = 1;
              si.damagedCount = 0;
              si.itemData = value;
              si.deployDate = DateTime.now();

              currentSector.sectorItems.add(si);

              ship.spendInventoryByID(inv.inventoryID, 1);

              player.turnsLeft -= galaxy.getIntProperty('turnsToDeployMarkerBeacon');

              int _beaconDeployTurns = galaxy.getIntProperty('turnsToDeployMarkerBeacon');
              app.showFlushbarMessage('BEACON DEPLOYED! (' + _beaconDeployTurns.toString() + ' TURN' + (_beaconDeployTurns == 1 ? '' : 'S') + ' USED)');
            } else {
              app.showFlushbarMessage('UNABLE TO DEPLOY BEACON.');
            }

            app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
          });
        });
      }
    }, maxLength: 250);
  }

  Future attemptLaunch(bool changeDisplayToPlanetScreen, [Function? callbackFn]) async {
    launchAttemptInProgress = true;

    if (player.turnsLeft >= galaxy.getIntProperty('turnsToLaunch')) {
      app.galaxyManager.launchShip(activeGalaxyID, player.currentShipID, currentSectorNumber, player.currentShip.currentPlanetID, (result) {
        launchAttemptInProgress = false;

        if (result == 'LAUNCHSUCCESSFUL') {
          player.currentShip.currentPlanetID = 0;
          player.turnsLeft -= galaxy.getIntProperty('turnsToLaunch');

          if (changeDisplayToPlanetScreen) {
            display = 'sector';
            displaySubMode = '';
          }

          // current sector ships collecction is a separate cache object then the current ship (used for display purposes only)
          currentSectorShips.firstWhere((s) => s.shipID == player.currentShipID, orElse: () => Ship()).currentPlanetID = 0;

          if (player.currentShip.isTowingShip) {
            Ship towedShip = player.currentShip.towedShip;
            if (towedShip.isValid) {
              towedShip.currentPlanetID = 0;
            }
            towedShip = getCurrentSectorShip(player.currentShip.towingShipID);
            if (towedShip.isValid) {
              towedShip.currentPlanetID = 0;
            }
          }

          app.notifier.rebuildAll();

          if (callbackFn != null) {
            Future.delayed(Duration(milliseconds: 150), () {
              callbackFn();
            });
          }
        }
      });

      app.notifier.rebuildStage();
    } else {
      app.showFlushbarMessage('NOT ENOUGH TURNS LEFT TO LAUNCH');
    }
  }

  Future jettisonCargo(String itemKey, int invID, int amount, Function callbackFn) async {
    actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.jettisonCargo(activeGalaxyID, player.currentShipID, currentSectorNumber, itemKey, invID, amount, (result) {
        actionInProgress = false;

        Ship ship = player.currentShip;

        if (result.startsWith('1')) {
          List<String> rarr = result.split(Constants.TW_SEPARATOR);
          if (rarr.length > 1) {
            app.showFlushbarMessage(rarr[1]);
          }        

          if (invID > 0) {
            Inventory inv = ship.getInventoryItemByID(invID);

            if (inv.isValid) {
              inv.count -= amount;

              if (inv.count <= 0) {
                ship.removeInventory(invID);
              }
            }
          } else {
            if (itemKey == 'fuel') {
              ship.fuelHolds -= amount;
              if (ship.fuelHolds < 0) {
                ship.fuelHolds = 0;
              }
            } else if (itemKey == 'organics') {
              ship.organicsHolds -= amount;
              if (ship.organicsHolds < 0) {
                ship.organicsHolds = 0;
              }
            } else if (itemKey == 'equipment') {
              ship.equipmentHolds -= amount;
              if (ship.equipmentHolds < 0) {
                ship.equipmentHolds = 0;
              }
            } else if (itemKey == 'shields') {
              ship.shields -= amount;
              if (ship.shields < 0) {
                ship.shields = 0;
              }
            } else if (itemKey == 'fighters') {
              ship.fighters -= amount;
              if (ship.fighters < 0) {
                ship.fighters = 0;
              }
            } else if (itemKey == 'colonists') {
              if (amount > ship.colonistHolds) {
                amount = ship.colonistHolds;
              }

              ship.colonistHolds -= amount;

              player.alignment -= amount; // aligment always goes down when jettisoning colonists
            }
          }
        } else {
          app.showFlushbarMessage('UNABLE TO JETTISON CARGO');
        }

        app.clearBanner();
        callbackFn();
      });
    });

    app.showBanner('JETTISONING CARGO...');
  }

  void leaveCasino() {
    inCasino = false;
    display = 'port';
    displaySubMode = '';
    casinoGameStarted = false;
    casinoGameFinished = false;
    currentCasinoWager = 0;
  }

  void clearCasinoGame() {
    activeCasinoGame = '';
    inCasino = false;
    casinoGameStarted = false;
    casinoGameFinished = false;
    currentCasinoWager = 0;
  }

  void fireBloomMissile() {
    Inventory inv = player.currentShip.getInventoryItem('itemBloomMissile');
    int turnsNeeded = galaxy.getIntProperty('turnsToFireBloomMissile');

    if (inv.isValid && player.turnsLeft >= turnsNeeded) {
      void executeBloom(int claimAsCorporate) {
        actionInProgress = true;

        Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
          app.galaxyManager.fireBloomMissile(activeGalaxyID, player.currentShipID, currentSectorNumber, inv.inventoryID, claimAsCorporate, (result) {
            actionInProgress = false;
            if (result == 'NOTENOUGHTORPEDOES') {
              app.showFlushbarMessage('NOT ENOUGH MISSILES.');
            } else if (result == 'NOTENOUGHTURNS') {
              app.showFlushbarMessage('NOT ENOUGH TURNS REMAINING.');
            } else if (result == 'PROTECTEDSPACE') {
              app.showFlushbarMessage('CANNOT FIRE BLOOM MISSILE IN PROTECTED SPACE.');
            } else if (result == ProtocolCodes.FAILURE) {
              app.showFlushbarMessage('UNABLE TO FIRE BLOOM MISSILE.');
            } else if (result.isNotEmpty) {
              List<String> resultParts = result.split(Constants.TW_SEPARATOR);
              Planet planet = Planet.fromJson(jsonDecode(resultParts[0]));

              currentSector.planets.add(planet);
              player.turnsLeft -= turnsNeeded;
              player.alignment += int.parse(resultParts[1]);
              player.experience += int.parse(resultParts[2]);
              double navigationHazardConsumed = 0;
              if (resultParts.length > 3) {
                currentSector.navHaz = double.tryParse(resultParts[3]) ?? currentSector.navHaz;
              }
              if (resultParts.length > 4) {
                navigationHazardConsumed = double.tryParse(resultParts[4]) ?? 0;
              }

              player.currentShip.spendInventoryByID(inv.inventoryID, 1);

              doSectorVisitedDataUpdate(currentSector);

              // update operations planet data
              if (planet.owningCorporationID == 0) {
                operationsData['planets']?.add(planet);
              } else if (operationsData.containsKey('corpPlanets')) {
                operationsData['corpPlanets']?.add(planet);
              } else {
                operationsData.remove('corpPlanets');
              }

              String navigationHazardMessage = navigationHazardConsumed > 0 ? ' ${navigationHazardConsumed.toStringAsFixed(1)}% NAVHAZ CLEARED!' : '';
              if (currentSector.planets.length > galaxy.getIntProperty('maxPlanetsPerSector')) {
                app.showFlushbarMessage('CLASS ' + planet.planetClassKey + ' PLANET CREATED!$navigationHazardMessage THE SECTOR IS TOO CROWDED; A RANDOM PLANET WILL BE DESTROYED AT NEXT EXTURN!');
              } else {
                app.showFlushbarMessage('CLASS ' + planet.planetClassKey + ' PLANET CREATED!$navigationHazardMessage');
              }

              Future.delayed(Duration(milliseconds: 150), () {
                app.showTextEntryDialog('RENAME CLASS ${planet.planetClassKey.toUpperCase()} (${planet.planetClass.className.toUpperCase()}) PLANET:', planet.planetName, true, (btn, val) {
                  if (btn == 'DONE' && val.isNotEmpty) {
                    val = val.trim();

                    if (val == planet.planetName) {
                      evaluateQuests(operationsData['quests'], true);
                      return;
                    }

                    actionInProgress = true;

                    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
                      app.galaxyManager.renamePlanet(activeGalaxyID, player.currentShipID, currentSectorNumber, planet.planetID, val, (result) {
                        actionInProgress = false;

                        if (result == 'NAMEALREADYEXISTS') {
                          app.showFlushbarMessage('PLANET NAME ALREADY EXISTS. CHOOSE ANOTHER NAME.');
                        } else if (result == ProtocolCodes.SUCCESS) {
                          planet.planetName = val;

                          evaluateQuests(operationsData['quests'], true);
                        }

                        app.clearBanner();
                      });
                    });

                    app.showBanner('RENAMING PLANET...');
                  } else {
                    evaluateQuests(operationsData['quests'], true);
                  }
                });
              });
            }

            app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
          });
        });

        app.showBanner('LAUNCHING TORPEDO...');
      }

      if (player.corporationID > 0) {
        app.showSimpleDialog('CLAIM PLANET', 'Would you like to claim the newly created planet as PERSONAL or CORPORATE?', ['PERSONAL', 'CORPORATE'], (btn) {
          app.closeDialog();
          int claimAsCorporate = btn == 'CORPORATE' ? 1 : 0;
          executeBloom(claimAsCorporate);
        }, useDialog2: false);
      } else {
        executeBloom(0);
      }
    }
  }

  Future refreshQuests([Function? callbackFn]) async {
    SectorumApp app = SectorumApp.instance;
    SectorumGame game = SectorumApp.instance.game;

    await app.galaxyManager.getQuestsForPlayer(activeGalaxyID, activePlayerID, (result) {
      if (result != ProtocolCodes.FAILURE) {
        var list = jsonDecode(result);

        List<Quest> quests = [];

        for (dynamic d in list) {
          quests.add(Quest.fromJson(d));
        }

        game.operationsData['quests'] = quests;

        app.notifier.rebuildAll();

        if (callbackFn != null) {
          callbackFn();
        }
      }
    });
  }

  void evaluateQuests(List<Quest> quests, bool refreshQuestsFromServer) async {
    if (refreshQuestsFromServer) {
      await refreshQuests();
      quests = operationsData['quests'] ?? quests;
    }

    bool questCompleted = false;
    for (Quest q in quests) {
      if (q.questData != 'completed' && q.questData != 'claimed') {
        // Only checking for quests not marked claimed or complete, waste of time to check those

        if (q.evaluateQuest(activeGalaxyID, activePlayerID, currentSectorNumber)) {
          questCompleted = true;
          q.active = false;
          q.questData = 'completed';
          break; // At least one quest is now complete, stop here and send to server next
        }
      }
    }

    if (questCompleted) {
      // the client has determined that a quest is probalby completed, so go to server to verify
      app.galaxyManager.evaluateQuests(activeGalaxyID, activePlayerID, (result) {
        if (result != ProtocolCodes.FAILURE) {
          // Server should respond with a list of verified completed questIDs
          // refresh quest operations data with new data from server showing they are completed
          // display message to player that quest is complete, sending them to OPS screen to claim reward
          app.galaxyManager.getQuestsForPlayer(activeGalaxyID, activePlayerID, (result) {
            if (result != ProtocolCodes.FAILURE) {
              var list = jsonDecode(result);

              List<Quest> quests = [];

              for (dynamic d in list) {
                quests.add(Quest.fromJson(d));
              }

              operationsData['quests'] = quests;
            }
          });

          app.showFlushbarMessage('ONE OR MORE QUESTS COMPLETED! GO TO THE OPERATIONS SCREEN TO CLAIM YOUR REWARD!');
        }
      });
    }
  }

  void handleShipActionResultNotifications(ShipActionResult sar) {
    if (sar.cargoCacheRetrieved) {
      operationsDataOutOfDate = true;
      refreshQuests();
      app.showFlushbarMessage("JAX'S CARGO CACHE RETRIEVED! QUEST COMPLETE - GO TO OPERATIONS TO CLAIM YOUR REWARD!");
    }

    if (sar.discoveredHomeworldKey.isNotEmpty) {
      AlienClass? alienClass = alienClasses[sar.discoveredHomeworldKey];
      String speciesName = alienClass?.alienClassName.isNotEmpty == true
          ? alienClass!.alienClassName
          : sar.discoveredHomeworldKey;
      String worldName = alienClass?.homeworldName.isNotEmpty == true
          ? alienClass!.homeworldName
          : 'their homeworld';

      if (!player.homeworldsReached.split(',').contains(sar.discoveredHomeworldKey)) {
        player.homeworldsReached = player.homeworldsReached.isEmpty
            ? sar.discoveredHomeworldKey
            : '${player.homeworldsReached},${sar.discoveredHomeworldKey}';
      }

      app.showSimpleMessageDialog(
        'WELCOME TO ${worldName.toUpperCase()}',
        'The world of $worldName turns beneath your ship. This is the home of the $speciesName—the destination their travelers spoke of when they invited you to visit. Your arrival has been recorded among the galaxy\'s first encounters.',
      );
    }
  }

  void _markPlayerShipStateChanged() {
    _playerShipStateRevision++;
    operationsDataOutOfDate = true;
  }

  Future<Ship> refreshOwnedShipFromServer(int shipID) async {
    Ship currentShip = player.getShipByID(shipID);
    _markPlayerShipStateChanged();

    try {
      Ship snapshot = await app.galaxyManager.getPlayerShip(activeGalaxyID, shipID);
      if (!snapshot.isValid) {
        return currentShip;
      }

      Ship mergedShip = player.mergeShipFromServer(snapshot);
      for (Ship sectorShip in currentSectorShips) {
        if (sectorShip.shipID == shipID && !identical(sectorShip, mergedShip)) {
          sectorShip.mergeServerSnapshot(snapshot);
        }
      }

      return mergedShip;
    } catch (_) {
      // The raid result still contains enough data for the local fallback.
      // Do not hide a completed battle report if its follow-up refresh fails.
      return currentShip;
    }
  }

  void loadOperationsData([Function? callbackFn]) {
    const int loadCount = 6;
    int loadGeneration = ++_operationsLoadGeneration;
    int playerShipStateRevisionAtStart = _playerShipStateRevision;
    Set<String> completedLoads = {};

    void markLoadComplete(String key) {
      if (loadGeneration != _operationsLoadGeneration) {
        return;
      }

      completedLoads.add(key);

      if (completedLoads.length == loadCount) {
        operationsDataOutOfDate = _playerShipStateRevision != playerShipStateRevisionAtStart;
        callbackFn?.call();
      }
    }

    app.galaxyManager.getPlayerShips(activeGalaxyID).then((ships) {
      if (loadGeneration != _operationsLoadGeneration) {
        return;
      }

      if (ships.isNotEmpty) {
        player.mergeShipsFromServer(ships, responseIsStale: _playerShipStateRevision != playerShipStateRevisionAtStart);
      }

      markLoadComplete('ships');
    });

    app.galaxyManager.getPlayerPlanets(activeGalaxyID, (result) {
      if (loadGeneration != _operationsLoadGeneration) {
        return;
      }

      if (result != ProtocolCodes.FAILURE) {
        var list = jsonDecode(result);

        List<Planet> planets = [];

        for (dynamic d in list) {
          Planet p = Planet.fromJson(d);
          if (p.owningCorporationID == 0) {
            planets.add(p);
          }
        }

        operationsData['planets'] = planets;
        markLoadComplete('planets');
      }
    });

    app.galaxyManager.getPortsOwnedByPlayer(activeGalaxyID, (result) {
      if (loadGeneration != _operationsLoadGeneration) {
        return;
      }

      if (result != ProtocolCodes.FAILURE) {
        var list = jsonDecode(result);
        List<Port> ports = [];

        for (dynamic d in list) {
          ports.add(Port.fromJson(d));
        }

        operationsData['ports'] = ports;
        markLoadComplete('ports');
      }
    });

    app.galaxyManager.getTrackedShips(activeGalaxyID, (result) {
      if (loadGeneration != _operationsLoadGeneration) {
        return;
      }

      if (result != ProtocolCodes.FAILURE) {
        var list = jsonDecode(result);

        List<Ship> trackedShips = [];

        for (dynamic d in list) {
          trackedShips.add(Ship.fromJson(d));
        }

        operationsData['trackedships'] = trackedShips;
        markLoadComplete('trackedships');
      }
    });

    app.galaxyManager.getPlayerFightersAndMines(activeGalaxyID, (result) {
      if (loadGeneration != _operationsLoadGeneration) {
        return;
      }

      if (result != ProtocolCodes.FAILURE) {
        var list = jsonDecode(result);

        List<SectorItem> sectorItems = [];

        for (dynamic d in list) {
          sectorItems.add(SectorItem.fromJson(d));
        }

        List<SectorItem> fighters = [];
        List<SectorItem> mines = [];

        for (SectorItem si in sectorItems) {
          if (si.owningCorporationID == 0) {
            if (si.itemKey == 'fighters') {
              fighters.add(si);
            } else if (si.itemKey == 'itemSentryMine' || si.itemKey == 'itemTrackingMine') {
              mines.add(si);
            }
          }
        }

        operationsData['fighters'] = fighters;
        operationsData['mines'] = mines;
        markLoadComplete('fightersandmines');
      }
    });

    app.galaxyManager.getQuestsForPlayer(activeGalaxyID, activePlayerID, (result) {
      if (loadGeneration != _operationsLoadGeneration) {
        return;
      }

      if (result != ProtocolCodes.FAILURE) {
        var list = jsonDecode(result);

        List<Quest> quests = [];

        for (dynamic d in list) {
          quests.add(Quest.fromJson(d));
        }

        operationsData['quests'] = quests;
        markLoadComplete('quests');
      }
    });
  }

  void launchSubspaceProbe(int invID, int startSector) {
    Inventory inv = player.currentShip.getInventoryItemByID(invID);
    int turnsNeeded = galaxy.getIntProperty('turnsToLaunchSubspaceProbe');

    if (inv.isValid && player.turnsLeft >= turnsNeeded) {
      actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.launchSubspaceProbe(activeGalaxyID, player.currentShipID, currentSectorNumber, inv.inventoryID, startSector, (result) {
          actionInProgress = false;

          if (result != ProtocolCodes.FAILURE) {
            player.turnsLeft -= turnsNeeded;

            player.currentShip.spendInventoryByID(inv.inventoryID, 1);

            String vsdStr = result;

            List<String> vsds = vsdStr.split('|');

            List<int> newSectorsVisited = [];

            for (String str in vsds) {
              if (str.isNotEmpty) {
                VisitedSectorData vsd = VisitedSectorData(activeGalaxyID, activePlayerID);
                vsd.importString(str);
                if (!visitedSectorData.containsKey(vsd.sectorNumber)) {
                  newMapSectors.add(vsd.sectorNumber);
                  newSectorsVisited.add(vsd.sectorNumber);
                }

                visitedSectorData[vsd.sectorNumber] = vsd;
              }
            }

            int targetNewSectors = 0;

            if (inv.itemKey == 'itemSubspaceProbeCarbon') {
              targetNewSectors = 5;
            } else if (inv.itemKey == 'itemSubspaceProbeNitro') {
              targetNewSectors = 10;
            } else if (inv.itemKey == 'itemSubspaceProbeBlade') {
              targetNewSectors = 20;
            }

            String probeResults = 'YOUR PROBE DETECTED ' + newSectorsVisited.length.toString() + (targetNewSectors > 0 ? ' NEW' : '') + ' SECTORS BEFORE\nITS FUEL CELLS WERE DEPLETED.' + (newSectorsVisited.isEmpty ? '' : ' NEW SECTORS ARE MARKED IN YELLOW ON YOUR MAP: \n\n' + newSectorsVisited.join(', '));
            if (newSectorsVisited.length < targetNewSectors) {
              probeResults = 'YOUR PROBE DETECTED ' + newSectorsVisited.length.toString() + (targetNewSectors > 0 ? ' NEW' : '') + ' SECTORS BEFORE\nIT WAS DESTROYED BY AN ENEMY.' + (newSectorsVisited.isEmpty ? '' : ' NEW SECTORS ARE MARKED IN YELLOW ON YOUR MAP: \n\n' + newSectorsVisited.join(', '));
            }

            if (inv.itemKey == 'itemSubspaceProbeMini') {
              if (newSectorsVisited.isEmpty) {
                probeResults = 'YOUR PROBE RANDOMLY BOUNCED AROUND AND FOUND NOTHING NEW. YOU GET WHAT YOU PAY FOR!';
              } else {
                probeResults = 'YOUR PROBE RANDOMLY BOUNCED AROUND. NEW SECTORS FOUND:\n\n' + (newSectorsVisited.isEmpty ? 'NONE' : newSectorsVisited.join(', '));
              }
            }

            app.showSimpleDialog('PROBE RESULTS', probeResults, ['OK'], (p0) => null);
          } else {
            app.showFlushbarMessage('UNABLE TO LAUNCH PROBE.');
          }

          app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
        });
      });

      app.showBanner('LAUNCHING PROBE...');
    }
  }

  Future engageAutopilot(String apMode, Function(String)? callbackFn) async {
    if (autopilotPath.isNotEmpty) {
      int nextPathToMove = 0;

      int idx = autopilotPath.indexOf(currentSectorNumber);

      if (autopilotPath.length > (idx + 1)) {
        nextPathToMove = autopilotPath[idx + 1];
      }

      if (nextPathToMove > 0) {
        autopilotEngaged = true;

        List<int> apPath = autopilotPath.getRange(autopilotPath.indexOf(nextPathToMove), autopilotPath.length).toList();

        moveShip(currentSectorNumber, nextPathToMove, false, true, callbackFn, preferredPath: apPath, apMode: apMode);
      } else {
        clearAutopilot();

        if (callbackFn != null) {
          callbackFn('MOVECOMPLETE');
        }
      }
    }
  }

  bool isAutopilotPathValid() {
    if (autopilotPath.isNotEmpty) {
      if (autopilotPath.length >= 2) {
        if (autopilotPath.first == autopilotStartSector && autopilotPath.last == autopilotEndSector && autopilotStartSector != autopilotEndSector) {
          List<int> visitedPaths = [];

          visitedPaths.add(autopilotStartSector);

          for (int i = 0; i < autopilotPath.length - 1; i++) {
            VisitedSectorData? vsdFrom = getVisitedSectorDataForSector(autopilotPath[i]);
            VisitedSectorData? vsdTo = getVisitedSectorDataForSector(autopilotPath[i + 1]);

            if (vsdFrom == null || vsdTo == null) {
              return false;
            }

            if (!vsdFrom.warps.contains(vsdTo.sectorNumber)) {
              return false;
            }

            if (visitedPaths.contains(vsdTo.sectorNumber)) {
              return false;
            }

            visitedPaths.add(vsdTo.sectorNumber);
          }

          return true;
        } else {
          return false;
        }
      } else {
        return false;
      }
    } else {
      return false;
    }
  }

  Future placeShip(int sectorNumber, [String bannerMsg = 'MOVING SHIP']) async {
    actionInProgress = true;

    app.galaxyManager.placeShip(activeGalaxyID, player.currentShipID, sectorNumber, (result) async {
      actionInProgress = false;

      if (result != ProtocolCodes.FAILURE) {
        player.lastSectorNumber = player.currentSectorNumber;
        player.currentSectorNumber = sectorNumber;

        player.currentShip.lastSectorNumber = player.currentSectorNumber;
        player.currentShip.currentSectorNumber = sectorNumber;
        player.currentShip.currentPlanetID = 0;
        player.currentShip.currentPortID = 0;
        player.currentShip.sectorEntryStatus = 1;
        player.currentShip.sectorEntryReport = "";
        player.currentShip.failedOfferCount = 0;
        player.currentShip.failedOfferPortID = 0;

        currentSector = await app.galaxyManager.getSector(activeGalaxyID, sectorNumber);
        currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, sectorNumber, true, true, true);

        doSectorVisitedDataUpdate(currentSector);

        display = 'sector';
        displaySubMode = '';
        displayArgs.clear();
      } else {
        app.showFlushbarMessage('UNABLE TO MOVE SHIP.');
      }

      app.clearBanner();
    });

    app.showBanner(bannerMsg);
  }

  Future moveShip(int fromSn, int toSn, bool usingWormDrive, bool usingAutopilot, Function(String)? callbackFn,
      {List<int>? preferredPath, String apMode = 'NONE', bool usingCompass = false, bool avoidedSectorWarningAccepted = false}) async {
    int turnsNeeded = player.currentShip.turnsNeededToWarp;
    int fuelNeeded = 0;

    List<int> wormOrAutoPath = [];

    if (player.currentShip.currentPortID > 0) {
      clearAutopilot();
      app.showFlushbarMessage('YOU CANNOT WARP WHILE DOCKED AT A PORT.');
      app.notifier.rebuildAll();
      return;
    } else if (player.currentShip.currentPlanetID > 0) {
      clearAutopilot();
      app.showFlushbarMessage('YOU CANNOT WARP WHILE ON A PLANET.');
      app.notifier.rebuildAll();
      return;
    } else if (player.currentShip.isBeingTowed) {
      clearAutopilot();
      app.showFlushbarMessage('YOU CANNOT MOVE WHILE BEING TOWED.');
      app.notifier.rebuildAll();
      return;
    }

    MapNote? destinationNote = mapNotes != null ? mapNotes![toSn] : null;
    if (destinationNote?.requiresManualEntryWarning(usingAutopilot: usingAutopilot, warningAccepted: avoidedSectorWarningAccepted) ?? false) {
      String noteText = destinationNote!.notes.trim().isNotEmpty ? '\n\nNote: "${destinationNote.notes.trim()}"' : '';
      app.showSimpleDialog(
        'AVOIDED SECTOR',
        'Sector #$toSn is marked to avoid.$noteText\n\nEnter this sector anyway?',
        ['ENTER ANYWAY', 'CANCEL'],
        (btn) {
          if (btn == 'ENTER ANYWAY') {
            moveShip(
              fromSn,
              toSn,
              usingWormDrive,
              usingAutopilot,
              callbackFn,
              preferredPath: preferredPath,
              apMode: apMode,
              usingCompass: usingCompass,
              avoidedSectorWarningAccepted: true,
            );
          }
        },
        type: 'mediumLandscapeDialog',
        topLeftImage: 'assets/images/warningicon.png',
        topRightImage: 'assets/images/warningicon.png',
      );
      return;
    }

    if (usingCompass) {
      fuelNeeded = 0;
    } else if (usingWormDrive) {
      if (!player.currentShip.hasWormDrive) {
        app.showFlushbarMessage('WORM DRIVE IS REQUIRED FOR THIS JUMP.');
        return;
      }

      if (player.currentShip.isTowingShip) {
        app.showFlushbarMessage('YOU CANNOT USE THE WORM DRIVE WHILE TOWING A SHIP.');
        return;
      }

      wormOrAutoPath = preferredPath ?? getShortestPathBetweenSectors(fromSn, toSn, false, true);

      if (wormOrAutoPath.isEmpty) {
        app.showFlushbarMessage('SHIP CANNOT JUMP TO THIS SECTOR.');
      }

      fuelNeeded = galaxy.getIntProperty('fuelPerWormDriveJump') * wormOrAutoPath.length;
    } else if (usingCompass) {
      if (!player.currentShip.hasInventory('artifactCelestialCompass')) {
        app.showFlushbarMessage('A CELESTIAL COMPASS IS REQUIRED FOR THIS JUMP.');
        return;
      }

      if (player.currentShip.isTowingShip || player.currentShip.isBeingTowed) {
        app.showFlushbarMessage('YOU CANNOT USE THE CELESTIAL COMPASS WHILE TOWING A SHIP OR BEING TOWED.');
        return;
      }

      wormOrAutoPath = preferredPath ?? getShortestPathBetweenSectors(fromSn, toSn, false, true);

      if (wormOrAutoPath.isEmpty) {
        app.showFlushbarMessage('SHIP CANNOT JUMP TO THIS SECTOR.');
      }
    } else if (usingAutopilot) {
      if (preferredPath == null || preferredPath.isEmpty) {
        app.showFlushbarMessage('AUTOPILOT PATH IS NOT SET OR IS INVALID');
        return;
      }

      wormOrAutoPath = preferredPath;

      turnsNeeded = turnsNeeded * wormOrAutoPath.length;
    }

    bool gravitySpherePresent = currentSectorShips.where((s) => s.currentPlanetID == 0 && s.currentPortID == 0 && !s.disabled && !s.cloaked && s.owningPlayerID != activePlayerID && s.hasInventory('artifactGravitySphere')).isNotEmpty;
    bool quantumKeyPresent = currentSectorShips.where((s) => s.currentPlanetID == 0 && s.currentPortID == 0 && !s.disabled && !s.cloaked && s.owningPlayerID != activePlayerID && (player.corporationID == 0 || s.owningCorporationID != player.corporationID) && s.hasInventory('artifactQuantumKey')).isNotEmpty;

    if (player.turnsLeft >= turnsNeeded && player.currentShip.fuelHolds >= fuelNeeded) {
      actionInProgress = true;
      clearCasinoGame();

      if (usingAutopilot) {
        app.showBanner('ENGAGING AUTOPILOT...');
      } else {
        app.showBanner('WARPING TO SECTOR #' + toSn.toString() + '...'); // NOTE: showBanner schedules a rebuildAll in the queue
      }

      newMapSectors.remove(toSn);

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.moveShip(activeGalaxyID, player.currentShip.shipID, toSn, usingWormDrive, usingAutopilot, (wormOrAutoPath.isNotEmpty ? wormOrAutoPath.join('_') : 'NONE'), apMode, usingCompass, (result) async {
          alienLastAttackedInSectorNumber = 0;
          alienAttackSectorNumber = 0;
          actionInProgress = false;

          if (!result.startsWith(ProtocolCodes.FAILURE)) {
            if (result == 'NOTENOUGHTURNS') {
              app.showFlushbarMessage('UNABLE TO MOVE SHIP. NOT ENOUGH TURNS REMAINING.');
            } else if (result == 'NOTENOUGHFUEL') {
              app.showFlushbarMessage('UNABLE TO MOVE SHIP. NOT ENOUGH FUEL REMAINING.');
            } else if (result == 'INBATTLE') {
              app.showFlushbarMessage('UNABLE TO MOVE SHIP. SHIP IS IN BATTLE.');
            } else if (!result.contains('NOENTRYREPORT')) {
              List<String> rarr = result.split(Constants.TW_SEPARATOR);
              String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
              ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

              if (sar.actionTerminated) {
                // we did not move; likely due to a tractor beam or something that blocked us
                if (sar.podded) {
                  // load the new ship sector info (this will load the updated player turns)
                  player = await app.galaxyManager.getPlayer(activeGalaxyID);
                  currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
                  currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
                } else if (sar.killed || sar.disabled) {
                  //gameOver = true;
                  // we will set this after they view the report
                } else {
                  // A tractor beam can reject the move after ion cannons damage the ship.
                  // Reload the persisted ship so cockpit stats match the battle report immediately.
                  await refreshOwnedShipFromServer(player.currentShipID);
                }

                showSectorEntryReport(result);
                app.clearBanner();

                return;
              }

              player.turnsLeft -= turnsNeeded;
              player.currentShip.fuelHolds -= fuelNeeded;
              player.lastSectorNumber = player.currentSectorNumber;
              player.currentSectorNumber = toSn;
              player.currentShip.currentSectorNumber = toSn;
              player.currentShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
              player.currentShip.lastSectorNumber = fromSn;

              if (sar.podded) {
                // load the new ship sector info (this will load the updated player turns)
                player = await app.galaxyManager.getPlayer(activeGalaxyID);
                currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
                currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
              } else if (sar.killed || sar.disabled) {
                //gameOver = true;
                // we will set this after they view the report
              } else {
                int sectorEntryStatus = sar.sectorEntryStatus;
                int stoppingSector = sar.stoppingSector > 0 ? sar.stoppingSector : sar.sectorNumber;

                player.currentSectorNumber = stoppingSector;
                player.currentShip.currentSectorNumber = stoppingSector;
                player.currentShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;

                player.turnsLeft = sar.turnsLeft >= 0 ? sar.turnsLeft : player.turnsLeft;
                player.currentShip.fuelHolds = sar.fuelHolds >= 0 ? sar.fuelHolds : player.currentShip.fuelHolds;

                // if we are in autopilot, we may have stopped half way through the manouver, so we check the actual sn

                // we've probably cleared mines and such, so we reload
                currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
                currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);

                // we reload the ship because we could have expended personnel, shields, goods, weapons, etc...; we just reload
                // the whole thing to be safe
                Ship updatedShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
                updatedShip.sectorEntryStatus = sectorEntryStatus;
                player.ships[player.currentShipID] = updatedShip;

                if (player.currentShip.isTowingShip) {
                  // player towed ship
                  Ship towedShip = player.currentShip.towedShip;
                  if (towedShip.isValid) {
                    towedShip.currentSectorNumber = player.currentShip.currentSectorNumber;
                    towedShip.lastSectorNumber = player.currentShip.lastSectorNumber;
                  }

                  // sector ships
                  towedShip = getCurrentSectorShip(player.currentShip.towingShipID);
                  if (towedShip.isValid) {
                    towedShip.currentSectorNumber = player.currentShip.currentSectorNumber;
                    towedShip.lastSectorNumber = player.currentShip.lastSectorNumber;
                  }
                }

                doSectorVisitedDataUpdate(currentSector);

                evaluateQuests(operationsData['quests'], false);
                handleShipActionResultNotifications(sar);
              }

              showSectorEntryReport(result);
            } else {
              List<String> rarr = result.split(Constants.TW_SEPARATOR);
              String shipActionResultJson = rarr[1].replaceAll('[QUOTE]', '"');
              ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultJson));

              if (sar.actionTerminated) {
                // this shouldn't really ever happen - if we terminated, it is because we were blocked and should have an entry report
                app.clearBanner();
                return;
              }

              player.turnsLeft -= turnsNeeded;
              player.currentShip.fuelHolds -= fuelNeeded;

              if (gravitySpherePresent) {
                player.currentShip.fuelHolds -= (player.currentShip.fuelHolds * .25).floor();
              }

              if (quantumKeyPresent) {
                player.currentShip.credits -= (player.currentShip.credits * .25).floor();
              }

              player.lastSectorNumber = player.currentSectorNumber;
              player.currentSectorNumber = toSn;
              player.currentShip.currentSectorNumber = toSn;
              player.currentShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
              player.currentShip.lastSectorNumber = fromSn;

              player.turnsLeft = sar.turnsLeft >= 0 ? sar.turnsLeft : player.turnsLeft;
              player.currentShip.fuelHolds = sar.fuelHolds >= 0 ? sar.fuelHolds : player.currentShip.fuelHolds;

              player.currentSectorNumber = sar.sectorNumber;
              player.currentShip.currentSectorNumber = sar.sectorNumber;
              player.currentShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;

              // nothing happened - so load the current sector info
              currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
              currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);

              if (player.currentShip.stealthModeEnabled) {
                if (currentSector.isImperialSpace || currentSector.safeZone) {
                  player.currentShip.stealthModeEnabled = false;
                } else if (player.currentShip.fuelHolds < galaxy.getIntProperty('stealthMovementFuelCost')) {
                  player.currentShip.stealthModeEnabled = false;
                } else {
                  player.currentShip.fuelHolds -= galaxy.getIntProperty('stealthMovementFuelCost');
                }
              } else {
                if (player.showTips && !app.viewedTips) {
                  showTips();
                }
              }

              doSectorVisitedDataUpdate(currentSector);

              evaluateQuests(operationsData['quests'], false); // check for completed quests
              handleShipActionResultNotifications(sar);

              if (player.currentShip.isTowingShip) {
                // player towed ship
                Ship towedShip = player.currentShip.towedShip;
                if (towedShip.isValid) {
                  towedShip.currentSectorNumber = player.currentShip.currentSectorNumber;
                  towedShip.lastSectorNumber = player.currentShip.lastSectorNumber;
                }

                // sector ships
                towedShip = getCurrentSectorShip(player.currentShip.towingShipID);
                if (towedShip.isValid) {
                  towedShip.currentSectorNumber = player.currentShip.currentSectorNumber;
                  towedShip.lastSectorNumber = player.currentShip.lastSectorNumber;
                }
              }

              if (usingAutopilot && apMode == 'standard' && currentSectorNumber != autopilotEndSector) {
                // Standard autopilot stopped early — build enriched reason text
                List<String> reasons = [];

                // Port details
                if (currentSector.hasPort && currentSector.port != null) {
                  Port port = currentSector.port!;
                  List<String> buys = [];
                  List<String> sells = [];
                  if (port.fuelMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER) buys.add('Fuel');
                  if (port.fuelMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER) sells.add('Fuel');
                  if (port.organicsMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER) buys.add('Organics');
                  if (port.organicsMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER) sells.add('Organics');
                  if (port.equipmentMarketType == Constants.MARKET_TYPE_BUY_FROM_PLAYER) buys.add('Equipment');
                  if (port.equipmentMarketType == Constants.MARKET_TYPE_SELL_TO_PLAYER) sells.add('Equipment');
                  String tradeInfo = '';
                  if (buys.isNotEmpty) tradeInfo += 'BUYS ${buys.join(', ')}';
                  if (sells.isNotEmpty) tradeInfo += (tradeInfo.isNotEmpty ? ' / ' : '') + 'SELLS ${sells.join(', ')}';
                  String portDetail = '${port.portName} (${port.portClassification}' + (tradeInfo.isNotEmpty ? ' — $tradeInfo' : '') + ')';
                  reasons.add('\u2666 Port: $portDetail');
                }

                // Planet details
                if (currentSector.planets.isNotEmpty) {
                  List<String> planetDescs = [];
                  for (Planet p in currentSector.planets) {
                    String desc = p.planetName;
                    if (p.citadelLevel > 0) desc += ' (Lvl ${p.citadelLevel} Citadel)';
                    if (p.owningPlayerName.isNotEmpty) desc += ' [${p.owningPlayerName}]';
                    planetDescs.add(desc);
                  }
                  reasons.add('\u2666 Planet${currentSector.planets.length > 1 ? 's' : ''}: ${planetDescs.join(', ')}');
                }

                // Ship details
                List<Ship> otherShips = currentSectorShips.where((s) =>
                    s.currentPlanetID == 0 && s.currentPortID == 0 &&
                    !s.disabled && !s.cloaked &&
                    s.owningPlayerID != activePlayerID).toList();
                if (otherShips.isNotEmpty) {
                  int hostileCount = otherShips.where((s) {
                    return s.isHostileToPlayer(player);
                  }).length;
                  String shipDesc = '${otherShips.length} ship${otherShips.length > 1 ? 's' : ''} detected';
                  if (hostileCount > 0 && hostileCount < otherShips.length) {
                    shipDesc += ' ($hostileCount hostile)';
                  } else if (hostileCount == otherShips.length) {
                    shipDesc += ' (hostile)';
                  }
                  reasons.add('\u2666 Ships: $shipDesc');
                }

                // Map notes
                if (mapNotes != null && mapNotes!.containsKey(currentSectorNumber)) {
                  MapNote note = mapNotes![currentSectorNumber]!;
                  if (note.notes.isNotEmpty) {
                    reasons.add('\u2666 Note: "${note.notes}"');
                  }
                }

                String reasonText = reasons.isNotEmpty
                    ? reasons.join('\n')
                    : 'Obstruction detected in this sector.';

                bool hasSpectroScanner = player.currentShip.hasInventory('itemSpectrographicScanner');
                int scanTurnCost = galaxy.getIntProperty('turnsToRunSpectrographicScanner');
                bool canScan = hasSpectroScanner && player.turnsLeft >= scanTurnCost;
                bool canDock = currentSector.hasPort && currentSector.port != null && currentSector.port!.isValid && player.currentShip.currentPortID == 0;
                bool canLand = currentSector.planets.isNotEmpty && player.currentShip.currentPlanetID == 0;

                List<String> haltButtons = [];
                haltButtons.add('PEEK');
                if (canScan) haltButtons.add('SCAN');
                if (canDock) haltButtons.add('DOCK');
                if (canLand) haltButtons.add('LAND');
                haltButtons.addAll(['CONTINUE', 'STOP HERE']);

                _showAutopilotHaltDialog(apMode, callbackFn, currentSectorNumber, reasonText, haltButtons, canScan, scanTurnCost);
              } else if (currentSectorNumber == autopilotEndSector) {
                clearAutopilot();
                display = 'sector';
                displaySubMode = '';
                displayArgs.clear();
              }

              Future.delayed(Duration(milliseconds: 150), doCommunicationsOfficerChecks);

              if (centerMapOnShipFn != null) {
                centerMapOnShipFn!();
              }
            }
          } else {
            clearAutopilot();
            player.currentShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
            app.showFlushbarMessage('UNABLE TO MOVE SHIP.');
          }

          app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
        }, allowRedSectors: usingAutopilot && autopilotUsingRed, requestedDestinationSector: usingAutopilot ? autopilotEndSector : toSn);
      });
    } else {
      clearAutopilot();

      if (player.turnsLeft < turnsNeeded) {
        if (usingAutopilot) {
          app.showFlushbarMessage('NOT ENOUGH TURNS REMAINING TO EXECUTE AUTOPILOT PATH');
        } else {
          app.showFlushbarMessage('UNABLE TO MOVE SHIP. NOT ENOUGH TURNS REMAINING.');
        }
      } else if (player.currentShip.fuelHolds < fuelNeeded) {
        app.showFlushbarMessage('UNABLE TO MOVE SHIP. NOT ENOUGH FUEL REMAINING.');
      }
    }
  }

  /// Helper: shows the enriched autopilot halt dialog with PEEK, SCAN, DOCK, LAND, CONTINUE, STOP HERE buttons.
  void _showAutopilotHaltDialog(String apMode, Function(String)? callbackFn, int sectorNumber, String reasonText, List<String> haltButtons, bool canScan, int scanTurnCost) {
    app.showSimpleDialog(
      'AUTOPILOT HALTED',
      'Sector #$sectorNumber\n\n$reasonText',
      haltButtons,
      (btn) {
        if (btn == 'PEEK') {
          // Show sector display as a read-only overlay, with Continue/Stop buttons
          app.closeDialog();
          Future.delayed(Duration(milliseconds: 150), () {
            display = 'sector';
            displaySubMode = '';
            displayArgs.clear();
            app.notifier.rebuildGameScreen();

            // After a short delay to let the UI rebuild, re-show the halt dialog
            Future.delayed(Duration(milliseconds: 300), () {
              // Remove PEEK from buttons to avoid stacking
              List<String> peekButtons = ['CONTINUE', 'STOP HERE'];
              if (canScan) peekButtons.insert(0, 'SCAN');
              if (currentSector.hasPort && currentSector.port != null && currentSector.port!.isValid && player.currentShip.currentPortID == 0) peekButtons.insert(peekButtons.length - 2, 'DOCK');
              if (currentSector.planets.isNotEmpty && player.currentShip.currentPlanetID == 0) peekButtons.insert(peekButtons.length - 2, 'LAND');

              _showAutopilotHaltDialog(apMode, callbackFn, sectorNumber, reasonText, peekButtons, canScan, scanTurnCost);
            });
          });
        } else if (btn == 'SCAN') {
          // Scan the current sector for detailed intel
          app.showBanner('SCANNING SECTOR #$sectorNumber...');

          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
            app.galaxyManager.runSpectrographicScanner(activeGalaxyID, player.currentShip.shipID, sectorNumber, (scanResult) {
              app.clearBanner();

              if (scanResult != null && scanResult != ProtocolCodes.FAILURE) {
                player.turnsLeft -= scanTurnCost;

                dynamic map = jsonDecode(scanResult);
                Sector scannedSector = Sector.fromJson(map);
                doSectorVisitedDataUpdate(scannedSector);

                // Show full spectro scanner widget with Continue/Stop Here buttons
                app.showCustomWidgetDialog(
                  SpectrographicScannerWidget(
                    scannedSector,
                    actionButtons: ['CONTINUE', 'STOP HERE'],
                    turnsUsed: scanTurnCost,
                    actionCallbackFn: (postScanBtn) {
                      if (postScanBtn == 'CONTINUE') {
                        _autopilotContinueWithNavSentinel(apMode, callbackFn, sectorNumber);
                      } else {
                        clearAutopilot();
                        display = 'sector';
                        app.notifier.rebuildGameScreen();
                      }
                    },
                  ),
                  app.portraitDisplay ? app.stageContentWidth * .99 : app.stageContentWidth * .8,
                  app.portraitDisplay ? app.stageContentHeight * .95 : app.stageContentHeight * .8,
                );
              } else {
                app.showFlushbarMessage('UNABLE TO COMPLETE SCAN.');
                // Re-show the halt dialog without SCAN
                List<String> retryButtons = ['CONTINUE', 'STOP HERE'];
                _showAutopilotHaltDialog(apMode, callbackFn, sectorNumber, reasonText, retryButtons, false, scanTurnCost);
              }
            });
          });
        } else if (btn == 'DOCK') {
          // Navigate to port display — autopilot remains set so player can resume from star map
          clearAutopilot();
          display = 'port';
          displaySubMode = '';
          displayArgs.clear();
          displayArgs['portid'] = currentSector.port!.portID;
          app.notifier.rebuildGameScreen();
        } else if (btn == 'LAND') {
          // Navigate to planet display — autopilot remains set so player can resume from star map
          clearAutopilot();
          if (currentSector.planets.length == 1) {
            display = 'planet';
            displayArgs.clear();
            displayArgs['planetid'] = currentSector.planets.first.planetID;
            app.notifier.rebuildGameScreen();
          } else {
            // Multiple planets — just go to sector display so player can pick
            display = 'sector';
            displaySubMode = '';
            displayArgs.clear();
            app.notifier.rebuildGameScreen();
          }
        } else if (btn == 'CONTINUE') {
          _autopilotContinueWithNavSentinel(apMode, callbackFn, sectorNumber);
        } else {
          // STOP HERE
          clearAutopilot();
          display = 'sector';
          app.notifier.rebuildGameScreen();
        }
      },
      type: 'largeLandscapeDialog',
      forceTextStyle: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
      contentAlignment: Alignment.topCenter,
    );
  }

  /// Helper: checks nav sentinel before continuing autopilot from a stopped sector.
  void _autopilotContinueWithNavSentinel(String apMode, Function(String)? callbackFn, int fromSectorNumber) {
    if (player.currentShip.hasInventory('itemNavSentinel') &&
        (player.currentShip.hasInventory('itemGravityScanner') || player.currentShip.hasInventory('itemSpectrographicScanner'))) {
      int idx = autopilotPath.indexOf(fromSectorNumber);
      int nextSector = (idx >= 0 && autopilotPath.length > (idx + 1)) ? autopilotPath[idx + 1] : 0;

      if (nextSector > 0) {
        app.galaxyManager.navSentinelScan(activeGalaxyID, player.currentShip.shipID, nextSector, (scanResult) {
          if (scanResult != null && scanResult.startsWith('DANGER')) {
            List<String> parts = scanResult.split('|');
            bool hasSpectro = parts.length > 1 && parts[1] == '1';
            int fighterCount = parts.length > 2 ? int.tryParse(parts[2]) ?? 0 : 0;
            int mineCount = parts.length > 3 ? int.tryParse(parts[3]) ?? 0 : 0;
            double navHaz = parts.length > 4 ? double.tryParse(parts[4]) ?? 0 : 0;

            String warningMsg;
            if (hasSpectro) {
              List<String> threats = [];
              if (fighterCount > 0) threats.add('Enemy fighters ($fighterCount)');
              if (mineCount > 0) threats.add('Sentry mines ($mineCount)');
              if (navHaz > 0) threats.add('Navigation hazard (${navHaz.toStringAsFixed(1)}%)');
              warningMsg = 'NAV SENTINEL ALERT — Sector #$nextSector:\n• ${threats.join('\n• ')}\n\nProceed with caution?';
            } else {
              warningMsg = 'NAV SENTINEL ALERT — Anomaly detected in Sector #$nextSector.\n\nProceed?';
            }

            app.showSimpleDialog('NAV SENTINEL', warningMsg, ['YES', 'NO'], (navBtn) {
              if (navBtn == 'YES') {
                engageAutopilot(apMode, callbackFn);
              } else {
                clearAutopilot();
                display = 'sector';
                app.notifier.rebuildGameScreen();
              }
            });
          } else {
            // Scan clear — continue autopilot
            engageAutopilot(apMode, callbackFn);
          }
        });
      } else {
        engageAutopilot(apMode, callbackFn);
      }
    } else {
      // No nav sentinel — just continue autopilot
      engageAutopilot(apMode, callbackFn);
    }
  }

  Future doCommunicationsOfficerChecks() async {
    if (player.currentShip.hasInventory('crewCommunicationsOfficer')) {
      app.galaxyManager.doCommunicationsOfficerChecks(activeGalaxyID, player.currentShipID, currentSectorNumber, (result) {
        if (result != ProtocolCodes.FAILURE) {
          List<String> checkArr = result.split('.');

          int sn = int.parse(checkArr[0]);
          bool adventuresFound = checkArr[1] == ProtocolCodes.SUCCESS;
          bool shipsFound = checkArr[2] == ProtocolCodes.SUCCESS;

          if (adventuresFound && shipsFound) {
            currentSector.nearbyAdventure = true;
            currentSector.nearbyShip = true;
          } else if (adventuresFound) {
            currentSector.nearbyAdventure = true;
          } else if (shipsFound) {
            currentSector.nearbyShip = true;
          }

          if (adventuresFound || shipsFound) {
            app.notifier.rebuildGameScreen();
          }
        }
      });
    }
  }

  Future showLandingReport(Planet planet, String landingReport) async {
    Ship ship = player.currentShip;

    List<String> rarr = landingReport.split(Constants.TW_SEPARATOR);
    String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
    ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

    List<String> battleButtons = ['DONE'];

    customWidgetOverlay = BattleReportWidget(
      title: 'LANDING REPORT: ' + planet.planetName.toUpperCase(),
      width: app.stageContentWidth * .85,
      height: app.stageContentHeight * .85,
      reportData: rarr[0],
      sectorEntryReport: true,
      img: 'assets/images/launchship.png',
      buttons: battleButtons,
      outcomeTitle: combat.getCombatOutcomeTitle(sar.attackerResult, sar.defenderResult, defenderLabel: planet.planetName.toUpperCase()),
      outcomeColor: combat.getCombatOutcomeColor(sar.attackerResult, sar.defenderResult),
      viewReportCompleteFn: (btn) {
        if (btn == 'DONE') {
          app.galaxyManager.clearLandingReport(activeGalaxyID, player.currentShipID, (_) {});
          ship.landingEntryReport = '';

          bool shipDestroyed = sar.killed;

          if (shipDestroyed) {
            gameOver = true;
            app.user.galaxies.remove(activeGalaxyID);
            if (galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
              app.user.galaxies.add(activeGalaxyID * -1);
            }
          }

          app.closePopups();
        }
      },
    );
    showingCustomWidgetOverlay = true;
    app.notifier.rebuildGameScreen();
  }

  Future showPortAttackReport(Port port, String attackReport) async {
    Ship ship = player.currentShip;

    List<String> rarr = attackReport.split(Constants.TW_SEPARATOR);

    String attackResult = rarr[0];

    String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
    ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

    List<String> battleButtons = ['DONE'];

    customWidgetOverlay = BattleReportWidget(
      title: 'ATTACK REPORT: ' + port.portName.toUpperCase(),
      width: app.stageContentWidth * .85,
      height: app.stageContentHeight * .85,
      reportData: attackResult,
      sectorEntryReport: true,
      img: 'assets/images/launchship.png',
      buttons: battleButtons,
      outcomeTitle: combat.getCombatOutcomeTitle(sar.attackerResult, sar.defenderResult, defenderLabel: port.portName.toUpperCase()),
      outcomeColor: combat.getCombatOutcomeColor(sar.attackerResult, sar.defenderResult),
      viewReportCompleteFn: (btn) {
        if (btn == 'DONE') {
          app.galaxyManager.clearLandingReport(activeGalaxyID, player.currentShipID, (_) {});

          String shipResult = sar.attackerResult;
          String portResult = sar.defenderResult;

          bool shipDestroyed = shipResult == 'KILLED';
          bool portDestroyed = portResult == 'DESTROYED';

          if (shipDestroyed) {
            gameOver = true;
            app.user.galaxies.remove(activeGalaxyID);
            if (galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
              app.user.galaxies.add(activeGalaxyID * -1);
            }
            app.galaxyManager.getMapNotes(activeGalaxyID, (result) {
              if (result != ProtocolCodes.FAILURE) {
                SectorumGame game = SectorumApp.instance.game;
                game.mapNotes = {};

                List<dynamic> list = jsonDecode(result);

                for (dynamic d in list) {
                  MapNote mapNote = MapNote.fromJson(d);

                  game.mapNotes![mapNote.sectorNumber] = mapNote;
                }
              }
            });
          }

          if (portDestroyed) {
            currentSector.navHaz += 5;
            if (currentSector.navHaz > 100) {
              currentSector.navHaz = 100;
            }
          }

          app.closePopups();
        }
      },
    );
    showingCustomWidgetOverlay = true;
    app.notifier.rebuildGameScreen();
  }

  Future showSectorEntryReport(String entryReport) async {
    if (entryReport.isEmpty) {
      return;
    }

    List<String> rarr = entryReport.split(Constants.TW_SEPARATOR);
    entryReport = rarr[0]; // the text report

    if (rarr.length == 1) {
      app.showSimpleDialog(
        'SHIP ACTION REPORT',
        entryReport.replaceAll('\\n', '\n'),
        ['OK'],
        (_) {
          app.galaxyManager.clearSectorEntryReport(activeGalaxyID, player.currentShipID, (_) {});
          player.currentShip.sectorEntryReport = '';
          app.closeDialog();
        },
        type: 'largeLandscapeDialog',
        forceTextStyle: TextStyles.DISPLAY_TEXT_SMALL,
        contentAlignment: Alignment.topCenter,
      );
      return;
    }

    String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
    ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

    bool shipDestroyed = sar.destroyed;
    bool shipDisabled = sar.disabled;
    bool shipPodded = sar.podded;

    int sectorEntryStatus = shipDestroyed || shipPodded ? 0 : sar.sectorEntryStatus;
    int lastSector = player.lastSectorNumber; // the sector we came from
    int entrySector = player.currentSectorNumber; // the sector we tried to enter

    Ship ship = player.currentShip;

    bool shipCanMove = player.turnsLeft >= ship.turnsNeededToWarp;

    List<String> battleButtons = [];

    if (sar.actionTerminated) {
      battleButtons.add('DONE');
    } else if (shipPodded) {
      battleButtons.add('DONE');
    } else if (shipDestroyed) {
      battleButtons.add('DONE');
    } else if (sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_IN_SECTOR) {
      battleButtons.add('DONE');
    } else if (sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_STAY_OR_GO_FINAL) {
      battleButtons.add('STAY IN SECTOR');

      battleButtons.add('RETURN TO SECTOR #' + lastSector.toString() + (shipCanMove ? '' : 'DISABLED'));
    } else if (sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_DEFENSIVE_FIGHTERS_CHALLENGE) {
      bool shipCanMove = player.turnsLeft >= ship.turnsNeededToWarp;

      battleButtons.add('ATTACK');
      battleButtons.add('RETURN TO SECTOR #' + lastSector.toString() + (shipCanMove ? '' : 'DISABLED'));
    } else if (sectorEntryStatus == Constants.SECTOR_ENTRY_STATUS_TOLL_FIGHTERS_CHALLENGE) {
      bool shipCanMove = player.turnsLeft >= ship.turnsNeededToWarp;
      int tollDemanded = sar.tollDemanded;
      bool canPayToll = ship.credits >= tollDemanded;

      battleButtons.add('PAY TOLL (\$' + tollDemanded.toString() + ')' + (canPayToll ? '' : 'DISABLED'));
      battleButtons.add('ATTACK');
      battleButtons.add('RETURN TO SECTOR #' + lastSector.toString() + (shipCanMove ? '' : 'DISABLED'));
    }

    customWidgetOverlay = BattleReportWidget(
      title: 'SHIP ACTION REPORT' + (shipPodded ? ' (#' + lastSector.toString() + ')' : ' (#' + entrySector.toString() + ')') + ':',
      width: app.stageContentWidth * .85,
      height: app.stageContentHeight * .85,
      reportData: entryReport,
      sectorEntryReport: true,
      img: 'assets/images/launchship.png',
      buttons: battleButtons,
      outcomeTitle: combat.getCombatOutcomeTitle(sar.attackerResult, sar.defenderResult),
      outcomeColor: combat.getCombatOutcomeColor(sar.attackerResult, sar.defenderResult),
      viewReportCompleteFn: (btn) {
        if (btn == 'DONE') {
          app.galaxyManager.clearSectorEntryReport(activeGalaxyID, player.currentShipID, (_) {});
          ship.sectorEntryReport = '';

          app.closePopups();

          if (shipPodded) {
            // do nothing - we have reloaded a new location already; just close the popups
          } else if (shipDestroyed || shipDisabled) {
            gameOver = true;
            app.user.galaxies.remove(activeGalaxyID);
            if (galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
              app.user.galaxies.add(activeGalaxyID * -1);
            }
          }
          app.galaxyManager.getMapNotes(activeGalaxyID, (result) {
            if (result != ProtocolCodes.FAILURE) {
              SectorumGame game = SectorumApp.instance.game;
              game.mapNotes = {};

              List<dynamic> list = jsonDecode(result);

              for (dynamic d in list) {
                MapNote mapNote = MapNote.fromJson(d);

                game.mapNotes![mapNote.sectorNumber] = mapNote;
              }
            }
          });

          if (currentSectorNumber == autopilotEndSector) {
            clearAutopilot();
            display = 'sector';
            displaySubMode = '';
            displayArgs.clear();
          }

          Future.delayed(Duration(milliseconds: 150), doCommunicationsOfficerChecks);

          if (centerMapOnShipFn != null) {
            centerMapOnShipFn!();
          }

          app.notifier.rebuildGameScreen();
        } else if (btn == 'STAY IN SECTOR') {
          app.galaxyManager.continueShipMove(activeGalaxyID, player.currentShipID, player.currentShip.currentSectorNumber, player.currentShip.sectorEntryStatus, 'STAY IN SECTOR', (result) {
            if (result.startsWith('1')) {
              List<String> rarr = result.split(Constants.TW_SEPARATOR);

              String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
              ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

              player.turnsLeft = sar.turnsLeft >= 0 ? sar.turnsLeft : player.turnsLeft;
              player.currentShip.fuelHolds = sar.fuelHolds >= 0 ? sar.fuelHolds : player.currentShip.fuelHolds;
              player.currentShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
              player.currentShip.sectorEntryReport = '';

              if (currentSectorNumber == autopilotEndSector) {
                clearAutopilot();
                display = 'sector';
                displaySubMode = '';
                displayArgs.clear();
              }

              Future.delayed(Duration(milliseconds: 150), doCommunicationsOfficerChecks);

              if (centerMapOnShipFn != null) {
                centerMapOnShipFn!();
              }

              app.notifier.rebuildAll();
            }
          });
        } else if (btn.startsWith('PAY TOLL (')) {
          actionInProgress = true;

          Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
            app.galaxyManager.continueShipMove(activeGalaxyID, player.currentShipID, player.currentShip.currentSectorNumber, player.currentShip.sectorEntryStatus, 'PAY TOLL', (result) async {
              actionInProgress = false;

              if (result != ProtocolCodes.FAILURE) {
                List<String> rarr = result.split(Constants.TW_SEPARATOR);

                String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
                ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

                bool shipDestroyed = sar.destroyed;
                bool shipDisabled = sar.disabled;
                bool shipPodded = sar.podded;

                if (shipPodded) {
                  display = 'sector';
                  displaySubMode = '';
                  displayArgs.clear();

                  player = await app.galaxyManager.getPlayer(activeGalaxyID);
                  currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
                  currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
                } else if (shipDestroyed || shipDisabled) {
                  //gameOver = true;
                  // we will set this after they view the report
                } else {
                  // we reload the ship because we could have expended personnel, shields, goods, weapons, etc...; we just reload
                  // the whole thing to be safe
                  player.turnsLeft = sar.turnsLeft >= 0 ? sar.turnsLeft : player.turnsLeft;
                  player.currentShip.fuelHolds = sar.fuelHolds >= 0 ? sar.fuelHolds : player.currentShip.fuelHolds;
                  int previousSectorNumber = currentSectorNumber;
                  Ship updatedShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
                  updatedShip.sectorEntryStatus = sar.sectorEntryStatus;
                  player.ships[player.currentShipID] = updatedShip;

                  if (previousSectorNumber != updatedShip.currentSectorNumber) {
                    currentSector = await app.galaxyManager.getSector(activeGalaxyID, updatedShip.currentSectorNumber);
                    currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, updatedShip.currentSectorNumber, true, true, true);
                  }
                }

                if (currentSectorNumber == autopilotEndSector) {
                  clearAutopilot();
                  display = 'sector';
                  displaySubMode = '';
                  displayArgs.clear();
                }

                Future.delayed(Duration(milliseconds: 150), doCommunicationsOfficerChecks);

                if (centerMapOnShipFn != null) {
                  centerMapOnShipFn!();
                }

                doSectorVisitedDataUpdate(currentSector);
                showSectorEntryReport(result);

                app.clearBanner();
              }
            });
          });

          app.showBanner('PAYING TOLL...');
        } else if (btn.startsWith('RETURN TO SECTOR #')) {
          actionInProgress = true;
          app.showBanner('RETREATING...');

          Future.delayed(Duration(milliseconds: 500), () {
            app.galaxyManager.continueShipMove(activeGalaxyID, player.currentShipID, player.currentShip.currentSectorNumber, player.currentShip.sectorEntryStatus, 'RETURN TO SECTOR #' + lastSector.toString(), (result) async {
              actionInProgress = false;

              if (result != ProtocolCodes.FAILURE && !result.contains('NOENTRYREPORT')) {
                List<String> rarr = result.split(Constants.TW_SEPARATOR);

                String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
                ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

                player.turnsLeft = sar.turnsLeft >= 0 ? sar.turnsLeft : player.turnsLeft;
                player.lastSectorNumber = player.currentSectorNumber;
                player.currentSectorNumber = sar.sectorNumber;
                player.currentShip.lastSectorNumber = player.currentShip.currentSectorNumber;
                player.currentShip.currentSectorNumber = sar.sectorNumber;
                player.currentShip.sectorEntryStatus = Constants.SECTOR_ENTRY_STATUS_IN_SECTOR;
                player.currentShip.sectorEntryReport = '';

                currentSector = await app.galaxyManager.getSector(activeGalaxyID, sar.sectorNumber);
                currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, sar.sectorNumber, true, true, true);

                doSectorVisitedDataUpdate(currentSector);

                display = 'sector';
                displaySubMode = '';
                displayArgs.clear();
              }

              app.clearBanner();
              app.notifier.rebuildAll();
            });
          });
        } else if (btn.startsWith('ATTACK')) {
          actionInProgress = true;
          app.showBanner('ATTACKING...');

          Future.delayed(Duration(milliseconds: 500), () {
            app.galaxyManager.continueShipMove(activeGalaxyID, player.currentShipID, player.currentShip.currentSectorNumber, player.currentShip.sectorEntryStatus, 'ATTACK', (result) async {
              actionInProgress = false;

              currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
              currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);

              if (!result.contains('NOENTRYREPORT')) {
                List<String> rarr = result.split(Constants.TW_SEPARATOR);
                String entryReport = rarr[0];

                String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
                ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

                bool shipDestroyed = sar.destroyed;
                bool shipDisabled = sar.disabled;
                bool shipPodded = sar.podded;

                player.turnsLeft = sar.turnsLeft >= 0 ? sar.turnsLeft : player.turnsLeft;
                player.currentShip.fuelHolds = sar.fuelHolds >= 0 ? sar.fuelHolds : player.currentShip.fuelHolds;

                if (shipPodded) {
                  display = 'sector';
                  displaySubMode = '';
                  displayArgs.clear();

                  // load the new ship sector info
                  player = await app.galaxyManager.getPlayer(activeGalaxyID);
                  currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
                  currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
                } else if (shipDestroyed || shipDisabled) {
                  //gameOver = true;
                  // we will set this after they view the report
                } else {
                  int sectorEntryStatus = sar.sectorEntryStatus;

                  // we reload the ship because we could have expended personnel, shields, goods, weapons, etc...; we just reload
                  // the whole thing to be safe
                  Ship updatedShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
                  updatedShip.sectorEntryStatus = sectorEntryStatus;
                  player.ships[player.currentShipID] = updatedShip;
                }

                Future.delayed(Duration(milliseconds: 150), doCommunicationsOfficerChecks);

                doSectorVisitedDataUpdate(currentSector);
                showSectorEntryReport(result);
              }

              app.clearBanner();
            });
          });
        }
      },
    );

    showingCustomWidgetOverlay = true;
    app.notifier.rebuildGameScreen();
  }

  Future landShip(Planet planet, {bool landingWarningAccepted = false}) async {
    if (!landingWarningAccepted) {
      bool authorizedPlanet = planet.isOwnedBy(player);
      AlienClass? alienClass = alienClasses[planet.alienClassKey];
      bool hostileAlienHomeworld = planet.requiresAlienHomeworldLandingWarning(alienClass, player);
      bool unownedPlanet = planet.owningPlayerID == 0 && planet.owningCorporationID == 0;
      bool hostileOwnedPlanet = !unownedPlanet && !authorizedPlanet && !planet.isPlanetSafeForPlayer(player);
      bool noviceUnownedLanding = unownedPlanet && (player.currentLevel < 5 || player.currentShip.landingCount == 0);
      bool missingPlanetScanner = !player.currentShip.hasPlanetScanner;
      bool showLandingWarning = !planet.isTerra && !authorizedPlanet && (hostileAlienHomeworld || hostileOwnedPlanet || noviceUnownedLanding || missingPlanetScanner);

      if (showLandingWarning) {
        String alienName = alienClass != null && alienClass.alienClassName.isNotEmpty ? alienClass.alienClassName : planet.alienClassKey;
        String title = hostileAlienHomeworld
            ? 'ALIEN HOMEWORLD WARNING'
            : hostileOwnedPlanet
                ? 'PLANETARY DEFENSE WARNING'
                : 'UNEXPLORED PLANET WARNING';
        List<String> warnings = [];

        if (hostileAlienHomeworld) {
          warnings.add('${planet.planetName.toUpperCase()} is the ${alienName.toUpperCase()} homeworld, and this species is hostile to you.');
        } else if (hostileOwnedPlanet) {
          String owner = planet.owningCorporationName.isNotEmpty ? planet.owningCorporationName.toUpperCase() : planet.owningPlayerName.toUpperCase();
          warnings.add('${planet.planetName.toUpperCase()} is controlled by ${owner.isNotEmpty ? owner : 'ANOTHER FORCE'}.');
        } else {
          warnings.add('${planet.planetName.toUpperCase()} is unowned. Unexplored planets may still conceal ships or other hazards.');
        }

        if (missingPlanetScanner) {
          warnings.add('Your ship does not have a Planet Scanner, so you cannot inspect planetary defenses or surface ships before landing.');
        }

        if (hostileAlienHomeworld || hostileOwnedPlanet) {
          warnings.add('Continuing will trigger any hostile planetary shields, ion cannons, and fighters. These defenses may disable or destroy your ship.');
        }

        warnings.add('Land anyway?');

        app.showSimpleDialog(
          title,
          warnings.join('\n\n'),
          ['LAND ANYWAY', 'CANCEL'],
          (btn) {
            if (btn == 'LAND ANYWAY') {
              landShip(planet, landingWarningAccepted: true);
            }
          },
          type: 'mediumLandscapeDialog',
          topLeftImage: 'assets/images/warningicon.png',
          topRightImage: 'assets/images/warningicon.png',
        );
        return;
      }
    }

    if (player.turnsLeft >= galaxy.getIntProperty('turnsToLand')) {
      actionInProgress = true;
      landingAttemptInProgress = true;

      app.showBanner('ATTEMPTING TO LAND ON ' + planet.planetName.toUpperCase() + '...', 0, false); // NOTE: showBanner schedules a rebuildAll in the queue

      Future.delayed(Duration(milliseconds: 500), () {
        app.galaxyManager.landShip(activeGalaxyID, player.currentShipID, currentSectorNumber, planet.planetID, (result) async {
          actionInProgress = false;
          landingAttemptInProgress = false;

          if (result != ProtocolCodes.FAILURE) {
            if (result == ProtocolCodes.NOT_ENOUGH_TURNS) {
              app.showFlushbarMessage('NOT ENOUGH TURNS');
              app.clearBanner();
              return;
            } else if (result == ProtocolCodes.IN_BATTLE) {
              app.showFlushbarMessage('YOUR SHIP IS IN BATTLE. YOU CANNOT LAND.');
              app.clearBanner();
              app.notifier.rebuildAll();
              return;
            }

            player.currentShip.currentPlanetID = planet.planetID;
            player.currentShip.landingCount++;
            player.turnsLeft -= galaxy.getIntProperty('turnsToLand');

            // current sector ships collecction is a separate cache object then the current ship (used for display purposes only)
            currentSectorShips.firstWhere((s) => s.shipID == player.currentShipID, orElse: () => Ship()).currentPlanetID = planet.planetID;

            if (!result.contains('NOLANDINGREPORT')) {
              List<String> rarr = result.split(Constants.TW_SEPARATOR);
              String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
              ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

              bool shipDestroyed = sar.killed;
              bool shipPodded = sar.podded;

              currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
              currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);

              if (shipPodded) {
                display = 'sector';
                displaySubMode = '';
                displayArgs.clear();

                player = await app.galaxyManager.getPlayer(activeGalaxyID);
                currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
                currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
              } else if (shipDestroyed) {
                // gameOver = true;
                // the game over state will be set when the player views the landing report
              } else if (result.contains('SHIELD HOLDS')) {
                Ship updatedShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
                player.ships[player.currentShipID] = updatedShip;

                planet.activateCrewBonuses(player, player.currentShip);
              } else {
                // non-owning player landed on planet, so we have to load the stats and also update the ship due to damage
                planet = await app.galaxyManager.getPlanetFromSector(activeGalaxyID, currentSectorNumber, planet.planetID);
                currentSector.replacePlanet(planet.planetID, planet);

                Ship updatedShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
                player.ships[player.currentShipID] = updatedShip;

                if (updatedShip.isTowingShip) {
                  Ship towedShip = updatedShip.towedShip;
                  if (towedShip.isValid) {
                    towedShip.currentPlanetID = updatedShip.currentPlanetID;
                  }
                }

                planet.activateCrewBonuses(player, player.currentShip);
              }

              showLandingReport(planet, result);
            } else {
              if (planet.isOwnedBy(player)) {
                planet.activateCrewBonuses(player, player.currentShip);
              } else {
                // non-owning player landed on the planet, so now we have to load the actual planet stats (once ships are on planet, they can see the stats)
                planet = await app.galaxyManager.getPlanetFromSector(activeGalaxyID, currentSectorNumber, planet.planetID);
                currentSector.replacePlanet(planet.planetID, planet);
              }

              if (player.currentShip.isTowingShip) {
                Ship towedShip = player.currentShip.towedShip;
                if (towedShip.isValid) {
                  towedShip.currentPlanetID = player.currentShip.currentPlanetID;
                }
                towedShip = getCurrentSectorShip(player.currentShip.towingShipID);
                if (towedShip.isValid) {
                  towedShip.currentPlanetID = player.currentShip.currentPlanetID;
                }
              }
              app.showFlushbarMessage('LANDING SUCCESSFUL!');
            }
          } else {
            app.showFlushbarMessage('UNABLE TO LAND SHIP.');
          }

          app.clearBanner();
        });
      });
    } else {
      app.showFlushbarMessage('UNABLE TO LAND SHIP. NOT ENOUGH TURNS REMAINING.');
    }
  }

  Future attackPort(Port port) async {
    if (player.turnsLeft >= galaxy.getIntProperty('turnsToAttackPort')) {
      actionInProgress = true;

      app.showBanner('ATTACKING PORT...'); // NOTE: showBanner schedules a rebuildAll in the queue

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.attackPort(activeGalaxyID, player.currentShipID, currentSectorNumber, (result) async {
          actionInProgress = false;

          if (result != ProtocolCodes.FAILURE) {
            player.turnsLeft -= galaxy.getIntProperty('turnsToAttackPort');

            List<String> rarr = result.split(Constants.TW_SEPARATOR);

            String attackResult = rarr[0];

            String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
            ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

            String shipResult = sar.attackerResult;
            String portResult = sar.defenderResult;

            bool shipDestroyed = shipResult == 'KILLED';
            bool shipPodded = shipResult == 'PODDED';

            currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
            currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);

            if (shipPodded) {
              display = 'sector';
              displaySubMode = '';
              displayArgs.clear();

              player = await app.galaxyManager.getPlayer(activeGalaxyID);
              currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
              currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
            } else if (shipDestroyed) {
              // gameOver = true;
              // the game over state will be set when the player views the landing report
            } else {
              // port may be destroyed, maybe not, but we need to update our ship data
              Ship updatedShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
              player.ships[player.currentShipID] = updatedShip;
            }

            await app.galaxyManager.getUpdatedExperienceAndAlignment(activeGalaxyID);

            showPortAttackReport(port, result);
          } else {
            app.showFlushbarMessage('UNABLE TO ATTACK PORT.');
          }

          app.clearBanner();
        });
      });
    } else {
      app.showFlushbarMessage('UNABLE TO ATTACK PORT. NOT ENOUGH TURNS REMAINING.');
    }
  }

  Future fireMineDisruptors(int cnt, String ownership, int targetSector) async {
    Ship ship = player.currentShip;
    int amtOnShip = ship.getInventoryCount('itemMineDisruptor');

    if (player.turnsLeft >= galaxy.getIntProperty('turnsToFireMineDistruptors') && cnt > 0 && amtOnShip > 0) {
      actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.fireMineDisruptors(activeGalaxyID, player.currentShipID, targetSector, cnt, ownership, (result) {
          actionInProgress = false;

          if (result == ProtocolCodes.FAILURE) {
            app.showFlushbarMessage('UNABLE TO FIRE DISRUPTORS.');
          } else {
            ship.spendInventoryByKey('itemMineDisruptor', cnt);

            if (result == 'NONE') {
              result = '0';
            }

            // result comes back with sentryminesdestroyed|trackerssdestroyed
            app.showFlushbarMessage('MINES FIRED! ' + result + ' SENTRY MINES DESTROYED!');
          }

          app.clearBanner();
        });
      });

      app.showBanner('FIRING MINE DISRUPTERS...');
    }
  }

  Future launchPhotonMissiles(int cnt, String ownership, int targetSector) async {
    Ship ship = player.currentShip;
    int amtOnShip = ship.getInventoryCount('itemPhotonMissile');

    if (player.turnsLeft >= galaxy.getIntProperty('turnsToLaunchPhotonMissile') && cnt > 0 && amtOnShip > 0) {
      actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.launchPhotonMissiles(activeGalaxyID, player.currentShipID, targetSector, cnt, ownership, (result) {
          actionInProgress = false;

          if (result == ProtocolCodes.FAILURE) {
            app.showFlushbarMessage('UNABLE TO LAUNCH PHOTON MISSILES.');
          } else {
            ship.spendInventoryByKey('itemPhotonMissile', cnt);

            app.showFlushbarMessage('MISSILES LAUNCHED!');
          }

          app.clearBanner();
        });
      });

      app.showBanner('LAUNCHING PHOTON MISSILES...');
    }
  }

  Future deployRedMatterDevice(Planet planet, Inventory inv) async {
    actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.deployRedMatterDevice(activeGalaxyID, player.currentShipID, planet.sectorNumber, planet.planetID, inv.inventoryID, (result) {
        actionInProgress = false;

        if (result == 'ROOKIE_BLOCK') {
          app.showFlushbarMessage('YOU HAVE A FEDERATION FLIGHT PERMIT (ROOKIE PROTECTION) AND CANNOT INITIATE ATTACKS.');
        } else if (result == 'ROOKIE_PROTECTED_TARGET') {
          app.showFlushbarMessage('THE PLANET\'S OWNER IS UNDER FEDERATION FLIGHT PERMIT (ROOKIE PROTECTION) AND CANNOT BE ATTACKED.');
        } else if (result != ProtocolCodes.FAILURE) {
          DateTime? explosionDt = DateTime.tryParse(result);

          if (explosionDt != null) {
            player.turnsLeft -= galaxy.getIntProperty("turnsToDeployRedMatterDevice");

            planet.redMatterDeviceDeployedBy = activePlayerID;
            planet.redMatterDeviceExplodes = explosionDt;

            player.currentShip.spendInventoryByID(inv.inventoryID, 1);

            app.galaxyManager.getUpdatedExperienceAndAlignment(activeGalaxyID);

            app.showFlushbarMessage('RED MATTER DEVICE DEPLOYED. THIS PLANET WILL EXPLODE IN ' + galaxy.getIntProperty('redMatterDeviceDelay').toString() + ' MINUTES!!!!!');
          } else {
            // Server returned an error message string (e.g. PvE protection)
            app.showFlushbarMessage(result);
          }
        } else {
          app.showFlushbarMessage('UNABLE TO DEPLOY RED MATTER DEVICE');
        }

        app.clearBanner();
      });
    });

    app.showBanner('DEPLOYING RED MATTER DEVICE...');
  }

  Future attackFighters(SectorItem fighters) async {
    if (player.turnsLeft >= galaxy.getIntProperty('turnsToAttack')) {
      actionInProgress = true;

      app.showBanner('ATTACKING FIGHTERS...');

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.attackFighters(activeGalaxyID, player.currentShipID, currentSectorNumber, fighters.sectorItemID, (result) async {
          actionInProgress = false;
          app.showingBanner = false;

          if (result != ProtocolCodes.FAILURE) {
            List<String> rarr = result.split(Constants.TW_SEPARATOR);
            String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
            ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

            bool shipDestroyed = sar.destroyed;
            bool shipDisabled = sar.disabled;
            bool shipPodded = sar.podded;

            player.turnsLeft = sar.turnsLeft >= 0 ? sar.turnsLeft : player.turnsLeft;
            player.currentShip.fuelHolds = sar.fuelHolds >= 0 ? sar.fuelHolds : player.currentShip.fuelHolds;

            if (shipPodded) {
              display = 'sector';
              displaySubMode = '';
              displayArgs.clear();

              player = await app.galaxyManager.getPlayer(activeGalaxyID);
              currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
              currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
            } else if (shipDestroyed || shipDisabled) {
              // handled in report view close usually?
            } else {
              // reload ship
              Ship updatedShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
              player.ships[player.currentShipID] = updatedShip;

              // Update sector items (fighters count might have changed)
              currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
            }

            await app.galaxyManager.getUpdatedExperienceAndAlignment(activeGalaxyID);

            showSectorEntryReport(result);
          } else {
            app.showFlushbarMessage('UNABLE TO ATTACK FIGHTERS.');
          }

          app.clearBanner();
        });
      });
    } else {
      app.showFlushbarMessage('NOT ENOUGH TURNS REMAINING.');
    }
  }

  Future attackShip(int attackingShipID, int defendingShipID, int fighters, bool alienAttacking, Function(String) callbackFn) async {
    if (alienAttacking || player.turnsLeft >= galaxy.getIntProperty('turnsToAttack')) {
      actionInProgress = true;

      Ship attackingShip = getCurrentSectorShip(attackingShipID);

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.attackShip(activeGalaxyID, attackingShipID, defendingShipID, fighters, alienAttacking, (result) async {
          actionInProgress = false;
          app.showingBanner = false;

          if (result != ProtocolCodes.FAILURE && result != ProtocolCodes.SHIP_WARPED_AWAY && result != ProtocolCodes.NO_TARGET && result != ProtocolCodes.IN_BATTLE) {
            List<String> rarr = result.split(Constants.TW_SEPARATOR);
            String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
            ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

            String attackerResult = sar.attackerResult;
            String defenderResult = sar.defenderResult;
            bool suppressNavHaz = sar.data == 'NONAVHAZ';

            if (alienAttacking) {
              // WE are the defender
              if (defenderResult == 'SAFE') {
                Ship updatedAttackerShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
                player.ships[player.currentShipID] = updatedAttackerShip;

                if (attackerResult == 'SAFE') {
                  // whether attacking ship was scanned or not, we do not know updated data until we rescan it
                } else {
                  // defender was destroyed or podded, so remove them from the ship list
                  if (!suppressNavHaz) {
                    currentSector.navHaz += 3;
                    if (currentSector.navHaz > 100) {
                      currentSector.navHaz = 100;
                    }
                  }
                  currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
                }
              } else if (defenderResult == 'PODDED') {
                player = await app.galaxyManager.getPlayer(activeGalaxyID);
                currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
                currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
              } else if (defenderResult == 'KILLED') {
                // gameOver = true;

                // we are going to set this only after player reads the attack results
              }
            } else {
              player.turnsLeft -= galaxy.getIntProperty('turnsToAttack');

              if (attackerResult == 'SAFE') {
                // get updated ship
                Ship updatedAttackerShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
                player.ships[player.currentShipID] = updatedAttackerShip;

                if (defenderResult == 'SAFE') {
                  // whether defending ship was scanned or not, we do not know updated data until we rescan it
                } else {
                  // defender was destroyed or podded, so remove them from the ship list
                  if (!suppressNavHaz) {
                    currentSector.navHaz += 3;
                    if (currentSector.navHaz > 100) {
                      currentSector.navHaz = 100;
                    }
                  }
                  currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
                }
              } else if (attackerResult == 'PODDED') {
                player = await app.galaxyManager.getPlayer(activeGalaxyID);
                currentSector = await app.galaxyManager.getSector(activeGalaxyID, player.currentShip.currentSectorNumber);
                currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, player.currentShip.currentSectorNumber, true, true, true);
              } else if (attackerResult == 'KILLED') {
                // gameOver = true;

                // we are going to set this only after player reads the attack results
              }

              await app.galaxyManager.getUpdatedExperienceAndAlignment(activeGalaxyID);
            }
          } else if (result == ProtocolCodes.NO_TARGET) {
            if (!alienAttacking) {
              app.showFlushbarMessage('TARGET WARPED AWAY OR IS NO LONGER VALID.');
            }
          } else if (result == ProtocolCodes.IN_BATTLE) {
            app.showFlushbarMessage('ONE OR BOTH SHIPS ARE ALREADY ENGAGED IN BATTLE.');
          }

          callbackFn(result); // let the attack screen show the results

          app.clearBanner();
        });
      });

      final hostileName = !alienAttacking
          ? ''
          : attackingShip.isPirateShip
              ? attackingShip.owningPlayerName.toUpperCase()
              : 'THE ${attackingShip.getAlienClassForShip().alienClassName.toUpperCase()}';
      app.showBanner(alienAttacking ? 'YOU ARE BEING ATTACKED BY $hostileName!' : 'ATTACKING...', 0, alienAttacking ? false : true);
    }
  }

  Future raidShip(int raidingShipID, int defendingShipID, String raidType, bool alienRaiding, Function(String) callbackFn) async {
    if (!alienRaiding && actionInProgress) {
      return;
    }

    if (alienRaiding || player.turnsLeft >= galaxy.getIntProperty('turnsToAttack')) {
      actionInProgress = true;

      Ship raidingShip = alienRaiding
          ? getCurrentSectorShip(raidingShipID)
          : player.getShipByID(raidingShipID);
      if (!raidingShip.isValid) {
        raidingShip = getCurrentSectorShip(raidingShipID);
      }
      Ship defendingShip = getCurrentSectorShip(defendingShipID);

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.raidShip(activeGalaxyID, raidingShipID, defendingShipID, raidType, alienRaiding, (result) async {
          actionInProgress = false;
          app.showingBanner = false;

          if (result != ProtocolCodes.FAILURE && result != ProtocolCodes.SHIP_WARPED_AWAY && result != ProtocolCodes.NO_TARGET && result != ProtocolCodes.IN_BATTLE) {
            List<String> rarr = result.split(Constants.TW_SEPARATOR);
            String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
            ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

            String attackerResult = sar.attackerResult;
            String defenderResult = sar.defenderResult;

            if (alienRaiding) {
              // TODO: CAN ALIENS RAID? MAYBE IN FUTURE
            } else {
              player.turnsLeft -= galaxy.getIntProperty('turnsToAttack');

              // thing_cnt|thing_cnt|thing_cnt
              String thingsStolen = sar.data;

              // "credits", "shields", "fighters", "holds", "fuel", "organics", "equipment", "itemRedMatterDevice", "itemSubspaceProbeCarbon", "itemMineDisruptor", "itemSubspaceProbeMini", "itemCloakingDevice", "itemBloomMissile", "itemMarkerBeacon"
              if (thingsStolen.isNotEmpty) {
                for (String str in thingsStolen.split('|')) {
                  if (str.isNotEmpty) {
                    List<String> sarr = str.split('_');

                    if (sarr.length == 2) {
                      String thingStolen = sarr[0];
                      int cnt = int.parse(sarr[1]);

                      if (thingStolen == 'credits') {
                        raidingShip.credits += cnt;
                      } else if (thingStolen == 'shields') {
                        raidingShip.shields += cnt;
                      } else if (thingStolen == 'fighters') {
                        raidingShip.fighters += cnt;
                      } else if (thingStolen == 'holds') {
                        raidingShip.totalHolds += cnt;
                      } else if (thingStolen == 'fuel') {
                        raidingShip.fuelHolds += cnt;
                      } else if (thingStolen == 'organics') {
                        raidingShip.organicsHolds += cnt;
                      } else if (thingStolen == 'equipment') {
                        raidingShip.equipmentHolds += cnt;
                      } else if (thingStolen.startsWith('item')) {
                        Inventory inv = raidingShip.getInventoryItem(thingStolen);
                        if (inv.isValid) {
                          inv.count += cnt;
                        } else {
                          Inventory inv = Inventory.createInventoryItem(thingStolen, activeGalaxyID, raidingShip.shipID, 0, 0, raidingShip.owningPlayerID);
                          inv.count = cnt;
                          raidingShip.inventory.add(inv);
                        }
                      }

                      if (defendingShip.scanned) {
                        if (thingStolen == 'credits') {
                          defendingShip.credits -= cnt;
                        } else if (thingStolen == 'shields') {
                          defendingShip.shields -= cnt;
                        } else if (thingStolen == 'fighters') {
                          defendingShip.fighters -= cnt;
                        } else if (thingStolen == 'holds') {
                          defendingShip.totalHolds -= cnt;
                        } else if (thingStolen == 'fuel') {
                          defendingShip.fuelHolds -= cnt;
                        } else if (thingStolen == 'organics') {
                          defendingShip.organicsHolds -= cnt;
                        } else if (thingStolen == 'equipment') {
                          defendingShip.equipmentHolds -= cnt;
                        } else if (thingStolen.startsWith('item')) {
                          Inventory inv = defendingShip.getInventoryItem(thingStolen);
                          if (inv.isValid) {
                            inv.count -= cnt;
                            if (inv.count == 0) {
                              defendingShip.removeInventory(inv.inventoryID);
                            }
                          }
                        }
                      }
                    }
                  }
                }
              }

              if (thingsStolen.isNotEmpty) {
                await refreshOwnedShipFromServer(raidingShipID);
              }

              await app.galaxyManager.getUpdatedExperienceAndAlignment(activeGalaxyID);
            }
          } else if (result == ProtocolCodes.IN_BATTLE) {
            app.showFlushbarMessage('ONE OR BOTH SHIPS ARE ALREADY ENGAGED IN BATTLE.');
          } else if (result == ProtocolCodes.NO_TARGET) {
            app.showFlushbarMessage('TARGET WARPED AWAY OR IS NO LONGER VALID.');
          }

          callbackFn(result); // let the attack screen show the results

          app.clearBanner();
        });
      });

      app.showBanner(alienRaiding ? 'YOU ARE BEING RAIDED BY THE ' + raidingShip.getAlienClassForShip().alienClassName.toUpperCase() + '!' : 'RAIDING...', 0, alienRaiding ? false : true);
    }
  }

  Future boardShip(Ship playerShip, Ship shipToBoard, String oldPassword, String newPassword, int claimAsCorporate, Function(String) callbackFn) async {
    actionInProgress = true;

    if (Settings.logAccountCreation) {
      print('BOARD SHIP:');
      print('OLD PASSWORD: ' + oldPassword);
      print('NEW PASSWORD: ' + newPassword);
    }

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.boardShip(activeGalaxyID, shipToBoard.shipID, currentSectorNumber, oldPassword, newPassword, claimAsCorporate, (result) async {
        actionInProgress = false;

        if (result == 'INVALIDPASSWORD') {
          app.showFlushbarMessage('INVALID PASSWORD');
        } else if (result == ProtocolCodes.SUCCESS) {
          int creditsToTransfer = playerShip.credits;
          playerShip.piloted = false;

          // the current sector ships are a separate list from the player current ship
          for (Ship ship in currentSectorShips) {
            if (ship.shipID == playerShip.shipID) {
              ship.piloted = false;
              ship.credits = 0;
            }
          }

          shipToBoard.piloted = true;
          shipToBoard.owningPlayerID = player.playerID;
          shipToBoard.password = newPassword == 'CLEAR'
              ? ''
              : (newPassword.isNotEmpty || shipToBoard.password.isNotEmpty ? 'LOCKED' : '');
          shipToBoard.owningPlayerName = player.playerName;
          shipToBoard.owningCorporationID = claimAsCorporate == 1 ? player.corporationID : 0;
          shipToBoard.owningCorporationName = claimAsCorporate == 1 ? player.corporationName : '';
          shipToBoard.credits += creditsToTransfer;
          playerShip.credits = 0;

          List<Ship> ships = await app.galaxyManager.getPlayerShips(activeGalaxyID);

          player.ships.clear();

          for (Ship ship in ships) {
            player.ships[ship.shipID] = ship;

            if (ship.shipID == shipToBoard.shipID) {
              shipToBoard.inventory = ship.inventory; // the boarded ship didn't come with inventory, so we add it in
              shipToBoard.password = ship.password.isNotEmpty ? 'LOCKED' : '';
              player.ships[ship.shipID] = shipToBoard;
            }
          }

          player.currentShipID = shipToBoard.shipID;
          app.notifier.rebuildAll();

          if (shipToBoard.beingTowedByShipID > 0) {
            breakTow((result) {
              if (result == ProtocolCodes.SUCCESS) {}
            });
          }

          app.showFlushbarMessage('SHIP BOARDED!');
        } else {
          app.showFlushbarMessage('UNABLE TO BOARD SHIP');
        }

        app.clearBanner();

        callbackFn(result);
      });
    });

    app.showBanner('BOARDING SHIP...');
  }

  Future towShip(Ship playerShip, Ship shipToTow, String password, Function(String) callbackFn) async {
    actionInProgress = true;

    if (Settings.logAccountCreation) {
      print('TOW SHIP:');
      print('PASSWORD: ' + password);
    }

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.towShip(activeGalaxyID, shipToTow.shipID, currentSectorNumber, password, (result) async {
        actionInProgress = false;

        if (result == 'INVALIDPASSWORD') {
          app.showFlushbarMessage('INVALID PASSWORD');
        } else if (result == ProtocolCodes.SUCCESS) {
          playerShip.towingShipID = shipToTow.shipID;

          if (shipToTow.disabled) {
            shipToTow.owningPlayerID = player.playerID;
            shipToTow.owningPlayerName = player.playerName;
            shipToTow.owningCorporationID = player.corporationID;
            shipToTow.owningCorporationName = player.corporationName;
            shipToTow.password = '';
          }

          getCurrentSectorShip(player.currentShip.shipID).towingShipID = shipToTow.shipID;
          shipToTow.beingTowedByShipID = playerShip.shipID;
          getCurrentSectorShip(shipToTow.shipID).beingTowedByShipID = playerShip.shipID;
          app.showFlushbarMessage('TRACTOR BEAM ENGAGED! YOU MAY NOW TOW THIS SHIP!');
        } else {
          app.showFlushbarMessage('UNABLE TO TOW SHIP');
        }

        app.clearBanner();

        callbackFn(result);
      });
    });

    app.showBanner('LOCKING ON TRACTOR BEAM...');
  }

  Future releaseTow(Function(String) callbackFn) async {
    actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.releaseTow(activeGalaxyID, player.currentShipID, (result) async {
        actionInProgress = false;

        if (result == ProtocolCodes.SUCCESS) {
          getCurrentSectorShip(player.currentShip.towingShipID).beingTowedByShipID = 0;
          player.currentShip.towingShipID = 0;
          getCurrentSectorShip(player.currentShip.shipID).towingShipID = 0;

          app.showFlushbarMessage('TOW RELEASED!');
        } else {
          app.showFlushbarMessage('UNABLE TO RELEASE TOW');
        }

        app.clearBanner();

        callbackFn(result);
      });
    });

    app.showBanner('RELEASING TOW...');
  }

  Future breakTow(Function(String) callbackFn) async {
    actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.breakTow(activeGalaxyID, player.currentShipID, (result) async {
        actionInProgress = false;

        if (result == ProtocolCodes.SUCCESS) {
          getCurrentSectorShip(player.currentShip.beingTowedByShipID).towingShipID = 0;
          player.currentShip.beingTowedByShipID = 0;
          getCurrentSectorShip(player.currentShip.shipID).beingTowedByShipID = 0;

          app.showFlushbarMessage('TOW BROKEN!');
        } else {
          app.showFlushbarMessage('UNABLE TO BREAK TOW');
        }

        app.clearBanner();

        callbackFn(result);
      });
    });

    app.showBanner('BREAKING TOW...');
  }

  Future corporationDissolved(int corporationID) async {
    // corporations can be involved in a LOT of things, like sector items, planets, trackers, etc...; so this function takes
    // care of the job of cleaning up what we can that is in memory

    if (player.corporationID == corporationID) {
      player.corporationID = 0;
      player.corporationName = '';
      player.corporation = null;
    }

    for (Ship ship in player.ships.values) {
      if (ship.trackerOwningCorporationID == corporationID) {
        ship.trackerOwningCorporationID = 0;
      }
    }

    if (playerEmails != null) {
      for (Email email in playerEmails!) {
        if (email.toCorporationID == corporationID) {
          email.toCorporationID = 0;
          email.toCorporationName = '';
        }
      }
    }

    invites.removeWhere((inv) => inv.corporationID == corporationID);

    for (Player p in allPlayers) {
      if (p.corporationID == corporationID) {
        p.corporationID = 0;
        p.corporationName = '';
      }
    }

    if (corporationMembers != null) {
      for (Player p in corporationMembers!) {
        if (p.corporationID == corporationID) {
          p.corporationID = 0;
          p.corporationName = '';
        }
      }
    }

    if (corporationPlanets != null) {
      for (Planet p in corporationPlanets!) {
        if (p.owningCorporationID == corporationID) {
          p.owningCorporationID = 0;
          p.owningCorporationName = '';
        }
      }
    }

    for (Ship ship in currentSector.ships) {
      if (ship.trackerOwningCorporationID == corporationID) {
        ship.trackerOwningCorporationID = 0;
      }
    }

    for (Planet planet in currentSector.planets) {
      if (planet.owningCorporationID == corporationID) {
        planet.owningCorporationID = 0;
        planet.owningCorporationName = '';
      }
    }

    for (SectorItem si in currentSector.sectorItems) {
      if (si.owningCorporationID == corporationID) {
        si.owningCorporationID = 0;
        si.owningCorporationName = '';
        si.itemData = si.itemData.replaceAll('corporate', 'personal');
      }
    }

    if (display == 'corporation' && displaySubMode == 'managecorporation') {
      displaySubMode = '';
    }

    app.notifier.rebuildAll();
  }

  bool get otherPlayersAreInSector => currentSectorShips.where((s) => s.owningPlayerID != activePlayerID).isNotEmpty;

  Ship getCurrentSectorShip(int shipID) {
    return currentSectorShips.firstWhere((s) => s.shipID == shipID, orElse: () {
      return Ship();
    });
  }

  void syncCurrentShipToSector() {
    Ship currentShip = player.currentShip;
    if (currentShip.isValid) {
      for (int i = 0; i < currentSectorShips.length; i++) {
        if (currentSectorShips[i].shipID == currentShip.shipID) {
          currentSectorShips[i].credits = currentShip.credits;
          currentSectorShips[i].fuelHolds = currentShip.fuelHolds;
          currentSectorShips[i].organicsHolds = currentShip.organicsHolds;
          currentSectorShips[i].equipmentHolds = currentShip.equipmentHolds;
          currentSectorShips[i].colonistHolds = currentShip.colonistHolds;
          currentSectorShips[i].totalHolds = currentShip.totalHolds;
          currentSectorShips[i].fighters = currentShip.fighters;
          currentSectorShips[i].shields = currentShip.shields;
          currentSectorShips[i].currentPlanetID = currentShip.currentPlanetID;
          currentSectorShips[i].currentPortID = currentShip.currentPortID;
          currentSectorShips[i].piloted = currentShip.piloted;
          currentSectorShips[i].disabled = currentShip.disabled;
          currentSectorShips[i].cloaked = currentShip.cloaked;
          currentSectorShips[i].inventory = List.from(currentShip.inventory);
          break;
        }
      }
    }
  }

  void doSectorVisitedDataUpdate(Sector sector) {
    // because this function and the add/replace function sometimes gets called from message callbacks, we always use top level fully-qualified variable names
    VisitedSectorData vsd = sector.createVisitedSectorData(SectorumApp.instance.game.player);
    addOrReplaceVisitedSectorData(sector.sectorNumber, vsd);
  }

  Future<Sector> synchronizePlanetMove(int planetID, int fromSectorNumber, int toSectorNumber) async {
    String moveKey = '${planetID}_${fromSectorNumber}_$toSectorNumber';
    Future<Sector>? existingSynchronization = _planetMoveSynchronizations[moveKey];

    if (existingSynchronization != null) {
      return existingSynchronization;
    }

    Future<Sector> synchronization = _synchronizePlanetMove(planetID, fromSectorNumber, toSectorNumber);
    _planetMoveSynchronizations[moveKey] = synchronization;

    try {
      return await synchronization;
    } finally {
      if (identical(_planetMoveSynchronizations[moveKey], synchronization)) {
        _planetMoveSynchronizations.remove(moveKey);
      }
    }
  }

  Future<Sector> _synchronizePlanetMove(int planetID, int fromSectorNumber, int toSectorNumber) async {
    bool playerWasOnPlanet = player.currentShip.currentPlanetID == planetID;
    bool ownedShipWasOnPlanet = false;
    bool ownedShipLocationChanged = false;

    for (Ship ship in player.ships.values) {
      if (ship.currentPlanetID == planetID) {
        ownedShipWasOnPlanet = true;

        if (ship.currentSectorNumber != toSectorNumber) {
          ship.lastSectorNumber = ship.currentSectorNumber;
          ship.currentSectorNumber = toSectorNumber;
          ownedShipLocationChanged = true;
        }
      }
    }

    if (ownedShipWasOnPlanet && (ownedShipLocationChanged || (playerWasOnPlanet && player.currentSectorNumber != toSectorNumber))) {
      _markPlayerShipStateChanged();
    }

    if (playerWasOnPlanet) {
      if (player.currentSectorNumber != toSectorNumber) {
        player.lastSectorNumber = player.currentSectorNumber;
        player.currentSectorNumber = toSectorNumber;
      }

      if (currentSectorNumber != toSectorNumber) {
        if (currentSectorNumber == fromSectorNumber) {
          currentSector.removePlanet(planetID);
          currentSectorShips.removeWhere((ship) => ship.currentPlanetID == planetID);
          doSectorVisitedDataUpdate(currentSector);
        }

        currentSector = await app.galaxyManager.getSector(activeGalaxyID, toSectorNumber);
        currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, toSectorNumber, true, true, true);
        doSectorVisitedDataUpdate(currentSector);
      }

      return currentSector;
    }

    if (currentSectorNumber == fromSectorNumber) {
      currentSector.removePlanet(planetID);
      currentSectorShips.removeWhere((ship) => ship.currentPlanetID == planetID);
      doSectorVisitedDataUpdate(currentSector);
    }

    if (currentSectorNumber == toSectorNumber) {
      currentSector = await app.galaxyManager.getSector(activeGalaxyID, toSectorNumber);
      currentSectorShips = await app.galaxyManager.getShipsInSector(activeGalaxyID, toSectorNumber, true, true, true);
      doSectorVisitedDataUpdate(currentSector);
      return currentSector;
    }

    Sector destinationSector = await app.galaxyManager.getSector(activeGalaxyID, toSectorNumber);
    doSectorVisitedDataUpdate(destinationSector);
    return destinationSector;
  }

  VisitedSectorData? getVisitedSectorDataForSector(int sectorNumber) {
    if (visitedSectorData.containsKey(sectorNumber)) {
      return visitedSectorData[sectorNumber]!;
    } else {
      return null;
    }
  }

  bool isSectorExplored(int sectorNumber) {
    return visitedSectorData.containsKey(sectorNumber) && visitedSectorData[sectorNumber]!.portDisposition != 9;
  }

  bool isHiddenLandmarkSector(int sectorNumber) {
    return visitedSectorData.containsKey(sectorNumber) && visitedSectorData[sectorNumber]!.portDisposition == 9;
  }

// returns replaced VSD if one existed
  void addOrReplaceVisitedSectorData(int sectorNumber, VisitedSectorData vsd) {
    // because this function and the add/replace function sometimes gets called from message callbacks, we always use top level fully-qualified variable names
    SectorumApp.instance.game.visitedSectorData[sectorNumber] = vsd;
  }

  Map<dynamic, dynamic> getVisitedSectorMapGraph() {
    Map<dynamic, dynamic> vsdMapGraph = {};

    // now that we have landmarks, we need to add the non-grassland ones to the graph
    for (VisitedSectorData vsd in visitedSectorData.values) {
      if (vsd.portDisposition == 9) {
        continue;
      }
      Map<dynamic, dynamic> vsdMap = {};

      vsdMapGraph[vsd.sectorNumber] = vsdMap;

      for (int warp in vsd.warps) {
        vsdMap[warp] = 1;
      }
    }

    return vsdMapGraph;
  }

  int getShortestPathLengthBetweenSectors(int startSector, int endSector, bool ignoreShipConstraints, bool ignoreMapNotes, [Map<dynamic, dynamic>? mapGraph]) {
    List<int> path = getShortestPathBetweenSectors(startSector, endSector, ignoreShipConstraints, ignoreMapNotes, mapGraph);

    return path.length;
  }

  List<int> getShortestPathBetweenSectors(int startSector, int endSector, bool ignoreShipConstraints, bool ignoreMapNotes, [Map<dynamic, dynamic>? mapGraph]) {
    List<int> path = [];

    if (startSector == endSector) {
      return [];
    }

    if (mapGraph != null) {
      List<dynamic> foundPath = Dijkstra.findPathFromGraph(mapGraph, startSector, endSector);

      if (foundPath.isNotEmpty) {
        for (dynamic w in foundPath) {
          path.add(w as int);
        }
      }
    } else {
      Map<dynamic, dynamic> vsdMapGraph = {};

      for (VisitedSectorData vsd in visitedSectorData.values) {
        if (vsd.portDisposition == 9) {
          continue;
        }

        Map<dynamic, dynamic> vsdMap = {};

        vsdMapGraph[vsd.sectorNumber] = vsdMap;

        for (int warp in vsd.warps) {
          if (isHiddenLandmarkSector(warp)) {
            continue;
          }

          if (warp == vsd.wormhole && !ignoreShipConstraints) {
            // only ships with a Quantum Tunneler can use this warp
            if (!player.currentShip.hasQuantumTunneler) {
              continue;
            }
          }

          if (mapNotes != null && mapNotes!.containsKey(warp)) {
            MapNote mapNote = mapNotes![warp]!;

            if (mapNote.goodSector && !autopilotUsingGreen) {
              continue;
            }

            if (mapNote.warningSector && !autopilotUsingYellow) {
              continue;
            }

            if (mapNote.badSector && !autopilotUsingRed) {
              continue;
            }
          }

          vsdMap[warp] = 1;
        }
      }

      List<dynamic> foundPath = Dijkstra.findPathFromGraph(vsdMapGraph, startSector, endSector);

      if (foundPath.isNotEmpty) {
        for (dynamic w in foundPath) {
          path.add(w as int);
        }
      }
    }

    if (path.isNotEmpty) {
      if (path[0] == startSector) {
        path.removeAt(0);
      }
    }

    return path;
  }

  int get stardockSectorNumber => getStardockSectorNumber();

  int getStardockSectorNumber() {
    if (_stardockSectorNumber == 0) {
      for (VisitedSectorData vsd in visitedSectorData.values) {
        if (vsd.sectorNumber <= 10) {
          if (vsd.portClassification.contains('STARDOCK')) {
            _stardockSectorNumber = vsd.sectorNumber;
            return vsd.sectorNumber;
          }
        }
      }

      return 0;
    } else {
      return _stardockSectorNumber;
    }
  }

  Future attemptDisembark(Sector sector, Port port, Function? callbackFn) async {
    if (player.turnsLeft >= galaxy.getIntProperty('turnsToDisembark')) {
      disembarkingAttemptInProgress = true;
      clearCasinoGame();

      app.galaxyManager.disembarkShip(activeGalaxyID, player.currentShipID, currentSectorNumber, currentSector.portID, (result) {
        disembarkingAttemptInProgress = false;

        if (result == 'DISEMBARKSUCCESSFUL') {
          port.currentShipID = 0;
          player.currentShip.currentPortID = 0;
          getCurrentSectorShip(player.currentShipID).currentPortID = 0;
          player.turnsLeft -= galaxy.getIntProperty('turnsToDisembark');
          if (display == 'port') {
            display = 'sector';
          }
          displaySubMode = '';

          if (player.currentShip.isTowingShip) {
            Ship towedShip = player.currentShip.towedShip;
            if (towedShip.isValid) {
              towedShip.currentPortID = 0;
            }
            towedShip = getCurrentSectorShip(player.currentShip.towingShipID);
            if (towedShip.isValid) {
              towedShip.currentPortID = 0;
            }
            towedShip = getCurrentSectorShip(player.currentShip.towingShipID);
            if (towedShip.isValid) {
              towedShip.currentPortID = 0;
            }
          }

          if (callbackFn != null) {
            Future.delayed(Duration(milliseconds: 150), () {
              callbackFn();
            });
          }
        } else if (result == ProtocolCodes.NOT_ENOUGH_TURNS) {
          app.showFlushbarMessage('NOT ENOUGH TURNS LEFT');
        } else {
          app.showFlushbarMessage('UNABLE TO DISEMBARK. PLEASE RETRY.');
        }

        app.notifier.rebuildAll();
      });

      app.notifier.rebuildStage();
    } else {
      app.showFlushbarMessage('NOT ENOUGH TURNS LEFT');
    }
  }

  void checkHoloPrediction(BuildContext context) {
    if (checkingHoloPrediction) return;

    if (galaxy.getIntProperty('experimentalFeatures') != 1) return;

    if (!player.isValid || player.createdDate.year <= 2000) return;

    // Check if created today (UTC)
    DateTime now = DateTime.now().toUtc();
    DateTime created = player.createdDate.toUtc();
    bool isDay1 = (now.year == created.year && now.month == created.month && now.day == created.day);
    if (!isDay1) return;

    if (player.hasSeenEvent('holoPrediction')) return;

    int turnsPerDay = galaxy.getIntProperty('turnsPerDay');
    if (player.turnsLeft <= (turnsPerDay * 0.2)) {
      checkingHoloPrediction = true;

      app.galaxyManager.getHoloPrediction(activeGalaxyID, (result) {
        checkingHoloPrediction = false;

        if (result != ProtocolCodes.FAILURE) {
          app.showSimpleDialog(
            'HOLO-PREDICTION FORECAST',
            result,
            ['OK'],
            (btn) {
              app.closeDialog();
              app.galaxyManager.addEventToPlayer(activeGalaxyID, 'holoPrediction', (_) {
                player.addEventToPlayer('holoPrediction');
              });
            },
            type: 'largeLandscapeDialog',
            useDialog2: true,
          );
        }
      });
    }
  }

  void showShipPreview(ShipClass shipClass) {
    app.showCustomWidgetDialog(
      ShipClassPreviewWidget(shipClass),
      app.displayHeight * 2.1,
      app.displayHeight * 1.7,
    );
  }

  // ================================================================
  // MESSAGING / MONITORS
  // ================================================================
  Future updateActivePlayerData() async {
    await app.galaxyManager.getActivePlayerData(activeGalaxyID, (result) {
      if (result.contains('|')) {
        List<String> arr = result.split('|');

        galaxy.activePlayers = int.parse(arr[0]);
        galaxy.totalPlayers = int.parse(arr[1]);
      }
    });
  }

  void startMessageMonitor() {
    Future.delayed(Duration(milliseconds: Settings.messageMonitorInterval), () {
      monitorMessages();
    });
  }

  Future monitorMessages() async {
    if (app.game.activeGalaxyID > 0 && app.game.activePlayerID > 0) {
      try {
        lastMessageRetrieval = DateTime.now();

        app.galaxyManager.getPlayerMessages(app.game.activeGalaxyID, app.game.activePlayerID, (result) {
          try {
            String json = result;

            if (app.game.activeGalaxyID == 0 && app.game.activePlayerID == 0) {
              return;
            }

            if (json != ProtocolCodes.FAILURE) {
              if (json == ProtocolCodes.SESSION_EXPIRED) {
                return; // player has logged out or something
              }

              List<Message> msgs = [];

              dynamic list = jsonDecode(json);

              for (dynamic dmap in list) {
                Message msg = Message.fromJson(dmap);
                msgs.add(msg);
              }

              for (Message msg in msgs) {
                if (!messagesProcessed.contains(msg.messageID)) {
                  try {
                    processMessage(msg);
                  } catch (ex) {
                    app.log('ERROR PROCESSING MESSAGE (): ' + ex.toString());
                  }

                  messagesProcessed.add(msg.messageID);
                }
              }
            }
          } catch (ex) {
            app.log('ERROR PROCESSING PLAYER MESSAGES. ' + ex.toString());
          }
        });
      } catch (ex) {
        app.log('ERROR MONITORING MESSAGE QUEUE: ' + ex.toString());
      }
    }

    Future.delayed(Duration(milliseconds: otherPlayersAreInSector ? (Settings.messageMonitorInterval * .5).floor() : Settings.messageMonitorInterval), () async {
      monitorMessages();

      int msSinceLastServerVersionCheck = DateTime.now().millisecondsSinceEpoch - lastServerVersionCheck.millisecondsSinceEpoch;
      if (msSinceLastServerVersionCheck > (1000 * 60 * 5)) {
        lastServerVersionCheck = DateTime.now();
        app.serverVersion = await app.galaxyManager.getServerVersion();
      }
    });
  }

  void startExturnMonitor() {
    /*
    Future.delayed(Duration(minutes: Settings.exturnMonitorInterval), () {
      monitorExturn();
    });*/
  }

  Future monitorExturn() async {
    /*
    if (app.game.activeGalaxyID > 0 && app.game.activePlayerID > 0) {
      SectorumApp.instance.galaxyManager.checkExturn(activeGalaxyID);
    }

    Future.delayed(Duration(minutes: Settings.exturnMonitorInterval), () {
      monitorExturn();
    });*/
  }

  Future processMessage(Message msg) async {
    // IMPORTANT!!!!
    // because this function is called from a future after a network call has completed, the variables are not the same as the game class variables,
    // but rather, copies created at the time the network call was made; so we need to get a fresh copy of the game
    // class for processing the message, and refer to it inside this function for all game variables we want to alter; additionally, if the message handling needs to call
    // another function that modifies game variables, THAT function should also use fully-qualified paths to get to the variable.
    // FOR EXAMPLE:
    //    1) Do NOT write "player.active = false". DO write "game.player.active = false"
    //    2) If you call a function, such as "doSectorVisitedDataUpdate(game.currentSector)"; the game.currentSector reference is correct. HOWEVER, the doSectorVisitedDataUpdate
    //       function access the visitedSectorData array in the game class, so it has to be changed to SectorumApp.instance.game.visitedSectorData so that it is safe for the
    //       message callback to handle
    //
    // THIS ISSUE IS COMPLEX AND STILL NEEDS TO BE THOUGHT ABOUT; SO IF YOU HAVE QUESTIONS, MAKE SURE TO ASK
    SectorumGame game = SectorumApp.instance.game;

    if (msg.fromPlayerID == game.activePlayerID) {
      return;
    }

    if (msg.key == 'alert') {
      app.showFlushbarMessage(msg.text);
    } else if (msg.key == 'shipchanged') {
      // a ship in this sector changed properties (maybe it dumped inventory, changed pilots, etc...); likely the ship was changed by another player (either their ship
      // or they gave something to your ship)
      int shipID = msg.shipID;

      if (msg.sectorNumber != game.currentSectorNumber) {
        return;
      }

      Ship changedShip = Ship();

      changedShip = await app.galaxyManager.getShipInSector(game.activeGalaxyID, game.currentSectorNumber, shipID);

      if (game.player.ships.containsKey(changedShip.shipID)) {
        game.player.ships[changedShip.shipID] = changedShip;
      }

      int idx = -1;

      for (Ship ship in game.currentSectorShips) {
        if (ship.shipID == changedShip.shipID) {
          idx = game.currentSectorShips.indexOf(ship);
        }
      }

      if (idx >= 0) {
        game.currentSectorShips[idx] = changedShip;
      }

      app.notifier.rebuildGameScreen();
    } else if (msg.key == 'exturncompleted') {
      game.lastEmailCheck = DateTime.now()..subtract(Duration(minutes: 2));

      // this will bring in the updated sector, planets, and ports
      game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
      game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);

      // get the updated player / ship
      game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);

      game.exturnWarningActive = false;
      game.galaxy.exturnWarningActive = false;

      app.showFlushbarMessage('EXTURN COMPLETED!');
      app.notifier.rebuildAll();
    } else if (msg.key == 'turntickcompleted') {
      game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);
      game.galaxy = await app.galaxyManager.reloadGalaxy(game.activeGalaxyID, false, '');
      app.showFlushbarMessage(msg.text.isNotEmpty ? msg.text : 'TURN TICK COMPLETED!');
      app.notifier.rebuildAll();
    } else if (msg.key == 'moveship') {
      // a player moved in or out of a sector
      if (msg.toSectorNumber == game.currentSectorNumber) {
        // a ship moved IN
        Ship ship = Ship.fromJson(msg.obj);

        if (ship.stealthModeEnabled) {
          DateTime now = DateTime.now();
          DateTime hiddenUntil = now.add(Duration(milliseconds: 2500));
          ship.hiddenUntil = hiddenUntil;

          Future.delayed(Duration(milliseconds: 2500), () {
            ship.hiddenUntil = DateTime(2000, 1, 1);
            app.showFlushbarMessage('SHIP (' + msg.shipName.toUpperCase() + ') JUST WARPED IN TO THE SECTOR!');
            app.notifier.rebuildGameScreen();
          });
        }

        if (game.currentSectorShips.where((s) => s.shipID == ship.shipID).isEmpty) {
          game.currentSectorShips.add(ship);

          if (!ship.stealthModeEnabled) {
            app.showFlushbarMessage('SHIP (' + msg.shipName.toUpperCase() + ') JUST WARPED IN TO THE SECTOR!');
          }

          app.notifier.rebuildAll();
        }
      } else if (msg.fromSectorNumber == game.currentSectorNumber) {
        // a ship moved OUT
        if (game.currentSectorShips.where((s) => s.shipID == msg.shipID).isNotEmpty) {
          game.currentSectorShips.removeWhere((s) => s.shipID == msg.shipID);
          app.showFlushbarMessage('SHIP (' + msg.shipName.toUpperCase() + ') JUST WARPED AWAY!');
          app.notifier.rebuildAll();
        }
      }
    } else if (msg.key == 'addship') {
      if (msg.sectorNumber == game.currentSectorNumber) {
        int newShipID = msg.shipID;

        Ship newShip = await app.galaxyManager.getShipInSector(game.activeGalaxyID, game.currentSectorNumber, newShipID);

        if (game.currentSectorShips.where((s) => s.shipID == newShip.shipID).isEmpty) {
          game.currentSectorShips.add(newShip);

          if (newShip.owningPlayerID == game.activePlayerID) {
            game.player.ships[newShipID] = newShip;
          }

          app.notifier.rebuildAll();
        }
      }
    } else if (msg.key == 'shipdocked') {
      if (msg.sectorNumber == game.currentSectorNumber) {
        if (game.currentSector.hasPort && msg.portID == game.currentSector.port!.portID) {
          game.currentSector.port!.currentShipID = msg.shipID;
          Ship? ownedShip = game.player.ships[msg.shipID];
          bool ownedShipLocationChanged = ownedShip != null && ownedShip.currentPortID != msg.portID;

          if (game.currentSectorShips.where((s) => s.shipID == msg.shipID).isEmpty) {
            Ship ship = Ship.fromJson(msg.obj);
            game.currentSectorShips.add(ship);
          } else {
            Ship ship = game.currentSectorShips.firstWhere((s) => s.shipID == msg.shipID);
            ship.currentPortID = game.currentSector.port!.portID;
          }

          if (ownedShip != null) {
            ownedShip.currentPortID = msg.portID;

            if (ownedShipLocationChanged) {
              game._markPlayerShipStateChanged();
            }
          }

          if (game.player.currentShipID == msg.shipID) {
            game.display = 'port';
            game.displaySubMode = '';
            game.displayArgs['portid'] = msg.portID;
          }

          app.showFlushbarMessage('SHIP (' + msg.shipName.toUpperCase() + ') JUST DOCKED!');
          app.notifier.rebuildGameScreen();
        }
      }
    } else if (msg.key == 'shipdisembarked') {
      if (msg.sectorNumber == game.currentSectorNumber) {
        if (game.currentSector.hasPort && msg.portID == game.currentSector.port!.portID) {
          game.currentSector.port!.currentShipID = 0;
          Ship? ownedShip = game.player.ships[msg.shipID];
          bool ownedShipLocationChanged = ownedShip != null && ownedShip.currentPortID != 0;

          if (game.currentSectorShips.where((s) => s.shipID == msg.shipID).isEmpty) {
            Ship ship = Ship.fromJson(msg.obj);
            game.currentSectorShips.add(ship);
          } else {
            Ship ship = game.currentSectorShips.firstWhere((s) => s.shipID == msg.shipID);
            ship.currentPortID = 0;
          }

          if (ownedShip != null) {
            ownedShip.currentPortID = 0;

            if (ownedShipLocationChanged) {
              game._markPlayerShipStateChanged();
            }
          }

          if (game.player.currentShipID == msg.shipID) {
            game.display = 'sector';
            game.displaySubMode = '';
            game.displayArgs.clear();
          }

          app.showFlushbarMessage('SHIP (' + msg.shipName.toUpperCase() + ') JUST DISEMBARKED!');
          app.notifier.rebuildAll();
        }
      }
    } else if (msg.key == 'shiplanded') {
      if (msg.sectorNumber == game.currentSectorNumber) {
        if (game.currentSector.hasPlanet(msg.planetID)) {
          Planet planet = game.currentSector.getPlanetByID(msg.planetID)!;
          Ship? ownedShip = game.player.ships[msg.shipID];
          bool ownedShipLocationChanged = ownedShip != null && ownedShip.currentPlanetID != msg.planetID;

          if (game.currentSectorShips.where((s) => s.shipID == msg.shipID).isEmpty) {
            Ship ship = Ship.fromJson(msg.obj);
            game.currentSectorShips.add(ship);
          } else {
            Ship ship = game.currentSectorShips.firstWhere((s) => s.shipID == msg.shipID);
            ship.currentPlanetID = msg.planetID;
          }

          if (ownedShip != null) {
            ownedShip.currentPlanetID = msg.planetID;

            if (ownedShipLocationChanged) {
              game._markPlayerShipStateChanged();
            }
          }

          if (game.player.currentShipID == msg.shipID) {
            game.display = 'planet';
            game.displaySubMode = '';
            game.displayArgs['planetid'] = msg.planetID;
          }

          app.showFlushbarMessage('SHIP (' + msg.shipName.toUpperCase() + ') JUST LANDED ON ' + planet.planetName.toUpperCase() + '!');
          app.notifier.rebuildAll();
        }
      }
    } else if (msg.key == 'shiplaunched') {
      if (msg.sectorNumber == game.currentSectorNumber) {
        if (game.currentSector.hasPlanet(msg.planetID)) {
          Planet planet = game.currentSector.getPlanetByID(msg.planetID)!;
          Ship? ownedShip = game.player.ships[msg.shipID];
          bool ownedShipLocationChanged = ownedShip != null && (ownedShip.currentPlanetID != 0 || ownedShip.inCitadelOnCurrentPlanet);

          if (game.currentSectorShips.where((s) => s.shipID == msg.shipID).isEmpty) {
            Ship ship = Ship.fromJson(msg.obj);
            game.currentSectorShips.add(ship);
          } else {
            Ship ship = game.currentSectorShips.firstWhere((s) => s.shipID == msg.shipID);
            ship.currentPlanetID = 0;
          }

          if (ownedShip != null) {
            ownedShip.currentPlanetID = 0;
            ownedShip.inCitadelOnCurrentPlanet = false;

            if (ownedShipLocationChanged) {
              game._markPlayerShipStateChanged();
            }
          }

          if (game.player.currentShipID == msg.shipID) {
            game.display = 'sector';
            game.displaySubMode = '';
            game.displayArgs.clear();
          }

          app.showFlushbarMessage('SHIP (' + msg.shipName.toUpperCase() + ') JUST LAUNCHED FROM ' + planet.planetName.toUpperCase() + '!');
          app.notifier.rebuildGameScreen();
        }
      }
    } else if (msg.key == 'shipscanned') {
      // only show the "we are being scanned" message to players that are actively in the sector; if they have scanned ships elsewhere, they will not receive the message
      if (msg.shipID == game.player.currentShipID) {
        app.showFlushbarMessage('YOU HAVE BEEN SCANNED (' + msg.data.toUpperCase() + ')!');
      }
    } else if (msg.key == 'hostilewarning') {
      String hostileName = (msg.shipName ?? 'A HOSTILE SHIP').toUpperCase();
      List<String> parts = (msg.data ?? '').split('|');
      String seconds = parts.length > 1 ? parts[1] : '5';
      app.showFlushbarMessage('WARNING: ' + hostileName + ' IS LOCKING WEAPONS! FLEE OR DOCK WITHIN ' + seconds + 's!');
    } else if (msg.key == 'shipattacked' || msg.key == 'hostileattack') {
      if (msg.toShipID == game.player.currentShipID) {
        Future.delayed(Duration(milliseconds: 200), () {
          List<String> rarr = msg.data.split(Constants.TW_SEPARATOR);

          String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
          ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));

          String attackReport = rarr[0];
          String attackerResult = sar.attackerResult;
          String defenderResult = sar.defenderResult;

          game.customWidgetOverlay = BattleReportWidget(
            title: 'YOU HAVE BEEN ATTACKED!',
            width: app.stageContentWidth * .85,
            height: app.stageContentHeight * .85,
            reportData: attackReport,
            sectorEntryReport: true,
            img: 'assets/images/launchship.png',
            buttons: ['DONE'],
            outcomeTitle: game.combat.getCombatOutcomeTitle(attackerResult, defenderResult),
            outcomeColor: game.combat.getCombatOutcomeColor(attackerResult, defenderResult),
            viewReportCompleteFn: (btn) async {
              if (btn == 'DONE') {
                if (defenderResult == 'SAFE') {
                  // get updated ship
                  Ship updatedDefenderShip = await app.galaxyManager.getPlayerShip(activeGalaxyID, player.currentShipID);
                  game.player.ships[player.currentShipID] = updatedDefenderShip;

                  if (attackerResult == 'SAFE') {
                    // whether other ship was scanned or not, we do not know updated data until we rescan it
                  } else {
                    // attacker was destroyed or podded, so remove them from the ship list
                    game.currentSectorShips.removeWhere((s) => s.shipID == msg.fromShipID);
                    game.currentSector.navHaz += 3;
                    if (game.currentSector.navHaz > 100) {
                      game.currentSector.navHaz = 100;
                    }
                  }
                } else if (defenderResult == 'PODDED') {
                  game.player = await app.galaxyManager.getPlayer(game.activeGalaxyID);
                  game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
                  game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
                } else if (defenderResult == 'KILLED') {
                  game.gameOver = true;
                }

                app.notifier.rebuildAll();
              }
            },
          );
          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildAll();
        });

        app.closePopups();
      }
    } else if (msg.key == 'newemail') {
      // if we haven't loaded emails yet, the player will be loading htem fully when they go to the comm screen,
      // so we don't bother examining the content of the new mail
      if (game.playerEmails != null) {
        // this means we already loaded emails, so we just add this one more to the list
        dynamic map = msg.obj;

        Email email = Email.fromJson(map);

        game.playerEmails!.add(email);
      }

      game.newSubspaceMail = true;
      app.showFlushbarMessage('YOU HAVE A NEW SUBSPACE MAIL MESSAGE');

      app.notifier.rebuildMenu();
    } else if (msg.key == 'newprivatemessage') {
      game.newSubspaceRadioMessage = true;
      app.showFlushbarMessage('YOU HAVE A NEW PRIVATE RADIO MESSAGE FROM ' + msg.data.toUpperCase());
    } else if (msg.key == 'newhailmessage') {
      String txt = msg.text;
      String sourceShipName = msg.data;

      if (txt.contains('[SELFIE]')) {
        txt = txt.replaceAll('[SELFIE]', '').trim();
        game.showingBlorpFlash = true;
        app.notifier.rebuildGameScreen();
      }

      if (AlienCommunicationWidget.handleIncomingHail(msg.fromShipID, msg.fromPlayerID, sourceShipName, txt)) {
        return;
      }

      if (!app.showingDialog || !app.showingDialog2) {
        List<String> btns = ['RESPOND', 'CLOSE'];
        // Only hide respond button for the specific NPC
        if (sourceShipName.toUpperCase().contains('SERVICE DRONE THETA')) {
          btns = ['CLOSE'];
        }

        app.showSimpleDialog('HAIL FROM ' + (sourceShipName.toLowerCase().startsWith('the') ? '' : 'THE ') + sourceShipName.toUpperCase(), txt, btns, (btn) {
          if (btn == 'RESPOND') {
            app.closeDialog();

            Future.delayed(Duration(milliseconds: 150), () {
              app.showTextEntryDialog('SEND HAIL TO ' + (sourceShipName.toLowerCase().startsWith('the') ? '' : 'THE ') + sourceShipName.toUpperCase() + ':', '[MESSAGE]', true, (btn, txt) {
                if (btn == 'DONE') {
                  if (txt != '[MESSAGE]') {
                    app.galaxyManager.sendHail(game.activeGalaxyID, game.player.currentShipID, msg.fromShipID, txt, (_) {});
                  }
                }
              }, maxLength: 100, useDialog2: app.showingDialog);
            });
          } else {
            app.closeDialog();
          }
        }, useDialog2: app.showingDialog);
      } else {
        app.showFlushbarMessage('HAIL FROM ' + (sourceShipName.toLowerCase().startsWith('the') ? '' : 'THE ') + sourceShipName.toUpperCase() + ': ' + txt);
      }
    } else if (msg.key == 'portattacked') {
      // a player attacked a port in this sector (we reload the port and any ships that may have attacked - note that the ATTACKER doesn't receive this message)
      if (msg.sectorNumber == game.currentSectorNumber) {
        game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber);
        game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, game.player.currentShip.currentSectorNumber, true, true, true);
        app.showFlushbarMessage(msg.text);
        app.notifier.rebuildAll();
      }
    } else if (msg.key == 'inventorytransferred') {
      //           msg.text = fromShip.shipName.ToUpper() + " TRANSFERRED " + amountToTransfer + " " + invName.ToUpper() + " TO " + toShip.shipName.ToUpper() + "!";
      //     msg.data = itemKey + "_" + amountToTransfer + "_" + invID;
      //   msg.fromShipID = fromShip.shipID;
      //   msg.toShipID = toShip.shipID;

      if (msg.toShipID == game.player.currentShip.shipID) {
        Ship ship = game.player.currentShip;

        String itemKey = msg.data.split('_')[0];
        int amountToTransfer = int.parse(msg.data.split('_')[1]);
        int invID = int.parse(msg.data.split('_')[2]);

        if (itemKey == 'credit') {
          ship.credits += amountToTransfer;
        } else if (itemKey == 'fuel') {
          ship.fuelHolds += amountToTransfer;
        } else if (itemKey == 'organics') {
          ship.organicsHolds += amountToTransfer;
        } else if (itemKey == 'equipment') {
          ship.equipmentHolds += amountToTransfer;
        } else if (itemKey == 'colonist') {
          ship.colonistHolds += amountToTransfer;
        } else if (itemKey == 'hold') {
          ship.totalHolds += amountToTransfer;
        } else if (itemKey == 'fighter') {
          ship.fighters += amountToTransfer;
        } else if (itemKey == 'shield') {
          ship.shields += amountToTransfer;
        } else if (itemKey.startsWith('item')) {
          Inventory toInv = ship.getInventoryItem(itemKey, false);
          if (toInv.isValid) {
            toInv.count += amountToTransfer;
          } else {
            Inventory inv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID);
            inv.count = amountToTransfer;
            inv.inventoryID = invID;

            game.player.currentShip.inventory.add(inv);
          }
        }
      }

      app.showFlushbarMessage(msg.text);
      app.notifier.rebuildAll();
    } else if (msg.key == 'bountycompleted') {
      game.unclaimedBounty = true;
      app.showFlushbarMessage(msg.data);
      app.notifier.rebuildAll();
    } else if (msg.key == 'redmatterset') {
      Planet? planet = game.currentSector.getPlanetByID(msg.planetID);

      if (planet != null) {
        planet.redMatterDeviceDeployedBy = msg.playerID;
        planet.redMatterDeviceExplodes = DateTime.parse(msg.data);
        app.notifier.rebuildAll();
      }

      app.showFlushbarMessage(msg.text);
    } else if (msg.key == 'planetexplodes') {
      if (currentSectorNumber == msg.sectorNumber) {
        game.currentSector.navHaz += 10;
        if (game.currentSector.navHaz > 100) {
          game.currentSector.navHaz = 100;
        }
        currentSector.removePlanet(msg.planetID);
        currentSectorShips.removeWhere((ship) => ship.currentPlanetID == msg.planetID);
        doSectorVisitedDataUpdate(currentSector);

        if (game.player.currentShip.currentPlanetID == msg.planetID) {
          game.gameOver = true;
          app.user.galaxies.remove(activeGalaxyID);
          if (galaxy.eliminationMode == Constants.ELIMINATION_MODE_STANDARD) {
            app.user.galaxies.add(activeGalaxyID * -1);
          }
        }

        app.notifier.rebuildAll();

        // The event is intentionally sent before affected ships are destroyed
        // so their pilots receive it. Refresh shortly afterward to reconcile
        // the immediate local removal with the completed server transaction.
        Future.delayed(Duration(milliseconds: 250), () async {
          if (currentSectorNumber == msg.sectorNumber && !game.gameOver) {
            game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, msg.sectorNumber, true, true, true);
            app.notifier.rebuildAll();
          }
        });
      }

      app.showFlushbarMessage(msg.text);
    } else if (msg.key == 'redmatterdevicestopped') {
      Planet? planet = game.currentSector.getPlanetByID(msg.planetID);

      if (planet != null) {
        planet.redMatterDeviceDeployedBy = 0;
        planet.redMatterDeviceExplodes = DateTime(2000, 1, 1);

        app.notifier.rebuildAll();
      }

      app.showFlushbarMessage(msg.text);
    } else if (msg.key == 'newceoelected') {
      if (game.player.corporationID == msg.corporationID) {
        game.player.corporation!.owningPlayerID = msg.playerID;
        game.player.corporation!.owningPlayerName = msg.playerName;

        app.showFlushbarMessage(game.player.corporationName.toUpperCase() + ' HAS ELECTED ' + msg.playerName.toUpperCase() + ' AS ITS NEW CEO!');

        app.notifier.rebuildAll();
      }
    } else if (msg.key == 'corporationdissolved') {
      if (game.player.corporationID == msg.corporationID) {
        app.showFlushbarMessage(msg.corporationName.toUpperCase() + ' HAS BEEN DISSOLVED!');
      }

      corporationDissolved(msg.corporationID);
    } else if (msg.key == 'planetrenamed') {
      Planet? planet = game.currentSector.getPlanetByID(msg.planetID);

      if (planet != null) {
        app.showFlushbarMessage(planet.planetName + ' HAS BEEN RENAMED TO ' + msg.text);

        planet.planetName = msg.text;
        app.notifier.rebuildAll();
      }
    } else if (msg.key == 'portrenamed') {
      if (game.currentSector.hasPort && game.currentSector.port != null && game.currentSector.port!.portID == msg.portID) {
        app.showFlushbarMessage(game.currentSector.port!.portName + ' HAS BEEN RENAMED TO ' + msg.text);

        game.currentSector.port!.portName = msg.text;
        app.notifier.rebuildAll();
      }
    } else if (msg.key == 'newplanet') {
      dynamic map = msg.obj;

      Planet planet = Planet.fromJson(map);

      if (game.currentSector.planets.where((p) => p.planetID == planet.planetID).isEmpty) {
        game.currentSector.planets.add(planet);
      }
      app.notifier.rebuildGameScreen();
    } else if (msg.key == 'planetupdated') {
      dynamic map = msg.obj;

      Planet planet = Planet.fromJson(map);

      if (game.currentSector.planets.where((p) => p.planetID == planet.planetID).isNotEmpty) {
        int idx = -1;

        for (Planet p in game.currentSector.planets) {
          if (p.planetID == planet.planetID) {
            idx = currentSector.planets.indexOf(p);
            break;
          }
        }

        game.currentSector.planets[idx] = planet;
      }
      app.notifier.rebuildGameScreen();
    } else if (msg.key == 'removeship') {
      if (game.player.currentShip.towingShipID == msg.shipID) {
        game.player.currentShip.towingShipID = 0;
      }

      for (Ship ship in game.currentSectorShips) {
        if (ship.towingShipID == msg.shipID) {
          ship.towingShipID = 0;
        }
      }

      game.player.removeShipByID(msg.shipID);
      game.currentSectorShips.removeWhere((s) => s.shipID == msg.shipID);
      app.notifier.rebuildGameScreen();
    } else if (msg.key == 'shipcreditschanged') {
      for (Ship ship in game.currentSectorShips) {
        if (ship.shipID == msg.shipID) {
          ship.credits += msg.quantity;
        }
      }
    } else if (msg.key == 'shiprepaired') {
      for (Ship ship in game.currentSectorShips) {
        if (ship.shipID == msg.shipID) {
          ship.disabled = false;
        }
      }

      app.notifier.rebuildGameScreen();
    } else if (msg.key == 'playermoved') {
      // this message is sent if someone else moved you (usually from towing)
      if (msg.toPlayerID == game.activePlayerID) {
        int oldSectorNumber = msg.fromSectorNumber;
        int newSectorNumber = msg.toSectorNumber;
        game.display = 'sector';
        game.displaySubMode = '';
        game.displayArgs.clear();

        // someone else has moved us into a new sector; usually from a tow
        game.player.lastSectorNumber = oldSectorNumber;
        game.player.currentSectorNumber = newSectorNumber;
        game.player.currentShip.relocateToSector(newSectorNumber);
        if (oldSectorNumber > 0) {
          game.player.currentShip.lastSectorNumber = oldSectorNumber;
        }
        game._markPlayerShipStateChanged();

        game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, newSectorNumber);
        game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, newSectorNumber, true, true, true);

        game.doSectorVisitedDataUpdate(game.currentSector);

        if (msg.text.isNotEmpty) {
          app.showFlushbarMessage(msg.text);
        }

        app.notifier.rebuildAll();
      }
    } else if (msg.key == 'newvisitedsector') {
      if (msg.toPlayerID == game.activePlayerID) {
        Sector newSector = await app.galaxyManager.getSector(game.activeGalaxyID, msg.sectorNumber);
        doSectorVisitedDataUpdate(newSector);
      }
    } else if (msg.key == 'navhazupdate') {
      if (game.currentSectorNumber == msg.sectorNumber) {
        game.currentSector.navHaz = double.parse(msg.data);
        app.notifier.rebuildAll();
      }
    } else if (msg.key == 'galaxystatusupdate') {
      List<String> arr = msg.data.split(Constants.TW_SEPARATOR);

      String locked = arr[0];
      String closed = arr[1];
      String txtMsg = arr[2];
      String alertMsg = arr[3];

      galaxy.locked = locked == ProtocolCodes.SUCCESS;
      galaxy.closed = closed == ProtocolCodes.SUCCESS;

      bool msgDisplayed = false;

      galaxy.alertMessage = alertMsg;

      if (txtMsg != 'EMPTY') {
        app.showFlushbarMessage(txtMsg);
        msgDisplayed = true;
      }

      if (!msgDisplayed) {
        if (galaxy.closed) {
          app.showFlushbarMessage('THIS GALAXY IS NOW CLOSED DUE TO MAINTENANCE. PLEASE RETURN TO THE MAIN MENU.');
        } else if (galaxy.locked) {
          app.showFlushbarMessage('THIS GALAXY IS NOW LOCKED TO NEW LOGINS IN PREPARATION FOR UPCOMING MAINTENANCE. PLEASE RETURN TO THE MAIN MENU.');
        }
      }

      app.notifier.rebuildAll();
    } else if (msg.key == 'planetownershipchanged') {
      if (msg.sectorNumber == game.currentSectorNumber) {
        Planet? planet = game.currentSector.getPlanetByID(msg.planetID);

        if (planet != null) {
          List<String> darr = msg.data.split('|');

          planet.owningPlayerID = int.parse(darr[0]);
          planet.owningPlayerName = darr[1];
          planet.owningCorporationID = int.parse(darr[2]);

          if (darr.length > 3 && darr[3].isNotEmpty) {
            planet.owningCorporationName = darr[3];
          }

          app.notifier.rebuildAll();
        }
      }
    } else if (msg.key == 'planetmoved') {
      bool playerWasOnPlanet = game.player.currentShip.currentPlanetID == msg.planetID;
      bool currentSectorWasOrigin = game.currentSectorNumber == msg.fromSectorNumber;
      bool currentSectorWasDestination = game.currentSectorNumber == msg.toSectorNumber;
      String planetName = game.currentSector.getPlanetByID(msg.planetID)?.planetName ?? '';

      Sector destinationSector = await game.synchronizePlanetMove(msg.planetID, msg.fromSectorNumber, msg.toSectorNumber);
      planetName = planetName.isNotEmpty ? planetName : destinationSector.getPlanetByID(msg.planetID)?.planetName ?? 'UNKNOWN';

      if (playerWasOnPlanet) {
        app.showFlushbarMessage('PLANET ${planetName.toUpperCase()} HAS WARPED TO SECTOR #${msg.toSectorNumber} WITH YOU ON IT!');
      } else if (currentSectorWasOrigin) {
        app.showFlushbarMessage('PLANET ${planetName.toUpperCase()} HAS WARPED OUT OF THE SECTOR!');
      } else if (currentSectorWasDestination) {
        app.showFlushbarMessage('PLANET ${planetName.toUpperCase()} HAS WARPED INTO THE SECTOR!');
      }

      app.notifier.rebuildAll();
    } else if (msg.key == 'exturnwarning') {
      exturnWarningActive = true;
      galaxy.exturnWarningActive = true;

      app.notifier.rebuildAll();
    } else if (msg.key == 'shipraided') {
      List<String> rarr = msg.data.split(Constants.TW_SEPARATOR);

      if (rarr.length < 2) {
        return;
      }

      String shipActionResultStr = rarr[1].replaceAll('[QUOTE]', '"');
      ShipActionResult sar = ShipActionResult.fromJson(jsonDecode(shipActionResultStr));
      int targetShipID = msg.toShipID > 0 ? msg.toShipID : sar.targetShipID;
      Ship? targetShip = game.player.ships[targetShipID];

      if (targetShip == null) {
        return;
      }

      // New servers keep the supposedly unknown evasion destination out of the
      // attacker's command response and send it only in the defender's message.
      // stoppingSector remains as a rolling-deployment fallback.
      int evasionSector = msg.toSectorNumber > 0 ? msg.toSectorNumber : sar.stoppingSector;

      if (evasionSector > 0) {
        targetShip.relocateToSector(evasionSector);
        if (msg.fromSectorNumber > 0) {
          targetShip.lastSectorNumber = msg.fromSectorNumber;
        }
        game._markPlayerShipStateChanged();

        if (game.currentSectorNumber == evasionSector) {
          bool sectorShipFound = false;

          for (Ship sectorShip in game.currentSectorShips) {
            if (sectorShip.shipID == targetShipID) {
              sectorShip.relocateToSector(evasionSector);
              if (msg.fromSectorNumber > 0) {
                sectorShip.lastSectorNumber = msg.fromSectorNumber;
              }
              sectorShipFound = true;
              break;
            }
          }

          if (!sectorShipFound) {
            game.currentSectorShips.add(targetShip);
          }
        } else {
          game.currentSectorShips.removeWhere((ship) => ship.shipID == targetShipID);
        }

        if (targetShipID == game.player.currentShipID) {
          if (msg.fromSectorNumber > 0) {
            game.player.lastSectorNumber = msg.fromSectorNumber;
          } else if (game.player.currentSectorNumber != evasionSector) {
            game.player.lastSectorNumber = game.player.currentSectorNumber;
          }
          game.player.currentSectorNumber = evasionSector;

          game.display = 'sector';
          game.displaySubMode = '';
          game.displayArgs.clear();
          game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, evasionSector);
          game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, evasionSector, true, true, true);
          game.doSectorVisitedDataUpdate(game.currentSector);
        }

        app.notifier.rebuildAll();
      }

      if (targetShipID == game.player.currentShipID) {
        Future.delayed(Duration(milliseconds: 200), () {
          String raidReport = rarr[0];
          List<String> thingsStolen = sar.data.split('|');

          game.customWidgetOverlay = BattleReportWidget(
            title: 'YOU HAVE BEEN RAIDED!',
            width: app.stageContentWidth * .85,
            height: app.stageContentHeight * .85,
            reportData: raidReport,
            sectorEntryReport: true,
            img: 'assets/images/pirateflag.png',
            buttons: ['DONE'],
            outcomeTitle: 'YOU WERE RAIDED!',
            outcomeColor: Colors.red,
            viewReportCompleteFn: (btn) async {
              for (String str in thingsStolen) {
                if (str.isEmpty) {
                  continue;
                }

                String thingStolen = str.split('_')[0];
                int cnt = int.parse(str.split('_')[1]);

                if (thingStolen == 'credits') {
                  targetShip.credits -= cnt;
                } else if (thingStolen == 'shields') {
                  targetShip.shields -= cnt;
                } else if (thingStolen == 'fighters') {
                  targetShip.fighters -= cnt;
                } else if (thingStolen == 'holds') {
                  targetShip.totalHolds -= cnt;
                } else if (thingStolen == 'fuel') {
                  targetShip.fuelHolds -= cnt;
                } else if (thingStolen == 'organics') {
                  targetShip.organicsHolds -= cnt;
                } else if (thingStolen == 'equipment') {
                  targetShip.equipmentHolds -= cnt;
                } else if (thingStolen.startsWith('item')) {
                  Inventory inv = targetShip.getInventoryItem(thingStolen);
                  if (inv.isValid) {
                    inv.count -= cnt;
                    if (inv.count == 0) {
                      targetShip.removeInventory(inv.inventoryID);
                    }
                  }
                }
              }

              app.notifier.rebuildAll();
            },
          );
          game.showingCustomWidgetOverlay = true;
          app.notifier.rebuildAll();
        });

        app.closePopups();
      }
    } else if (msg.key == 'photonmissilelaunched') {
      if (msg.sectorNumber == game.currentSectorNumber) {
        game.currentSector.photonMissileDisruptionEnds = DateTime.parse(msg.data);
        app.notifier.rebuildAll();
      }
    }
  }
}
