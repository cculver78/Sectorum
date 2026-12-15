import 'package:sectorum/utils/json_util.dart';

class Entity {
  DateTime createdDate = DateTime.now();
  DateTime updatedDate = DateTime.now();
  bool active = false;

  int consistencyCheck = 0;

  static void populateFromJson(Entity entity, Map<String, dynamic> map) {
    //entity.createdDate = JsonUtil.getIntValue('createdDate', map);
    entity.active = JsonUtil.getBoolValue('active', map);
    entity.consistencyCheck = JsonUtil.getIntValue('consistencyCheck', map);
  }
}
