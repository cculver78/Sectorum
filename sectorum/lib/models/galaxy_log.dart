import 'package:sectorum/utils/json_util.dart';

class GalaxyLog {
  int galaxyLogID = 0;
  int galaxyID = 0;
  int playerID = 0;
  DateTime logDate = DateTime(2000, 1, 1);
  bool systemMessage = false; // system message would be things like error messages; otherwise they are messages that users can see
  bool personalMessage = false;
  bool showAtLogin = false;
  bool messageViewed = false;
  String message = '';
  String galaxyName = '';

  static GalaxyLog fromJson(Map<String, dynamic> map) {
    GalaxyLog glog = GalaxyLog();

    glog.galaxyLogID = JsonUtil.getIntValue('galaxyLogID', map);
    glog.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    glog.playerID = JsonUtil.getIntValue('playerID', map);
    glog.logDate = JsonUtil.getDateTimeValue('logDate', map);
    glog.systemMessage = JsonUtil.getBoolValue('systemMessage', map);
    glog.personalMessage = JsonUtil.getBoolValue('personalMessage', map);
    glog.showAtLogin = JsonUtil.getBoolValue('showAtLogin', map);
    glog.messageViewed = JsonUtil.getBoolValue('messageViewed', map);
    glog.message = JsonUtil.getStringValue('message', map);
    glog.galaxyName = JsonUtil.getStringValue('galaxyName', map);

    return glog;
  }
}
