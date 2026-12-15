import 'dart:convert';

import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';

class SectorumUser extends Entity {
  int userID = 0;
  String loginID = '';
  String password = '';
  bool isAdmin = false;
  bool isSuperAdmin = false;
  String securityQuestion = '';
  String securityAnswer = '';
  String seed = '';
  String userLogonMessage = '';
  bool premiumMember = false;
  DateTime premiumMemberStartDate = DateTime(2000, 1, 1);
  DateTime premiumMemberEndDate = DateTime(2000, 1, 1);
  bool adBlockEnabled = false;
  DateTime adBlockStartDate = DateTime(2000, 1, 1);
  DateTime adBlockEndDate = DateTime(2000, 1, 1);
  String email = '';
  bool emailVerified = false;

  // these are temp values filled in every time the record loads
  String sessionGUID = "";
  DateTime lastLoginDate = DateTime.fromMillisecondsSinceEpoch(0);
  String lastLoginIP = '';
  List<int> galaxies = [];

  bool get isValid => userID > 0 && loginID.isNotEmpty;

  static SectorumUser fromJsonString(String json) {
    SectorumUser user = SectorumUser();

    Map<String, dynamic> map = jsonDecode(json);

    user.userID = JsonUtil.getIntValue('userID', map);
    user.loginID = JsonUtil.getStringValue('loginID', map);
    user.password = '';
    user.isAdmin = JsonUtil.getBoolValue('isAdmin', map);
    user.isSuperAdmin = false;
    // JsonUtil.getBoolValue('isSuperAdmin', map);
    user.sessionGUID = JsonUtil.getStringValue('sessionGUID', map);
    user.lastLoginDate = JsonUtil.getDateTimeValue('lastLoginDate', map);
    user.lastLoginIP = JsonUtil.getStringValue('lastLoginIP', map);
    user.securityQuestion = JsonUtil.getStringValue('securityQuestion', map);
    user.securityAnswer = '';
    user.seed = JsonUtil.getStringValue('seed', map);
    user.userLogonMessage = JsonUtil.getStringValue('userLogonMessage', map);
    user.premiumMember = JsonUtil.getBoolValue('premiumMember', map);
    user.premiumMemberStartDate = JsonUtil.getDateTimeValue('premiumMemberStartDate', map);
    user.premiumMemberEndDate = JsonUtil.getDateTimeValue('premiumMemberEndDate', map);
    user.adBlockEnabled = JsonUtil.getBoolValue('adBlockEnabled', map);
    user.adBlockStartDate = JsonUtil.getDateTimeValue('adBlockStartDate', map);
    user.adBlockEndDate = JsonUtil.getDateTimeValue('adBlockEndDate', map);
    user.email = JsonUtil.getStringValue('email', map);
    user.emailVerified = JsonUtil.getBoolValue('emailVerified', map);

    for (var d in map['galaxies']) {
      user.galaxies.add(d);
    }

    return user;
  }
}
