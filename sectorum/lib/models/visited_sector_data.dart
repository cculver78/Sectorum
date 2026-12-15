import 'dart:math';

class VisitedSectorData {
  int galaxyID = 0;
  int playerID = 0;
  int sectorNumber = 0;
  Point sectorCoord = new Point(-1, -1);
  String portTypeAndDisposition = '';
  String portClassification = '';
  String planets = '';
  bool dangerInSector = false;
  int territoryID = 0;
  int wormhole = 0;
  List<int> warps = [];

  // calculated data
  int portType = 0;
  int portDisposition = 0;

  VisitedSectorData(this.galaxyID, this.playerID) {}

  String toString() {
    String vsd = 'S' +
        sectorNumber.toString() +
        '.' +
        (sectorCoord.x as int).toString() +
        ':' +
        (sectorCoord.y as int).toString() +
        '.' +
        portTypeAndDisposition.toString() +
        '.' +
        portClassification +
        '.' +
        (planets.isNotEmpty ? planets.toString() : '_') +
        '.' +
        (dangerInSector ? '1' : '0') +
        '.' +
        territoryID.toString() +
        '.' +
        wormhole.toString();

    if (warps.isNotEmpty) {
      vsd += ".";

      for (int i = 0; i < warps.length; i++) {
        int w = warps[i];

        if (i > 0) {
          vsd += '_';
        }

        vsd += w.toString();
      }
    } else {
      vsd += '._';
    }

    return vsd;
  }

  void importString(String vsd) {
    if (vsd.isNotEmpty) {
      List<String> arr = vsd.split('.');

      int x = 0;

      sectorNumber = int.parse(arr[x++].substring(1));
      String scoordStr = arr[x++];
      List<String> scoordStrArr = scoordStr.split(':');
      sectorCoord = Point(int.parse(scoordStrArr[0]), int.parse(scoordStrArr[1]));
      portTypeAndDisposition = arr[x++];
      portClassification = arr[x++];
      String pstr = arr[x++];
      planets = pstr != '_' ? pstr : '';
      dangerInSector = arr[x++] == '1';
      territoryID = int.parse(arr[x++]);
      wormhole = int.parse(arr[x++]);

      String warpsStr = arr[x++];
      if (warpsStr != "_") {
        List<String> warpsStrArr = warpsStr.split('_');

        for (String str in warpsStrArr) {
          warps.add(int.parse(str));
        }
      }

      // calculated values
      if (portTypeAndDisposition.length > 1) {
        portType = int.parse(portTypeAndDisposition.substring(0, portTypeAndDisposition.length - 1));
        portDisposition = int.parse(portTypeAndDisposition[portTypeAndDisposition.length - 1]);
      }
    }
  }
}
