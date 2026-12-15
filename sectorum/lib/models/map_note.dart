import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';

class MapNote extends Entity {
  int mapNoteID = 0;
  int galaxyID = 0;
  int playerID = 0;
  int sectorNumber = 0;
  bool goodSector = false;
  bool badSector = false;
  bool warningSector = false;
  String notes = "";

  bool requiresManualEntryWarning({required bool usingAutopilot, required bool warningAccepted}) {
    return badSector && !usingAutopilot && !warningAccepted;
  }

  static MapNote fromJson(Map<String, dynamic> map) {
    MapNote mapNote = MapNote();

    mapNote.mapNoteID = JsonUtil.getIntValue('mapNoteID', map);
    mapNote.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    mapNote.playerID = JsonUtil.getIntValue('playerID', map);
    mapNote.sectorNumber = JsonUtil.getIntValue('sectorNumber', map);
    mapNote.goodSector = JsonUtil.getBoolValue('goodSector', map);
    mapNote.badSector = JsonUtil.getBoolValue('badSector', map);
    mapNote.warningSector = JsonUtil.getBoolValue('warningSector', map);
    mapNote.notes = JsonUtil.getStringValue('notes', map);

    return mapNote;
  }
}
