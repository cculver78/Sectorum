import 'package:sectorum/sectorum_game.dart';

/// Manages autopilot and trade route state/logic.
class AutopilotManager {
  final SectorumGame game;

  AutopilotManager(this.game);

  // Autopilot state
  int autopilotStartSector = 0;
  int autopilotEndSector = 0;
  List<int> autopilotPath = [];
  bool autopilotUsingGreen = true;
  bool autopilotUsingYellow = true;
  bool autopilotUsingRed = false;
  bool autopilotEngaged = false;

  // Trade route state
  List<int> newTradeRouteEligibleStartSectors = [];
  int tradeRouteActiveShipID = 0;
  int tradeRouteID = 0;
  int tradeRouteStartSector = 0;
  int tradeRouteEndSector = 0;
  List<int> tradeRoutePath = [];

  // Colony route state
  List<int> newColonyRouteEligibleStartSectors = [];
  int colonyRouteActiveShipID = 0;
  int colonyRouteStartSector = 0;
  int colonyRouteEndSector = 0;
  List<int> colonyRoutePath = [];

  /// Clears autopilot state.
  void clearAutopilot([bool changeMapModeToStandard = true]) {
    if (changeMapModeToStandard) {
      game.map.mapMode = 'standard';
    }
    autopilotStartSector = 0;
    autopilotEndSector = 0;
    autopilotPath = [];
    autopilotUsingGreen = true;
    autopilotUsingYellow = true;
    autopilotUsingRed = false;
    autopilotEngaged = false;
  }

  /// Resets trade route arguments.
  void resetTradeRouteArgs([bool changeMapModeToStandard = true]) {
    if (changeMapModeToStandard) {
      game.map.mapMode = 'standard';
    }
    tradeRouteActiveShipID = 0;
    newTradeRouteEligibleStartSectors = [];
    tradeRouteID = 0;
    tradeRouteStartSector = 0;
    tradeRouteEndSector = 0;
    tradeRoutePath = [];
  }

  /// Resets colony route arguments.
  void resetColonyRouteArgs([bool changeMapModeToStandard = true]) {
    if (changeMapModeToStandard) {
      game.map.mapMode = 'standard';
    }
    colonyRouteActiveShipID = 0;
    newColonyRouteEligibleStartSectors = [];
    colonyRouteStartSector = 0;
    colonyRouteEndSector = 0;
    colonyRoutePath = [];
  }

  /// Validates if the current autopilot path is valid.
  bool isAutopilotPathValid() {
    if (autopilotPath.isNotEmpty) {
      if (autopilotPath.length >= 2) {
        if (autopilotPath.first == autopilotStartSector && autopilotPath.last == autopilotEndSector && autopilotStartSector != autopilotEndSector) {
          List<int> visitedPaths = [];
          visitedPaths.add(autopilotStartSector);

          for (int i = 0; i < autopilotPath.length - 1; i++) {
            var vsdFrom = game.map.getVisitedSectorDataForSector(autopilotPath[i]);
            var vsdTo = game.map.getVisitedSectorDataForSector(autopilotPath[i + 1]);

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

  /// Engages autopilot to move along the set path.
  Future engageAutopilot(String apMode, Function(String)? callbackFn) async {
    if (autopilotPath.isNotEmpty) {
      int nextPathToMove = 0;
      int idx = autopilotPath.indexOf(game.currentSectorNumber);

      if (autopilotPath.length > (idx + 1)) {
        nextPathToMove = autopilotPath[idx + 1];
      }

      if (nextPathToMove > 0) {
        autopilotEngaged = true;

        List<int> apPath = autopilotPath.getRange(autopilotPath.indexOf(nextPathToMove), autopilotPath.length).toList();

        game.moveShip(game.currentSectorNumber, nextPathToMove, false, true, callbackFn, preferredPath: apPath, apMode: apMode);
      } else {
        clearAutopilot();

        if (callbackFn != null) {
          callbackFn('MOVECOMPLETE');
        }
      }
    }
  }
}
