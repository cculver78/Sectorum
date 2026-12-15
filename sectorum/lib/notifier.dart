import 'package:sectorum/pubdev/property_change_notifier/src/property_change_notifier.dart';

class Notifier extends PropertyChangeNotifier<String> {
  static String REBUILD_ALL = 'rebuild.all';
  static String REBUILD_MENU = 'rebuild.menu';
  static String REBUILD_STAGE = 'rebuild.stage';
  static String REBUILD_HEADER = 'rebuild.header';
  static String REBUILD_HOME_SCREEN = 'rebuild.home.screen';
  static String REBUILD_GAME_SCREEN = 'rebuild.game.screen';
  static String REBUILD_GAME_SCREEN_BOTTOM = 'rebuild.game.screen.bottom';

  Function? onNotification;

  String sendNotification(String key, {String value = '', dynamic args}) {
    if (onNotification != null) {
      onNotification!();
    }
    notifyListeners(key);

    return key;
  }

  void rebuildAll() {
    sendNotification(REBUILD_ALL);
  }

  void rebuildMenu() {
    sendNotification(REBUILD_MENU);
  }

  void rebuildStage() {
    sendNotification(REBUILD_STAGE);
  }

  void rebuildGameScreen() {
    sendNotification(REBUILD_GAME_SCREEN);
  }

  void rebuildHeader() {
    sendNotification(REBUILD_HEADER);
  }

  void rebuildHomeScreen() {
    sendNotification(REBUILD_HOME_SCREEN);
  }

  void rebuildGameScreenBottom() {
    sendNotification(REBUILD_GAME_SCREEN_BOTTOM);
  }
}
