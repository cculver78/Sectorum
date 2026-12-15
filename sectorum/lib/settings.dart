import 'dart:convert';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/utils/ifile_util.dart';

class Settings {
  static const bool defaultStretchUi = true;

  static bool debugMode = false;
  static bool stretchUi = defaultStretchUi;

  static Future<void> load() async {
    try {
      IFileUtil fileUtil = SectorumApp.instance.getFileUtil();
      if (await fileUtil.doesFileExist('settings.json')) {
        String content = await fileUtil.readFile('settings.json');
        if (content.isNotEmpty) {
          Map<String, dynamic> data = jsonDecode(content);
          stretchUi = data['stretchUi'] ?? defaultStretchUi;
        }
      }
    } catch (e) {
      // Ignored
    }
  }

  static Future<void> save() async {
    try {
      IFileUtil fileUtil = SectorumApp.instance.getFileUtil();
      String content = jsonEncode({'stretchUi': stretchUi});
      await fileUtil.saveFile('settings.json', content);
    } catch (e) {
      // Ignored
    }
  }

  static Future<void> saveSession(String sessionGUID) async {
    try {
      IFileUtil fileUtil = SectorumApp.instance.getFileUtil();
      String content = jsonEncode({'sessionGUID': sessionGUID});
      await fileUtil.saveFile('session.json', content);
    } catch (e) {
      // Ignored
    }
  }

  static Future<String> loadSession() async {
    try {
      IFileUtil fileUtil = SectorumApp.instance.getFileUtil();
      if (await fileUtil.doesFileExist('session.json')) {
        String content = await fileUtil.readFile('session.json');
        if (content.isNotEmpty) {
          Map<String, dynamic> data = jsonDecode(content);
          return data['sessionGUID'] ?? '';
        }
      }
    } catch (e) {
      // Ignored
    }
    return '';
  }

  static Future<void> clearSession() async {
    try {
      IFileUtil fileUtil = SectorumApp.instance.getFileUtil();
      if (await fileUtil.doesFileExist('session.json')) {
        await fileUtil.deleteFile('session.json');
      }
    } catch (e) {
      // Ignored
    }
  }

  // when this is true, and debug mode is OFF, then the app will use the FORCED_SERVER_URL value
  // this is to prevent us from forgetting to change the URL
  static bool forceSectorumURLInNotDebugMode = false;

  static bool logHttp = true;
  static bool forceLogEverything = false; // normally, we skip innocuous logs, like "serveralive" and "getmessages" and "getchatmessages" unless there is actual data to bring back to display (ie we don't show empty calls over and over)
  static bool logAccountCreation = false; // this will print loginid/pw/seeds/encrypted values to console on home screen (helps for debugging)
  static String defaultLoginID = ''; // sets defaults for the login page, but does NOT skip the login
  static String defaultPassword = ''; // sets defaults for the login page, but does NOT skip the login
  static int defaultThrottle = 2000;
  static int messageMonitorInterval = 8000; // milliseconds
  static int exturnMonitorInterval = 2; // minutes

  // if true, automatically logs in for the user and loads the specified galaxies
  // make sure you have galaxies created and have joined with the user you pick
  static bool autoLogin = false;
  static int autoLoginUserID = 1;
  static String autoLoginID = '';
  static String autoLoginGUID = '';
  static int autoLoginGalaxyID = 1;
  static int bannerDelay = Settings.debugMode ? 500 : 200;
}
