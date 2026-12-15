class PveContractObjective {
  int objectiveID;
  int contractID;
  String objectiveType;
  int targetID;
  String targetName;
  int targetSectorNumber;
  int requiredAmount;
  int currentAmount;

  PveContractObjective({
    this.objectiveID = 0,
    this.contractID = 0,
    this.objectiveType = "",
    this.targetID = 0,
    this.targetName = "",
    this.targetSectorNumber = 0,
    this.requiredAmount = 0,
    this.currentAmount = 0,
  });

  factory PveContractObjective.fromJson(Map<String, dynamic> json) {
    return PveContractObjective(
      objectiveID: json['objectiveID'] ?? 0,
      contractID: json['contractID'] ?? 0,
      objectiveType: json['objectiveType'] ?? "",
      targetID: json['targetID'] ?? 0,
      targetName: json['targetName'] ?? "",
      targetSectorNumber: json['targetSectorNumber'] ?? 0,
      requiredAmount: json['requiredAmount'] ?? 0,
      currentAmount: json['currentAmount'] ?? 0,
    );
  }
}

class PveContract {
  int contractID;
  int galaxyID;
  int portID;
  String issuingPortName;
  int issuingSectorNumber;
  int? playerID;
  String contractTitle;
  String contractDescription;
  int rewardCredits;
  int rewardXP;
  String state;
  DateTime? generatedDate;
  DateTime? acceptedDate;
  DateTime? expiryDate;
  List<PveContractObjective> objectives;

  PveContract({
    this.contractID = 0,
    this.galaxyID = 0,
    this.portID = 0,
    this.issuingPortName = "",
    this.issuingSectorNumber = 0,
    this.playerID,
    this.contractTitle = "",
    this.contractDescription = "",
    this.rewardCredits = 0,
    this.rewardXP = 0,
    this.state = "",
    this.generatedDate,
    this.acceptedDate,
    this.expiryDate,
    this.objectives = const [],
  });

  factory PveContract.fromJson(Map<String, dynamic> json) {
    var objectivesList = json['objectives'] as List? ?? [];
    List<PveContractObjective> objs = objectivesList.map((i) => PveContractObjective.fromJson(i)).toList();

    return PveContract(
      contractID: json['contractID'] ?? 0,
      galaxyID: json['galaxyID'] ?? 0,
      portID: json['portID'] ?? 0,
      issuingPortName: json['issuingPortName'] ?? "",
      issuingSectorNumber: json['issuingSectorNumber'] ?? 0,
      playerID: json['playerID'],
      contractTitle: json['contractTitle'] ?? "",
      contractDescription: json['contractDescription'] ?? "",
      rewardCredits: json['rewardCredits'] ?? 0,
      rewardXP: json['rewardXP'] ?? 0,
      state: json['state'] ?? "",
      generatedDate: json['generatedDate'] != null ? DateTime.tryParse(json['generatedDate']) : null,
      acceptedDate: json['acceptedDate'] != null ? DateTime.tryParse(json['acceptedDate']) : null,
      expiryDate: json['expiryDate'] != null ? DateTime.tryParse(json['expiryDate']) : null,
      objectives: objs,
    );
  }
}
