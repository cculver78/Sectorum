import 'dart:async';

import 'package:flutter/foundation.dart';
import 'package:flutter/material.dart';
import 'package:another_flushbar/flushbar.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/dialog_args.dart';
import 'package:sectorum/galaxy_manager.dart';
import 'package:sectorum/models/galaxy_log.dart';
import 'package:sectorum/models/sectorum_user.dart';
import 'package:sectorum/notifier.dart';
import 'package:sectorum/resource_manager.dart';
import 'package:sectorum/screens/home_screen.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/file_util.dart';
import 'package:sectorum/utils/ifile_util.dart';
import 'package:sectorum/utils/web_file_util.dart';
import 'package:web_browser_detect/web_browser_detect.dart';

class SectorumApp {
  // ========================================
  // STATIC APP
  // ========================================
  static final SectorumApp _instance = SectorumApp._createInstance();
  static SectorumApp get instance => _instance;
  static SectorumApp _createInstance() {
    //AppFoundation.clearLog();
    SectorumApp app = SectorumApp();
    app.game = SectorumGame();

    if (Settings.debugMode) {
      SectorumApp.SERVER_URL = Constants.DEVELOPMENT_SERVER_URL;
      SectorumApp.GAMEMANUAL_URL = Constants.DEVELOPMENT_GAMEMANUAL_URL;
      SectorumApp.CLIENT_URL = Constants.DEVELOPMENT_CLIENT_URL;
      SectorumApp.WEBSITE_URL = Constants.DEVELOPMENT_WEBSITE_URL;
    } else {
      if (Settings.forceSectorumURLInNotDebugMode) {
        SectorumApp.SERVER_URL = Constants.FORCED_SERVER_URL;
        SectorumApp.GAMEMANUAL_URL = Constants.FORCED_GAMEMANUAL_URL;
        SectorumApp.CLIENT_URL = Constants.FORCED_CLIENT_URL;
        SectorumApp.WEBSITE_URL = Constants.FORCED_WEBSITE_URL;
      } else {
        SectorumApp.SERVER_URL = Constants.PRODUCTION_SERVER_URL;
        SectorumApp.GAMEMANUAL_URL = Constants.PRODUCTION_GAMEMANUAL_URL;
        SectorumApp.CLIENT_URL = Constants.PRODUCTION_CLIENT_URL;
        SectorumApp.WEBSITE_URL = Constants.PRODUCTION_WEBSITE_URL;
      }
    }

    return app;
  }

  // ========================================
  // NON-STATIC APP
  // ========================================

  static String SERVER_URL = 'NOTSET';
  static String GAMEMANUAL_URL = 'NOTSET';
  static String CLIENT_URL = 'NOTSET';
  static String WEBSITE_URL = 'NOTSET';
  SectorumUser user = SectorumUser(); // the server user (this user could be in multiple galaxies)
  int activeUserID = 0;
  bool onHomeScreen = true;
  bool firstTimeInitComplete = false; // this is used to execute actions that should only happen the very first time the app is loaded
  bool hideMenuAndHeaderMode = false;
  bool showingDebugMenu = false;
  bool viewedTips = false; // if a player hasn't seen any tips today, and they have tips on, we show them tips after logging in and/or moving

  Map<String, String> properties = {};

  late SectorumGame game;

  Flushbar? activeFlushbar;
  String statusBarMessage = '';
  Timer? statusBarClearTimer;

  void dismissActiveFlushbar() {
    clearStatusBarMessage();

    if (activeFlushbar != null) {
      try {
        if (activeFlushbar!.isShowing()) {
          activeFlushbar!.dismiss();
        }
      } catch (_) {}
      activeFlushbar = null;
    }
  }

  void showStatusBarMessage(String msg, {int? duration}) {
    statusBarClearTimer?.cancel();
    statusBarMessage = msg;
    notifier.rebuildStage();

    int clearDelay = duration ?? SectorumGame.getFlushbarDuration(msg);
    statusBarClearTimer = Timer(Duration(milliseconds: clearDelay), () {
      clearStatusBarMessage();
    });
  }

