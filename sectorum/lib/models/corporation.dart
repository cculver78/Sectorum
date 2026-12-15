import 'package:sectorum/models/entity.dart';
import 'package:sectorum/utils/json_util.dart';

class CorporationListingMember {
  int playerID = 0;
  String playerName = '';
  String role = '';

  bool get isCeo => role == 'CEO';

  static CorporationListingMember fromJson(Map<String, dynamic> map) {
    CorporationListingMember member = CorporationListingMember();
    member.playerID = JsonUtil.getIntValue('playerID', map);
    member.playerName = JsonUtil.getStringValue('playerName', map);
    member.role = JsonUtil.getStringValue('role', map);
    return member;
  }
}

class CorporationListing {
  int corporationID = 0;
  String corporationName = '';
  int ceoPlayerID = 0;
  String ceoName = '';
  bool hasCustomLogo = false;
  int customLogoRevision = 0;
  List<CorporationListingMember> members = [];

  static CorporationListing fromJson(Map<String, dynamic> map) {
    CorporationListing listing = CorporationListing();
    listing.corporationID = JsonUtil.getIntValue('corporationID', map);
    listing.corporationName = JsonUtil.getStringValue('corporationName', map);
    listing.ceoPlayerID = JsonUtil.getIntValue('ceoPlayerID', map);
    listing.ceoName = JsonUtil.getStringValue('ceoName', map);
    listing.hasCustomLogo = JsonUtil.getBoolValue('hasCustomLogo', map);
    listing.customLogoRevision = JsonUtil.getIntValue('customLogoRevision', map);
    listing.members = (map['members'] as List<dynamic>? ?? [])
        .map((member) => CorporationListingMember.fromJson(member as Map<String, dynamic>))
        .toList();
    return listing;
  }
}

class Corporation extends Entity {
  int corporationID = 0;
  int galaxyID = 0;
  int owningPlayerID = 0;
  int? customLogoUserID;
  DateTime? customLogoAppliedDate;
  bool hasCustomLogo = false;
  int customLogoRevision = 0;
  String corporationName = '';
  String invites = '';
  String owningPlayerName = '';

  bool get isValid => corporationID > 0;

  static Corporation fromJson(Map<String, dynamic> map) {
    Corporation c = Corporation();

    c.corporationID = JsonUtil.getIntValue('corporationID', map);
    c.galaxyID = JsonUtil.getIntValue('galaxyID', map);
    c.owningPlayerID = JsonUtil.getIntValue('owningPlayerID', map);
    c.corporationName = JsonUtil.getStringValue('corporationName', map);
    c.invites = JsonUtil.getStringValue('invites', map);
    c.owningPlayerName = JsonUtil.getStringValue('owningPlayerName', map);
    c.customLogoUserID = map['customLogoUserID'];
    c.customLogoAppliedDate = map['customLogoAppliedDate'] != null ? DateTime.tryParse(map['customLogoAppliedDate']) : null;
    c.hasCustomLogo = map['hasCustomLogo'] == true;
    c.customLogoRevision = JsonUtil.getIntValue('customLogoRevision', map);

    return c;
  }

  void removeInvite(String playerName) {
    if (invites.isNotEmpty) {
      List<String> names = invites.split(',');

      invites = "";

      for (String nm in names) {
        if (nm.trim().isNotEmpty && nm.trim().toLowerCase() != playerName.trim().toLowerCase()) {
          if (invites.isNotEmpty) {
            invites += ",";
          }

          invites += nm;
        }
      }
    }
  }

  List<String> getInviteNames() {
    List<String> names = [];

    List<String> arr = invites.split(',');

    for (String nm in arr) {
      if (nm.trim().isNotEmpty) {
        names.add(nm);
      }
    }

    return names;
  }
}
