import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/models/ship_action_result.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/sector_item.dart';
import 'package:sectorum/models/map_note.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/display/port_display_widget.dart';
import 'package:sectorum/widgets/display/planet_display_widget.dart';

void main() {
  test('hostile contact classification distinguishes pirates, friendly NPCs, and corporation allies', () {
    Player player = Player()
      ..playerID = 10
      ..corporationID = 20;
    Ship pirate = Ship()
      ..owningPlayerID = 30
      ..owningPlayerName = 'Pirate (Red Jack)'
      ..shipName = 'The Marauder';
    Ship police = Ship()
      ..owningPlayerID = 31
      ..owningPlayerIsNpc = true
      ..owningPlayerName = 'Police (Patrol)';
    Ship ally = Ship()
      ..owningPlayerID = 32
      ..owningCorporationID = 20;

    expect(pirate.isHostileToPlayer(player), isTrue);
    expect(police.isHostileToPlayer(player), isFalse);
    expect(ally.isHostileToPlayer(player), isFalse);
  });

  test('ship action results parse raid synchronization fields', () {
    ShipActionResult result = ShipActionResult.fromJson({
      'raidCooldownSecondsRemaining': 300,
      'stoppingSector': 108,
      'targetShipID': 1367,
    });

    expect(result.raidCooldownSecondsRemaining, 300);
    expect(result.stoppingSector, 108);
    expect(result.targetShipID, 1367);
  });

  test('gravity scans remain free when a legacy galaxy property has a cost', () {
    Galaxy galaxy = Galaxy()
      ..properties['pvpEnabled'] = '1'
      ..properties['turnsToRunGravityScanner'] = '5';

    expect(galaxy.gravityScannerTurnCost, 0);

    galaxy.properties['pvpEnabled'] = '0';
    expect(galaxy.gravityScannerTurnCost, 0);
  });

  test('raid reward snapshots update the canonical player ship immediately', () {
    Ship localShip = Ship()
      ..shipID = 42
      ..credits = 100
      ..fighters = 10
      ..fuelHolds = 2;
    Player player = Player()..ships[localShip.shipID] = localShip;
    Ship raidSnapshot = Ship()
      ..shipID = 42
      ..credits = 350
      ..fighters = 14
      ..fuelHolds = 7
      ..inventory.add(Inventory()
        ..inventoryID = 9
        ..itemKey = 'itemBloomMissile'
        ..count = 1);

    Ship mergedShip = player.mergeShipFromServer(raidSnapshot);

    expect(identical(mergedShip, localShip), isTrue);
    expect(player.ships[42]!.credits, 350);
    expect(player.ships[42]!.fighters, 14);
    expect(player.ships[42]!.fuelHolds, 7);
    expect(player.ships[42]!.inventory.single.itemKey, 'itemBloomMissile');
  });

  test('forced ship relocation clears stale dock and planet state', () {
    Ship ship = Ship()
      ..currentSectorNumber = 441
      ..lastSectorNumber = 461
      ..currentPortID = 17
      ..currentPlanetID = 1421
      ..inCitadelOnCurrentPlanet = true
      ..dockDate = DateTime(2026, 7, 17)
      ..landingEntryReport = 'old landing report'
      ..sectorEntryStatus = 99
      ..sectorEntryReport = 'old sector report';

    ship.relocateToSector(108);

    expect(ship.currentSectorNumber, 108);
    expect(ship.lastSectorNumber, 441);
    expect(ship.currentPortID, 0);
    expect(ship.currentPlanetID, 0);
    expect(ship.inCitadelOnCurrentPlanet, isFalse);
    expect(ship.dockDate, DateTime(2000, 1, 1));
    expect(ship.landingEntryReport, isEmpty);
    expect(ship.sectorEntryStatus, Constants.SECTOR_ENTRY_STATUS_IN_SECTOR);
    expect(ship.sectorEntryReport, isEmpty);

    ship.relocateToSector(108);
    expect(ship.lastSectorNumber, 441);
  });

  test('player ship refresh merges into existing objects and preserves client state', () {
    DateTime hiddenUntil = DateTime(2026, 7, 17, 12);
    Ship existingShip = Ship()
      ..shipID = 1367
      ..shipName = 'Old Name'
      ..credits = 10
      ..currentSectorNumber = 441
      ..currentPlanetID = 1421
      ..inCitadelOnCurrentPlanet = true
      ..scanned = true
      ..hiddenUntil = hiddenUntil
      ..tradeRoutePath = '441_108'
      ..tradeRoutePathList = [441, 108]
      ..colonyRoutePath = '441_222'
      ..colonyRoutePathList = [441, 222]
      ..inventory.add(Inventory()
        ..inventoryID = 1
        ..itemKey = 'oldItem');
    List<Inventory> existingInventory = existingShip.inventory;
    Player player = Player()..ships[existingShip.shipID] = existingShip;
    Ship serverShip = Ship()
      ..shipID = 1367
      ..shipName = 'The Galaxy Ghoul'
      ..credits = 25
      ..currentSectorNumber = 108
      ..currentPlanetID = 0
      ..inCitadelOnCurrentPlanet = false
      ..tradeRoutePath = '108_333'
      ..tradeRoutePathList = [108, 333]
      ..colonyRoutePath = '108_444'
      ..colonyRoutePathList = [108, 444]
      ..inventory.add(Inventory()
        ..inventoryID = 2
        ..itemKey = 'newItem');

    expect(player.mergeShipsFromServer([serverShip], responseIsStale: false), isTrue);

    Ship mergedShip = player.ships[1367]!;
    expect(identical(mergedShip, existingShip), isTrue);
    expect(identical(mergedShip.inventory, existingInventory), isTrue);
    expect(mergedShip.shipName, 'The Galaxy Ghoul');
    expect(mergedShip.credits, 25);
    expect(mergedShip.currentSectorNumber, 108);
    expect(mergedShip.currentPlanetID, 0);
    expect(mergedShip.inventory.single.itemKey, 'newItem');
    expect(mergedShip.inCitadelOnCurrentPlanet, isFalse);
    expect(mergedShip.scanned, isTrue);
    expect(mergedShip.hiddenUntil, hiddenUntil);
    expect(mergedShip.tradeRoutePathList, [108, 333]);
    expect(mergedShip.colonyRoutePathList, [108, 444]);
  });

  test('player ship refresh preserves citadel state on the same planet', () {
    Ship existingShip = Ship()
      ..shipID = 1367
      ..currentPlanetID = 1421
      ..inCitadelOnCurrentPlanet = true;
    Ship serverShip = Ship()
      ..shipID = 1367
      ..currentPlanetID = 1421
      ..inCitadelOnCurrentPlanet = false;

    existingShip.mergeServerSnapshot(serverShip);

    expect(existingShip.currentPlanetID, 1421);
    expect(existingShip.inCitadelOnCurrentPlanet, isTrue);
  });

  test('stale player ship refresh cannot overwrite a newer relocation', () {
    Ship relocatedShip = Ship()
      ..shipID = 1367
      ..currentSectorNumber = 108
      ..lastSectorNumber = 441
      ..currentPlanetID = 0;
    Player player = Player()..ships[relocatedShip.shipID] = relocatedShip;
    Ship staleServerShip = Ship()
      ..shipID = 1367
      ..currentSectorNumber = 441
      ..lastSectorNumber = 461
      ..currentPlanetID = 1421;

    expect(player.mergeShipsFromServer([staleServerShip], responseIsStale: true), isFalse);
    expect(identical(player.ships[1367], relocatedShip), isTrue);
    expect(relocatedShip.currentSectorNumber, 108);
    expect(relocatedShip.lastSectorNumber, 441);
    expect(relocatedShip.currentPlanetID, 0);
  });

  test('visited sector data uses the loaded port classification', () {
    Sector sector = Sector()
      ..galaxyID = 7
      ..sectorNumber = 988
      ..hasPort = true
      ..portClassification = ''
      ..port = (Port()
        ..portID = 12
        ..portType = 1
        ..portClassification = 'SBB');

    expect(sector.createVisitedSectorData(Player()).portClassification, 'SBB');
  });

  test('planet quantities use fixed comma grouping', () {
    expect(StringUtil.formatQuantity(999), '999');
    expect(StringUtil.formatQuantity(1000), '1,000');
    expect(StringUtil.formatQuantity(1234567), '1,234,567');
  });

  test('corporation members own captured corporate ships for transfers', () {
    Player player = Player()
      ..playerID = 42
      ..corporationID = 8;

    expect(player.ownsShip(Ship()..owningPlayerID = 42), isTrue);
    expect(player.ownsShip(Ship()..owningCorporationID = 8), isTrue);
    expect(
      player.ownsShip(Ship()
        ..owningPlayerID = 99
        ..owningCorporationID = 7),
      isFalse,
    );
    expect(player.ownsShip(Ship()), isFalse);
  });

  test('planet crew bonuses use player and corporation ownership', () {
    Player player = Player()
      ..playerID = 42
      ..corporationID = 8;
    Ship capturedShip = Ship()
      ..owningPlayerID = 999
      ..inventory.addAll([
        Inventory()
          ..itemKey = 'crewMedicalOfficer'
          ..count = 1,
        Inventory()
          ..itemKey = 'crewOperationsExpert'
          ..count = 1,
      ]);
    Planet corporatePlanet = Planet()..owningCorporationID = 8;

    expect(corporatePlanet.activateCrewBonuses(player, capturedShip), isTrue);
    expect(corporatePlanet.medicalBonus, isTrue);
    expect(corporatePlanet.productionBonus, isTrue);
    expect(corporatePlanet.activateCrewBonuses(player, capturedShip), isFalse);
  });

  test('unowned and unrelated planets do not activate crew bonuses', () {
    Player player = Player()
      ..playerID = 42
      ..corporationID = 8;
    Ship ship = Ship()
      ..inventory.add(Inventory()
        ..itemKey = 'crewOperationsExpert'
        ..count = 1);
    Planet unownedPlanet = Planet();
    Planet unrelatedPlanet = Planet()
      ..owningPlayerID = 99
      ..owningCorporationID = 7;

    expect(unownedPlanet.activateCrewBonuses(player, ship), isFalse);
    expect(unownedPlanet.productionBonus, isFalse);
    expect(unrelatedPlanet.activateCrewBonuses(player, ship), isFalse);
    expect(unrelatedPlanet.productionBonus, isFalse);
  });

  test('missing crew does not clear permanent planet bonuses', () {
    Player player = Player()..playerID = 42;
    Planet planet = Planet()
      ..owningPlayerID = 42
      ..medicalBonus = true
      ..productionBonus = true;

    expect(planet.activateCrewBonuses(player, Ship()), isFalse);
    expect(planet.medicalBonus, isTrue);
    expect(planet.productionBonus, isTrue);
  });

  test('manual movement warns for avoided sectors on every unaccepted attempt', () {
    MapNote avoided = MapNote()..badSector = true;

    expect(
      avoided.requiresManualEntryWarning(usingAutopilot: false, warningAccepted: false),
      isTrue,
    );
    expect(
      avoided.requiresManualEntryWarning(usingAutopilot: false, warningAccepted: true),
      isFalse,
    );
    expect(
      avoided.requiresManualEntryWarning(usingAutopilot: true, warningAccepted: false),
      isFalse,
    );
    expect(
      MapNote().requiresManualEntryWarning(usingAutopilot: false, warningAccepted: false),
      isFalse,
    );
  });

  test('landing warning applies only to hostile alien homeworlds', () {
    Planet alienHomeworld = Planet()
      ..isHomeworld = true
      ..alienClassKey = 'testaliens';
    AlienClass alienClass = AlienClass()
      ..alienClassKey = 'testaliens'
      ..alignment = 'good';
    Ship ship = Ship()..shipID = 7;
    Player hostilePlayer = Player()
      ..currentShipID = 7
      ..alignment = -100
      ..experience = 100
      ..ships[7] = ship;
    Player friendlyPlayer = Player()
      ..currentShipID = 7
      ..alignment = 1000
      ..experience = 100
      ..ships[7] = ship;

    expect(alienHomeworld.requiresAlienHomeworldLandingWarning(alienClass, hostilePlayer), isTrue);
    expect(alienHomeworld.requiresAlienHomeworldLandingWarning(alienClass, friendlyPlayer), isFalse);
    expect((Planet()..isHomeworld = true).requiresAlienHomeworldLandingWarning(alienClass, hostilePlayer), isFalse);
    expect(
      (Planet()..alienClassKey = 'testaliens').requiresAlienHomeworldLandingWarning(alienClass, hostilePlayer),
      isFalse,
    );
    expect(
      alienHomeworld.requiresAlienHomeworldLandingWarning(null, hostilePlayer),
      isFalse,
    );
  });

  test('Terra is identified as the known sector-one planet', () {
    Planet terra = Planet()
      ..sectorNumber = 1
      ..planetName = 'Terra';
    Planet wrongSector = Planet()
      ..sectorNumber = 2
      ..planetName = 'Terra';
    Planet wrongName = Planet()
      ..sectorNumber = 1
      ..planetName = 'Other';

    expect(terra.isTerra, isTrue);
    expect(wrongSector.isTerra, isFalse);
    expect(wrongName.isTerra, isFalse);
  });

  test('cleared PvE objectives remain hidden after a sector reload', () {
    SectorItem activeObjective = SectorItem()
      ..itemKey = 'itemPirateNest'
      ..itemData = '{"state":"active"}';
    SectorItem clearedObjective = SectorItem()
      ..itemKey = 'itemAlienOutpost'
      ..itemData = '{"state":"cleared"}';
    Sector sector = Sector()..sectorItems.addAll([activeObjective, clearedObjective]);

    expect(sector.pveObjectives, [activeObjective]);
  });

  test('whole port docking target follows docking eligibility', () {
    Ship ship = Ship();
    Port port = Port()..portType = Constants.PORT_TYPE_STANDARD;

    expect(canUseWholePortDockTarget(ship, port, 1, 1), isTrue);
    expect(canUseWholePortDockTarget(ship, port, 0, 1), isFalse);

    ship.disabled = true;
    expect(canUseWholePortDockTarget(ship, port, 1, 1), isFalse);
    ship.disabled = false;

    ship.cloaked = true;
    expect(canUseWholePortDockTarget(ship, port, 1, 1), isFalse);
    ship.cloaked = false;

    ship.beingTowedByShipID = 8;
    expect(canUseWholePortDockTarget(ship, port, 1, 1), isFalse);
    ship.beingTowedByShipID = 0;

    ship.currentPlanetID = 12;
    expect(canUseWholePortDockTarget(ship, port, 1, 1), isFalse);
    ship.currentPlanetID = 0;

    port.currentShipID = 99;
    expect(canUseWholePortDockTarget(ship, port, 1, 1), isFalse);
    port.portType = Constants.PORT_TYPE_STARDOCK;
    expect(canUseWholePortDockTarget(ship, port, 1, 1), isTrue);

    port.portBuildDaysRemaining = 1;
    expect(canUseWholePortDockTarget(ship, port, 1, 1), isFalse);
  });

  test('port goods capacity status identifies blocked trades before docking', () {
    expect(getPortGoodsCapacityStatus(0, 5000, false, true), 'EMPTY');
    expect(getPortGoodsCapacityStatus(5000, 5000, true, false), 'FULL');
    expect(getPortGoodsCapacityStatus(6000, 5000, true, false), 'FULL');
    expect(getPortGoodsCapacityStatus(4999, 5000, true, false), isEmpty);
    expect(getPortGoodsCapacityStatus(0, 0, true, false), isEmpty);
  });

  test('port trade previews retain server-calculated quantities and totals', () {
    Port port = Port.fromJson({
      'fuelPreviewQuantity': 250,
      'fuelPreviewTotal': 6125,
      'organicsPreviewQuantity': 125,
      'organicsPreviewTotal': 11375,
      'equipmentPreviewQuantity': 80,
      'equipmentPreviewTotal': 4160,
    });

    expect(port.fuelPreviewQuantity, 250);
    expect(port.fuelPreviewTotal, 6125);
    expect(port.organicsPreviewQuantity, 125);
    expect(port.organicsPreviewTotal, 11375);
    expect(port.equipmentPreviewQuantity, 80);
    expect(port.equipmentPreviewTotal, 4160);
  });

  testWidgets('whole port docking target leaves foreground controls clickable', (tester) async {
    int dockCount = 0;
    int childCount = 0;

    await tester.pumpWidget(
      MaterialApp(
        home: Center(
          child: SizedBox(
            width: 300,
            height: 180,
            child: Stack(
              children: [
                Positioned.fill(
                  child: WholePortDockTarget(onDock: () => dockCount++),
                ),
                Positioned.fill(
                  child: Align(
                    alignment: Alignment.bottomRight,
                    child: SizedBox(
                      width: 100,
                      height: 50,
                      child: GestureDetector(
                        behavior: HitTestBehavior.opaque,
                        onTap: () => childCount++,
                      ),
                    ),
                  ),
                ),
              ],
            ),
          ),
        ),
      ),
    );

    Rect viewport = tester.getRect(find.byType(WholePortDockTarget));
    await tester.tapAt(viewport.topLeft + const Offset(5, 5));
    await tester.tapAt(viewport.center);
    await tester.tapAt(viewport.bottomRight - const Offset(25, 25));

    expect(dockCount, 2);
    expect(childCount, 1);
  });

  testWidgets('trade agreement production labels stay consistent for large values', (tester) async {
    await tester.pumpWidget(
      const MaterialApp(
        home: Row(
          children: [
            SizedBox(width: 110, child: TradeAgreementProductionLabel(production: 1227)),
            SizedBox(width: 110, child: TradeAgreementProductionLabel(production: 50476)),
            SizedBox(width: 110, child: TradeAgreementProductionLabel(production: 123456789)),
          ],
        ),
      ),
    );

    expect(find.text('PRODUCTION:'), findsNWidgets(3));
    expect(find.text('1,227'), findsOneWidget);
    expect(find.text('50,476'), findsOneWidget);
    expect(find.text('123,456,789'), findsOneWidget);
    expect(tester.takeException(), isNull);
  });
}