  void clearStatusBarMessage() {
    statusBarClearTimer?.cancel();
    statusBarClearTimer = null;

    if (statusBarMessage.isEmpty) {
      return;
    }

    statusBarMessage = '';
    notifier.rebuildStage();
  }

  int lastAppLogMessageSeen = 0;
  List<GalaxyLog>? appLogMessages;

  // screen dimensions
  double screenWidth = 0;
  double screenHeight = 0;
  double headerHeight = 0;
  double menuWidth = 0;
  double menuHeight = 0;
  double stageWidth = 0;
  double stageHeight = 0;
  double stageContentWidth = 0;
  double stageContentHeight = 0;
  double stageContentOffsetX = 0;
  double stageContentOffsetY = 0;
  bool portraitDisplay = false;
  bool landscapeDisplay = false;
  bool get shouldStretchCockpit =>
      Settings.stretchUi &&
      landscapeDisplay &&
      stageWidth / stageHeight > Constants.maxLandscapeStageAspectRatio;
  double standardPadding = 0;

  double displayTop = 0;
  double displayLeft = 0;
  double displayWidth = 0;
  double displayHeight = 0;

  double display2Height = 0;

  double mfd1Top = 0;
  double mfd1Left = 0;
  double mfd1Width = 0;
  double mfd1Height = 0;

  double mfd2Top = 0;
  double mfd2Left = 0;
  double mfd2Width = 0;
  double mfd2Height = 0;

  double mfd3Top = 0;
  double mfd3Left = 0;
  double mfd3Width = 0;
  double mfd3Height = 0;

  double weaponsArrayTop = 0;
  double weaponsArrayLeft = 0;
  double weaponsArrayWidth = 0;
  double weaponsArrayHeight = 0;

  double standardButtonWidth = 0;
  double standardButtonHeight = 0;
  double thinButtonHeight = 0;

  double mediumButtonWidth = 0;
  double mediumButtonHeight = 0;

  double narrowButtonWidth = 0;
  double narrowButtonHeight = 0;

  double xnarrowButtonWidth = 0;
  double xnarrowButtonHeight = 0;

  double wideButtonWidth = 0;
  double wideButtonHeight = 0;

  int platform = 0;
  bool mobile = false;
  Browser? browser;

  double dimensionsTotal = 0;
  double fontSizeRatio = 1.0;

  late StreamController<Map<String, dynamic>> gameScreenStreamController;
  late StreamController<Map<String, dynamic>> homeScreenStreamController;

  late Notifier notifier;
  late GalaxyManager galaxyManager;

  bool showingDialog = false;
  DialogArgs dialogArgs = DialogArgs();
  bool showingDialog2 = false;
  DialogArgs dialogArgs2 = DialogArgs();
  bool showingBanner = false;
  BannerData bannerData = BannerData();
  bool showingConsole = false;
  String consoleLog = '';
  bool showingErrorLog = false;
  String errorLog = '';

  bool connectionUp = true;
  String serverVersion = '';

  SectorumApp() {
    gameScreenStreamController = StreamController<Map<String, dynamic>>();
    homeScreenStreamController = StreamController<Map<String, dynamic>>();

    notifier = Notifier();
    notifier.onNotification = () {
      try {
        game.syncCurrentShipToSector();
      } catch (_) {}
    };
    galaxyManager = GalaxyManager(this);
  }

  bool get versionMismatch => serverVersion != Constants.APP_VERSION;

  void closeStreams() async {
    gameScreenStreamController.close();
    gameScreenStreamController = StreamController<Map<String, dynamic>>();

    homeScreenStreamController.close();
    homeScreenStreamController = StreamController<Map<String, dynamic>>();
  }

  void sendLogOutMessage() async {
    Map<String, dynamic> params = {};
    params['action'] = Constants.LOG_OUT_MESSAGE;

    showingDialog = false;
    dialogArgs = DialogArgs();
    dialogArgs2 = DialogArgs();
    showingBanner = false;
    bannerData = BannerData();

    if (onHomeScreen) {
      sendMessageToHomeScreen(params);
    } else {
      sendMessageToGameScreen(params);
    }
  }

