import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/utils/string_util.dart';

class Email extends Entity {
  int emailID = 0;
  int galaxyID = 0;
  int currentInboxID = 0; // when an email is sent, there are 2 copies, one in the sending player's inbox, and one in the receiving player's inbox
  String folder = 'inbox';
  int fromPlayerID = 0;
  int toPlayerID = 0;
  int toCorporationID = 0;
  String subject = '';
  String text = '';
  bool opened = false;
  DateTime sendDate = DateTime(2000, 1, 1);
  DateTime openedDate = DateTime(2000, 1, 1);

  // pulled back from some queries
  String fromPlayerName = '';
  String toPlayerName = '';
  String toCorporationName = '';

  bool get isValid => emailID > 0;

  String get replySubject {
    String baseSubject = subject.replaceFirst(
      RegExp(r'^(?:\s*re:\s*)+', caseSensitive: false),
      '',
    );

    return 'RE: $baseSubject';
  }

  static Email fromJson(Map<String, dynamic> map) {
    Email email = Email();

    email.emailID = JsonUtil.getIntValue('emailID', map);
    email.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    email.currentInboxID = JsonUtil.getIntValue('currentInboxID', map);
    email.folder = JsonUtil.getStringValue('folder', map);
    email.fromPlayerID = JsonUtil.getIntValue('fromPlayerID', map);
    email.toPlayerID = JsonUtil.getIntValue('toPlayerID', map);
    email.toCorporationID = JsonUtil.getIntValue('toCorporationID', map);
    email.subject = JsonUtil.getStringValue('subject', map);
    email.text = JsonUtil.getStringValue('text', map);

    email.opened = JsonUtil.getBoolValue('opened', map);
    email.sendDate = JsonUtil.getDateTimeValue('sendDate', map);
    email.openedDate = JsonUtil.getDateTimeValue('openedDate', map);

    email.fromPlayerName = JsonUtil.getStringValue('fromPlayerName', map);
    email.toPlayerName = JsonUtil.getStringValue('toPlayerName', map);
    email.toCorporationName = JsonUtil.getStringValue('toCorporationName', map);

    return email;
  }
}
