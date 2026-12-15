import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';

class Warp extends Entity {
  int warpID = 0;
  int galaxyID = 0;
  int sectorNumberFrom = 0;
  int sectorNumberTo = 0;
  int warpType = 0;

  int getOtherSectorNumber(int currentSn) {
    return sectorNumberFrom == currentSn ? sectorNumberTo : sectorNumberFrom;
  }

  static Warp fromJson(Map<String, dynamic> map) {
    Warp warp = Warp();

    warp.warpID = JsonUtil.getIntValue('warpID', map);
    warp.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    warp.sectorNumberFrom = JsonUtil.getIntValue('sectorNumberFrom', map);
    warp.sectorNumberTo = JsonUtil.getIntValue('sectorNumberTo', map);
    warp.warpType = JsonUtil.getIntValue('warpType', map);

    return warp;
  }
}