  void showFlushbarMessage(String msg) async {
    Map<String, dynamic> params = {};
    params['action'] = Constants.SHOW_FLUSHBAR_MESSAGE;
    params['message'] = msg;

    //  showingDialog = false;
    //  dialogArgs = DialogArgs();
    //  showingBanner = false;
    //  bannerData = BannerData();

    if (onHomeScreen) {
      sendMessageToHomeScreen(params);
    } else {
      sendMessageToGameScreen(params);
    }
  }

  void sendMessageToHomeScreen(Map<String, dynamic> params) async {
    homeScreenStreamController.add(params);
  }

  void sendMessageToGameScreen(Map<String, dynamic> params) async {
    gameScreenStreamController.add(params);
  }

  double initScreen(double sw, double sh) {
    screenWidth = sw;
    screenHeight = sh;

    dimensionsTotal = sw + sh; // we use this value to test whether the screen dimensions have changed

    if (sw > sh) {
      landscapeDisplay = true;
      portraitDisplay = false;

      headerHeight = hideMenuAndHeaderMode ? 0 : sh * .15;
      menuWidth = hideMenuAndHeaderMode ? sw * .2 * .25 : sw * .2;

      fontSizeRatio = screenWidth / 1500;

      double fontSizeHeightRatio = screenHeight / 950;

      if (fontSizeHeightRatio < fontSizeRatio) {
        fontSizeRatio = fontSizeHeightRatio;
      }

      if (hideMenuAndHeaderMode) {
        fontSizeRatio *= 1.25;
      }
    } else {
      portraitDisplay = true;
      landscapeDisplay = false;

      headerHeight = hideMenuAndHeaderMode ? 0 : sh * .15;
      menuWidth = hideMenuAndHeaderMode ? sw * .25 * .25 : sw * .25;

      fontSizeRatio = 3.0;

      double fontSizeHeightRatio = 1.0;
      // screenHeight / 950;

      if (fontSizeHeightRatio < fontSizeRatio) {
        //fontSizeRatio = fontSizeHeightRatio;
      }

      if (hideMenuAndHeaderMode) {
        fontSizeRatio *= 1.25;
      }
    }

    menuHeight = sh - headerHeight;

    if (portraitDisplay) {
      menuWidth = screenWidth;
      menuHeight = sh * .08;
    }

    stageWidth = portraitDisplay ? sw : sw - menuWidth;
    stageHeight = sh - headerHeight;
    standardPadding = sh * .01;

    // Compute content rect — letterbox on ultrawide landscape displays.
    if (shouldStretchCockpit) {
      stageContentHeight = stageHeight;
      stageContentWidth = stageHeight * Constants.maxLandscapeStageAspectRatio;
      stageContentOffsetX = 0;
      stageContentOffsetY = 0;
    } else if (landscapeDisplay && stageWidth / stageHeight > Constants.maxLandscapeStageAspectRatio) {
      stageContentHeight = stageHeight;
      stageContentWidth = stageHeight * Constants.maxLandscapeStageAspectRatio;
      stageContentOffsetX = (stageWidth - stageContentWidth) / 2;
      stageContentOffsetY = 0;
    } else {
      stageContentWidth = stageWidth;
      stageContentHeight = stageHeight;
      stageContentOffsetX = 0;
      stageContentOffsetY = 0;
    }

    if (portraitDisplay) {
      displayLeft = standardPadding * .5;
      displayTop = stageHeight * .07;
      displayWidth = screenWidth - standardPadding;
      displayHeight = stageHeight * .66;

      mfd1Left = stageWidth * .0115;
      mfd1Top = stageHeight * .75;
      mfd1Width = stageWidth * .625;
      mfd1Height = stageHeight * .212;

      mfd2Left = stageWidth * .733;
      mfd2Top = stageHeight * .7525;
      mfd2Width = stageWidth * .265;
      mfd2Height = stageHeight * .073;

      mfd3Left = stageWidth * .732;
      mfd3Top = stageHeight * .9;
      mfd3Width = stageWidth * .265;
      mfd3Height = stageHeight * .063;

      display2Height = (mfd1Top + mfd1Height) - displayTop - standardPadding;
    } else {
      displayLeft = stageContentWidth * .126;
      displayTop = stageContentHeight * .122;
      displayWidth = stageContentWidth * .768;
      displayHeight = stageContentHeight * .445;

      mfd1Left = stageContentWidth * .012;
      mfd1Top = stageContentHeight * .60;
      mfd1Width = stageContentWidth * .264;
      mfd1Height = stageContentHeight * .34;

      mfd2Left = stageContentWidth * .37;
      mfd2Top = stageContentHeight * .6;
      mfd2Width = stageContentWidth * .265;
      mfd2Height = stageContentHeight * .34;

      mfd3Left = stageContentWidth * .732;
      mfd3Top = stageContentHeight * .6;
      mfd3Width = stageContentWidth * .264;
      mfd3Height = stageContentHeight * .34;

      display2Height = (mfd1Top + mfd1Height) - displayTop - standardPadding;
    }

    if (portraitDisplay) {
      weaponsArrayWidth = stageWidth * .15;
    } else {
      weaponsArrayWidth = stageContentWidth - (displayLeft + displayWidth) - (displayWidth * .025);
    }
    weaponsArrayHeight = displayHeight;
    weaponsArrayTop = displayTop;
    weaponsArrayLeft = displayLeft + displayWidth - weaponsArrayWidth;

    standardButtonWidth = portraitDisplay ? screenWidth * .2 : screenWidth * .1;
    standardButtonHeight = standardButtonWidth * .25;
    thinButtonHeight = standardButtonWidth * .215;

    mediumButtonWidth = portraitDisplay ? screenWidth * .2 : screenWidth * .1;
    mediumButtonWidth *= .8;
    mediumButtonHeight = standardButtonWidth * .25;

    narrowButtonWidth = portraitDisplay ? screenWidth * .2 : screenWidth * .1;
    narrowButtonWidth *= .6;
    narrowButtonHeight = standardButtonWidth * .25;

    xnarrowButtonWidth = portraitDisplay ? screenWidth * .2 : screenWidth * .1;
    xnarrowButtonWidth *= .45;
    xnarrowButtonHeight = standardButtonWidth * .25;

    wideButtonWidth = portraitDisplay ? screenWidth * .2 : screenWidth * .1;
    wideButtonWidth *= 1.5;
    wideButtonHeight = standardButtonWidth * .25;

    TextStyles.update(sw, sh);

    return dimensionsTotal;
  }

