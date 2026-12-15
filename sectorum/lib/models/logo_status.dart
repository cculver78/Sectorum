class LogoStatus {
  String moderationStatus = '';
  String fileStatus = '';
  int revision = 0;
  DateTime? uploadDate;
  bool isSubscriptionActive = false;

  LogoStatus.fromJson(Map<String, dynamic> json) {
    moderationStatus = json['moderationStatus'] ?? '';
    fileStatus = json['fileStatus'] ?? '';
    revision = json['revision'] ?? 0;
    uploadDate = json['uploadDate'] != null ? DateTime.tryParse(json['uploadDate']) : null;
    isSubscriptionActive = json['isSubscriptionActive'] ?? false;
  }
}
