import 'package:sectorum/utils/json_util.dart';

class Message {
  int galaxyID = 0;
  String messageID = '';
  int messageType = 0;
  int fromPlayerID = 0;
  int toPlayerID = 0;
  List<int> toPlayerIDs = [];

  String key = "";
  String text = "";
  String data = "";
  dynamic obj;

  int sectorNumber = 0;
  int fromSectorNumber = 0;
  int toSectorNumber = 0;
  int playerID = 0;
  int shipID = 0;
  int fromShipID = 0;
  int toShipID = 0;
  int quantity = 0;
  int price = 0;
  int portID = 0;
  int planetID = 0;
  int corporationID = 0;

  String shipName = '';
  String playerName = '';
  String corporationName = '';

  static Message fromJson(Map<String, dynamic> map) {
    Message msg = Message();

    msg.messageID = JsonUtil.getStringValue('messageID', map);
    msg.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    msg.messageType = JsonUtil.getIntValue('messageType', map);
    msg.fromPlayerID = JsonUtil.getIntValue('fromPlayerID', map);
    msg.toPlayerID = JsonUtil.getIntValue('toPlayerID', map);
    msg.corporationID = JsonUtil.getIntValue('corporationID', map);

    if (map.containsKey('toPlayerIDs')) {
      dynamic list = map['toPlayerIDs'];

      for (int topid in list) {
        msg.toPlayerIDs.add(topid);
      }
    }

    msg.key = JsonUtil.getStringValue('key', map);
    msg.text = JsonUtil.getStringValue('text', map);
    msg.data = JsonUtil.getStringValue('data', map);

    msg.sectorNumber = JsonUtil.getIntValue('sectorNumber', map);
    msg.fromSectorNumber = JsonUtil.getIntValue('fromSectorNumber', map);
    msg.toSectorNumber = JsonUtil.getIntValue('toSectorNumber', map);
    msg.playerID = JsonUtil.getIntValue('playerID', map);
    msg.shipID = JsonUtil.getIntValue('shipID', map);
    msg.fromShipID = JsonUtil.getIntValue('fromShipID', map);
    msg.toShipID = JsonUtil.getIntValue('toShipID', map);
    msg.quantity = JsonUtil.getIntValue('quantity', map);
    msg.price = JsonUtil.getIntValue('price', map);
    msg.portID = JsonUtil.getIntValue('portID', map);
    msg.planetID = JsonUtil.getIntValue('planetID', map);
    msg.shipName = JsonUtil.getStringValue('shipName', map);
    msg.playerName = JsonUtil.getStringValue('playerName', map);
    msg.corporationName = JsonUtil.getStringValue('corporationName', map);

    msg.obj = map['obj'];

    return msg;
  }
}