  /// ****************************************
  // UTILS
  // ========================================

  void log(String str) {
    if (Settings.debugMode) {
      print(str);
    }

    consoleLog += '\n\n' + str;

    if (consoleLog.length > 10000) {
      consoleLog = consoleLog.substring(consoleLog.length - 10000);
    }
  }

  void clearLog() {
    consoleLog = '';
  }

  void showTextEntryDialog(String title, String defaultText, bool required, Function(String, String) callbackFn, {int maxLength = 100, bool useDialog2 = false, bool passwordMode = false, String dialogType = 'smallLandscapeDialog'}) {
    DialogArgs args = DialogArgs();
    if (dialogType == 'smallLandscapeDialog') {
      args.smallLandscapeDialog = true;
    } else if (dialogType == 'mediumLandscapeDialog') {
      args.mediumLandscapeDialog = true;
    } else if (dialogType == 'largeLandscapeDialog') {
      args.largeLandscapeDialog = true;
    }
    args.textEntryMode = true;
    args.singleLineTextEntryMode = true;
    args.textEntryRequired = required;
    args.textEntryValue = defaultText;
    args.textEntryPasswordMode = passwordMode;
    args.title = title;
    args.maxLength = maxLength;
    args.buttons = 'DONE,CLEAR,CANCEL'.split(',');
    args.callbackFn = (btn) {
      if (btn.toLowerCase() == 'cancel') {
        closeDialog(useDialog2);

        Future.delayed(Duration(milliseconds: 150), () {
          callbackFn(btn, args.textEntryValue);
        });
      } else if (btn.toLowerCase() == 'done') {
        closeDialog(useDialog2);

        Future.delayed(Duration(milliseconds: 150), () {
          callbackFn(btn, args.textEntryValue);
        });
      }
    };

    if (useDialog2) {
      dialogArgs2 = args;
      showingDialog2 = true;
    } else {
      dialogArgs = args;
      showingDialog = true;
    }
    notifier.rebuildAll();
  }

