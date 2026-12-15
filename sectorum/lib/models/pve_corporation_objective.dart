class PveCorporationContribution {
  int contributionID;
  int objectiveID;
  int playerID;
  int contributionAmount;
  String contributedSectors;
  bool rewardClaimed;
  String playerName;

  PveCorporationContribution({
    this.contributionID = 0,
    this.objectiveID = 0,
    this.playerID = 0,
    this.contributionAmount = 0,
    this.contributedSectors = "",
    this.rewardClaimed = false,
    this.playerName = "",
  });

  factory PveCorporationContribution.fromJson(Map<String, dynamic> json) {
    return PveCorporationContribution(
      contributionID: json['contributionID'] ?? 0,
      objectiveID: json['objectiveID'] ?? 0,
      playerID: json['playerID'] ?? 0,
      contributionAmount: json['contributionAmount'] ?? 0,
      contributedSectors: json['contributedSectors'] ?? "",
      rewardClaimed: json['rewardClaimed'] ?? false,
      playerName: json['playerName'] ?? "",
    );
  }
}

class PveCorporationObjective {
  int objectiveID;
  int galaxyID;
  int corporationID;
  String objectiveTitle;
  String objectiveDescription;
  String objectiveType;
  int targetID;
  int requiredAmount;
  int currentAmount;
  int rewardCredits;
  int rewardXP;
  String state;
  DateTime? generatedDate;
  DateTime? expiryDate;
  List<PveCorporationContribution> contributions;

  PveCorporationObjective({
    this.objectiveID = 0,
    this.galaxyID = 0,
    this.corporationID = 0,
    this.objectiveTitle = "",
    this.objectiveDescription = "",
    this.objectiveType = "",
    this.targetID = 0,
    this.requiredAmount = 0,
    this.currentAmount = 0,
    this.rewardCredits = 0,
    this.rewardXP = 0,
    this.state = "",
    this.generatedDate,
    this.expiryDate,
    this.contributions = const [],
  });

  factory PveCorporationObjective.fromJson(Map<String, dynamic> json) {
    var contributionsList = json['contributions'] as List? ?? [];
    List<PveCorporationContribution> contribs = contributionsList.map((i) => PveCorporationContribution.fromJson(i)).toList();

    return PveCorporationObjective(
      objectiveID: json['objectiveID'] ?? 0,
      galaxyID: json['galaxyID'] ?? 0,
      corporationID: json['corporationID'] ?? 0,
      objectiveTitle: json['objectiveTitle'] ?? "",
      objectiveDescription: json['objectiveDescription'] ?? "",
      objectiveType: json['objectiveType'] ?? "",
      targetID: json['targetID'] ?? 0,
      requiredAmount: json['requiredAmount'] ?? 0,
      currentAmount: json['currentAmount'] ?? 0,
      rewardCredits: json['rewardCredits'] ?? 0,
      rewardXP: json['rewardXP'] ?? 0,
      state: json['state'] ?? "",
      generatedDate: json['generatedDate'] != null ? DateTime.tryParse(json['generatedDate']) : null,
      expiryDate: json['expiryDate'] != null ? DateTime.tryParse(json['expiryDate']) : null,
      contributions: contribs,
    );
  }
}
