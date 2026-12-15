class GameStats {
  String rawData = '';

  int portCount = 0;
  int portMoneyCount = 0;
  int planetCount = 0;
  int numberWithCitadels = 0;
  int numberOfPlayers = 0;
  int numberOfEvilPlayers = 0;
  int numberOfAliens = 0;
  int numberOfEvilAliens = 0;
  int numberOfAchievements = 0;

  GameStats(this.rawData) {
    if (rawData.isNotEmpty) {
      var parts = rawData.split(':');

      if (rawData.length >= 10) {
        // WE HAVE A PLACEHOLDER AT THE END WHERE SUCCESS IS STORED, SO WE START WITH IDX = 1
        int idx = 1;

        portCount = int.tryParse(parts[idx++]) ?? 0;
        portMoneyCount = int.tryParse(parts[idx++]) ?? 0;
        planetCount = int.tryParse(parts[idx++]) ?? 0;
        numberWithCitadels = int.tryParse(parts[idx++]) ?? 0;
        numberOfPlayers = int.tryParse(parts[idx++]) ?? 0;
        numberOfEvilPlayers = int.tryParse(parts[idx++]) ?? 0;
        numberOfAliens = int.tryParse(parts[idx++]) ?? 0;
        numberOfEvilAliens = int.tryParse(parts[idx++]) ?? 0;
        numberOfAchievements = int.tryParse(parts[idx++]) ?? 0;
      }
    }
  }
}