  void showNumericEntryDialog(String title, String defaultValue, bool required, int maxLength, int maxValue, Function(String, String) callbackFn, [bool useDialog2 = false]) {
    DialogArgs args = DialogArgs();
    args.smallLandscapeDialog = true;
    args.textEntryMode = true;
    args.singleLineTextEntryMode = true;
    args.textEntryRequired = required;
    args.textEntryValue = defaultValue;
    args.centerText = true;
    args.numbersOnly = true;
    args.title = title;
    args.maxLength = maxLength;
    args.maxValue = maxValue;
    args.buttons = 'DONE,CANCEL'.split(',');
    args.callbackFn = (btn) {
      if (btn.toLowerCase() == 'cancel') {
        closeDialog(useDialog2);

        Future.delayed(Duration(milliseconds: 150), () {
          callbackFn(btn, args.textEntryValue);
        });
      } else if (btn.toLowerCase() == 'done') {
        closeDialog(useDialog2);

        Future.delayed(Duration(milliseconds: 150), () {
          callbackFn(btn, args.textEntryValue);
        });
      }
    };

    if (useDialog2) {
      dialogArgs2 = args;
      showingDialog2 = true;
    } else {
      dialogArgs = args;
      showingDialog = true;
    }
    notifier.rebuildAll();
  }

  void showCalculatorEntryDialog(String title, String defaultValue, bool required, int maxLength, int maxValue, Function(String, String) callbackFn, [bool useDialog2 = false, int minValue = -9999999]) {
    DialogArgs args = DialogArgs();
    args.calculatorMode = true;
    args.textEntryRequired = required;
    args.textEntryValue = defaultValue;
    args.centerText = true;
    args.numbersOnly = true;
    args.title = title;
    args.maxLength = maxLength;
    args.maxValue = maxValue;
    args.minValue = minValue;

    args.buttons = 'DONE,CANCEL'.split(',');
    args.customHeight = stageContentHeight * .7;
    args.customWidth = stageContentHeight * .6;

    args.callbackFn = (btn) {
      if (btn.toLowerCase() == 'cancel') {
        closeDialog(useDialog2);

        Future.delayed(Duration(milliseconds: 150), () {
          callbackFn(btn, args.textEntryValue);
        });
      } else if (btn.toLowerCase() == 'done') {
        closeDialog(useDialog2);

        Future.delayed(Duration(milliseconds: 150), () {
          callbackFn(btn, args.textEntryValue);
        });
      }
    };

    if (useDialog2) {
      dialogArgs2 = args;
      showingDialog2 = true;
    } else {
      dialogArgs = args;
      showingDialog = true;
    }
    notifier.rebuildAll();
  }

  void showCustomWidgetDialog(Widget customWidget, double width, double height, [bool useDialog2 = false]) {
    DialogArgs args = DialogArgs();
    args.customWidget = customWidget;
    args.customWidth = width;
    args.customHeight = height;

    if (useDialog2) {
      dialogArgs2 = args;
      showingDialog2 = true;
    } else {
      dialogArgs = args;
      showingDialog = true;
    }
    notifier.rebuildAll();
  }

  void showSimpleMessageDialog(String title, String message, {String type = 'smallLandscapeDialog'}) {
    showSimpleDialog(title, message, ['OK'], (_) {}, type: type);
  }

