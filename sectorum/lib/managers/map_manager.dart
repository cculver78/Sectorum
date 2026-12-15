import 'package:dijkstra/dijkstra.dart';
import 'package:sectorum/models/map_note.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/visited_sector_data.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';

/// Manages map state, visited sector data, and pathfinding.
class MapManager {
  final SectorumGame game;

  MapManager(this.game);

  // Map display state delegated to game
  double get mapZoomFactor => game.mapZoomFactor;
  set mapZoomFactor(double val) => game.mapZoomFactor = val;

  double get mapOffsetX => game.mapOffsetX;
  set mapOffsetX(double val) => game.mapOffsetX = val;

  double get mapOffsetY => game.mapOffsetY;
  set mapOffsetY(double val) => game.mapOffsetY = val;

  String get mapMode => game.mapMode;
  set mapMode(String val) => game.mapMode = val;

  bool get mapShowingQuests => game.mapShowingQuests;
  set mapShowingQuests(bool val) => game.mapShowingQuests = val;

  // Visited sector data delegated to game
  Map<int, VisitedSectorData> get visitedSectorData => game.visitedSectorData;
  set visitedSectorData(Map<int, VisitedSectorData> val) => game.visitedSectorData = val;

  Map<int, MapNote>? get mapNotes => game.mapNotes;
  set mapNotes(Map<int, MapNote>? val) => game.mapNotes = val;

  // Map function callback delegated to game
  Function? get centerMapOnShipFn => game.centerMapOnShipFn;
  set centerMapOnShipFn(Function? val) => game.centerMapOnShipFn = val;

  /// Updates visited sector data from a sector.
  void doSectorVisitedDataUpdate(Sector sector) {
    VisitedSectorData vsd = sector.createVisitedSectorData(SectorumApp.instance.game.player);
    addOrReplaceVisitedSectorData(sector.sectorNumber, vsd);
  }

  /// Gets visited sector data for a specific sector.
  VisitedSectorData? getVisitedSectorDataForSector(int sectorNumber) {
    if (visitedSectorData.containsKey(sectorNumber)) {
      return visitedSectorData[sectorNumber]!;
    } else {
      return null;
    }
  }

  /// Adds or replaces visited sector data.
  void addOrReplaceVisitedSectorData(int sectorNumber, VisitedSectorData vsd) {
    SectorumApp.instance.game.map.visitedSectorData[sectorNumber] = vsd;
  }

  /// Gets a map graph for pathfinding.
  Map<dynamic, dynamic> getVisitedSectorMapGraph() {
    Map<dynamic, dynamic> vsdMapGraph = {};

    for (VisitedSectorData vsd in visitedSectorData.values) {
      Map<dynamic, dynamic> vsdMap = {};
      vsdMapGraph[vsd.sectorNumber] = vsdMap;

      for (int warp in vsd.warps) {
        vsdMap[warp] = 1;
      }
    }

    return vsdMapGraph;
  }

  /// Gets the length of the shortest path between two sectors.
  int getShortestPathLengthBetweenSectors(int startSector, int endSector, bool ignoreShipConstraints, bool ignoreMapNotes, [Map<dynamic, dynamic>? mapGraph]) {
    List<int> path = getShortestPathBetweenSectors(startSector, endSector, ignoreShipConstraints, ignoreMapNotes, mapGraph);
    return path.length;
  }

  /// Gets the shortest path between two sectors.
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
        Map<dynamic, dynamic> vsdMap = {};
        vsdMapGraph[vsd.sectorNumber] = vsdMap;

        for (int warp in vsd.warps) {
          if (warp == vsd.wormhole && !ignoreShipConstraints) {
            if (!game.player.currentShip.hasQuantumTunneler) {
              continue;
            }
          }

          if (mapNotes != null && mapNotes!.containsKey(warp)) {
            MapNote mapNote = mapNotes![warp]!;

            if (mapNote.goodSector && !game.autopilot.autopilotUsingGreen) {
              continue;
            }

            if (mapNote.warningSector && !game.autopilot.autopilotUsingYellow) {
              continue;
            }

            if (mapNote.badSector && !game.autopilot.autopilotUsingRed) {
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

  /// Gets the stardock sector number.
  int get stardockSectorNumber => game.stardockSectorNumber;

  int getStardockSectorNumber() => game.getStardockSectorNumber();
}
