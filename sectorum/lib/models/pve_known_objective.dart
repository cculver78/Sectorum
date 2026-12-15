class PveKnownObjective {
  final int sectorItemID;
  final int sectorNumber;
  final String itemKey;
  final String owningPlayerName;
  final String state;
  final int currentHealth;
  final int maximumHealth;
  final bool isVisited;
  final bool isContractTarget;
  final DateTime? respawnEligibleDate;

  PveKnownObjective({
    required this.sectorItemID,
    required this.sectorNumber,
    required this.itemKey,
    required this.owningPlayerName,
    required this.state,
    required this.currentHealth,
    required this.maximumHealth,
    required this.isVisited,
    required this.isContractTarget,
    this.respawnEligibleDate,
  });

  factory PveKnownObjective.fromJson(Map<String, dynamic> json) {
    return PveKnownObjective(
      sectorItemID: json['sectorItemID'] ?? 0,
      sectorNumber: json['sectorNumber'] ?? 0,
      itemKey: json['itemKey'] ?? '',
      owningPlayerName: json['owningPlayerName'] ?? '',
      state: json['state'] ?? 'active',
      currentHealth: json['currentHealth'] ?? 0,
      maximumHealth: json['maximumHealth'] ?? 1000,
      isVisited: json['isVisited'] ?? false,
      isContractTarget: json['isContractTarget'] ?? false,
      respawnEligibleDate: json['respawnEligibleDate'] != null 
          ? DateTime.tryParse(json['respawnEligibleDate'].toString()) 
          : null,
    );
  }
}