  void showSimpleDialog(
    String title,
    String text,
    List<String> buttons,
    Function(String) callbackFn, {
    String topLeftImage = '',
    String topRightImage = '',
    String type = 'smallLandscapeDialog',
    TextStyle? forceTextStyle,
    bool useDialog2 = false,
    TextStyle? forceTitleStyle,
    Color? imageBorderColor,
    Alignment? contentAlignment,
    TextAlign? contentTextAlign,
  }) {
    DialogArgs args = DialogArgs();

    if (type == 'smallLandscapeDialog') {
      args.smallLandscapeDialog = true;
    } else if (type == 'mediumLandscapeDialog') {
      args.mediumLandscapeDialog = true;
    } else if (type == 'largeLandscapeDialog') {
      args.largeLandscapeDialog = true;
    } else if (type == 'fullSize') {
      args.customWidth = stageContentWidth - (standardPadding * 2);
      args.customHeight = stageContentHeight - (standardPadding * 2);
      args.fullSize = true;
    } else if (type == 'largePortraitDialog') {
      args.largePortraitDialog = true;
    } else if (type == 'fullScreen') {
      args.customWidth = stageContentWidth * 0.9;
      args.customHeight = stageContentHeight * .9;
      args.fullScreen = true;
    } else {
      args.smallLandscapeDialog = true;
    }
    args.title = title;
    args.text = text;
    args.buttons = buttons.isNotEmpty ? buttons : ['DONE'];
    args.topLeftImage = topLeftImage;
    args.topRightImage = topRightImage;
    args.imageBorderColor = imageBorderColor;
    args.forceTextStyle = forceTextStyle;
    args.forceTitleStyle = forceTitleStyle;
    args.contentAlignment = contentAlignment;
    args.contentTextAlign = contentTextAlign;
    args.callbackFn = (btn) {
      closeDialog(useDialog2);

      Future.delayed(Duration(milliseconds: 150), () {
        callbackFn(btn);
      });
    };

    if (useDialog2) {
      dialogArgs2 = args;
      showingDialog2 = true;
    } else {
      dialogArgs = args;
      showingDialog = true;
    }
    notifier.rebuildAll();
  }

  void closeDialog([bool useDialog2 = false]) {
    if (useDialog2) {
      dialogArgs2 = DialogArgs();
      showingDialog2 = false;
    } else {
      dialogArgs = DialogArgs();
      showingDialog = false;
    }
    notifier.rebuildAll();
  }

  void showBanner(String msg, [int duration = 0, bool clearable = true]) {
    showingBanner = true;
    bannerData = BannerData();
    bannerData.duration = duration;
    bannerData.clearable = clearable;
    bannerData.message = msg;

    notifier.rebuildAll();
  }

  void clearBanner() {
    showingBanner = false;
    bannerData = BannerData();

    // when someone calls clearBanner(), all locked things should technically be done, so we are going to clear some
    // things that seem to get stuck from time to time if people click too fast
    game.launchAttemptInProgress = false;
    game.landingAttemptInProgress = false;
    game.dockingAttemptInProgress = false;
    game.disembarkingAttemptInProgress = false;

    notifier.rebuildAll();
  }

  void closePopups() {
    dialogArgs = DialogArgs();
    dialogArgs2 = DialogArgs();
    showingDialog = false;
    showingDialog2 = false;
    showingBanner = false;
    bannerData = BannerData();

    game.showingCustomWidgetOverlay = false;
    game.customWidgetOverlay = Container();

    game.showingCustomWidgetOverlay2 = false;
    game.customWidgetOverlay2 = Container();

    notifier.rebuildAll();
  }

  bool arePopupsOrDialogsOnScreen() {
    return showingDialog || showingDialog2 || showingBanner || game.showingCustomWidgetOverlay || game.showingCustomWidgetOverlay2;
  }

  IFileUtil getFileUtil() {
    if (kIsWeb || platform == Constants.PLATFORM_WEB) {
      return WebFileUtil();
    } else {
      return FileUtil();
    }
  }

  Future returnToHomeScreen(int galaxyID, int playerID, BuildContext context) async {
    galaxyManager.playerLeftGalaxy(galaxyID, (_) {});
    galaxyManager.clearPlayerMessages(galaxyID, playerID);
    game = SectorumGame();
    galaxyManager.resetGalaxyManager();

    closePopups();

    closeStreams();
    Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const HomeScreen()));
  }
}
