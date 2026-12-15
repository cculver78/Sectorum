import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/utils/string_util.dart';

class ChatMessage {
  int msgID = 0;
  int fromPlayerID = 0;
  int toPlayerID = 0; // -1 means ALL
  String fromPlayerName = '';
  String toPlayerName = '';
  String text = '';
  String createDateString = '';
  DateTime createDate = DateTime.now();

  static ChatMessage fromJSON(Map<String, dynamic> map) {
    ChatMessage msg = ChatMessage();

    msg.msgID = JsonUtil.getIntValue('msgID', map);
    msg.fromPlayerID = JsonUtil.getIntValue('fromPlayerID', map);
    msg.toPlayerID = JsonUtil.getIntValue('toPlayerID', map); // -1 means ALL
    msg.fromPlayerName = JsonUtil.getStringValue('fromPlayerName', map);
    msg.toPlayerName = JsonUtil.getStringValue('toPlayerName', map);
    msg.text = JsonUtil.getStringValue('text', map);
    msg.createDateString = JsonUtil.getStringValue('createDateString', map);

    return msg;
  }
}
