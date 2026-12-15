import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';

class TavernWallMessage extends Entity {
  int tavernWallMessageID = 0;
  int galaxyID = 0;
  int tavernPortID = 0;
  int tavernSource = 0;
  int postingPlayerID = 0;
  String message = '';
  DateTime datePosted = DateTime(2000, 1, 1);
  String postedByPlayerName = "";

  static TavernWallMessage fromJson(Map<String, dynamic> map) {
    TavernWallMessage message = TavernWallMessage();

    message.tavernWallMessageID = JsonUtil.getIntValue('tavernWallMessageID', map);
    message.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    message.tavernPortID = JsonUtil.getIntValue('tavernPortID', map);
    message.tavernSource = JsonUtil.getIntValue('tavernSource', map);
    message.postingPlayerID = JsonUtil.getIntValue('postingPlayerID', map);
    message.message = JsonUtil.getStringValue('message', map);
    message.datePosted = JsonUtil.getDateTimeValue('datePosted', map);
    message.postedByPlayerName = JsonUtil.getStringValue('postedByPlayerName', map);

    return message;
  }
}
