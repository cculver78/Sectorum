import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:another_flushbar/flushbar.dart';
import 'package:flutter/material.dart';
import 'package:flutter_html/flutter_html.dart';
import 'package:google_sign_in/google_sign_in.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/galaxy_log.dart';
import 'package:sectorum/models/sectorum_user.dart';
import 'package:sectorum/notifier.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/pubdev/property_change_notifier/property_change_notifier.dart';
import 'package:sectorum/screens/game_screen.dart';
import 'package:sectorum/server.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/encryption.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/utils/json_util.dart';
import 'package:sectorum/utils/name_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/custom_logo_management_widget.dart';
import 'package:sectorum/widgets/origin_story_selection_widget.dart';
import 'package:sectorum/widgets/banner_widget.dart';
import 'package:sectorum/widgets/dialog_widget.dart';
import 'package:sectorum/widgets/galaxy_edit_widget.dart';
import 'package:sectorum/widgets/google_sign_in_button.dart';
import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:sectorum/widgets/scrollable_center_content_widget.dart';
import 'package:sectorum/widgets/text_field_widget.dart';
import 'package:sectorum/widgets/private_galaxy_create_widget.dart';
import 'package:sectorum/widgets/private_galaxy_dashboard_widget.dart';
import 'package:web_browser_detect/web_browser_detect.dart';
import 'package:url_launcher/url_launcher_string.dart';

class HomeScreen extends StatefulWidget {
  const HomeScreen({super.key});

  @override
  State<HomeScreen> createState() => _HomeScreenState();
}
class _HomeScreenState extends State<HomeScreen> {
  SectorumApp app = SectorumApp.instance;

  static const String _googleClientId = String.fromEnvironment('GOOGLE_CLIENT_ID');
  late final GoogleSignIn _googleSignIn = GoogleSignIn(
    clientId: _googleClientId.isEmpty ? null : _googleClientId,
    scopes: const <String>['email'],
  );
  late final Widget _googleSignInButton = buildGoogleSignInButton(onPressed: () {});
  StreamSubscription<GoogleSignInAccount?>? _googleSignInSubscription;

  static const TextStyle _authInputTextStyle = TextStyle(
    color: Colors.black,
    fontSize: 14,
    fontFamily: 'Verdana',
  );

  late TextFieldWidget loginTfw;
  late TextFieldWidget passwordTfw;

  late TextFieldWidget securityQuestionTfw;
  late TextFieldWidget securityAnswerTfw;
  late TextFieldWidget emailTfw;

  late TextFieldWidget forgottenPasswordResetTfw;

  bool attemptingLogin = false;
  bool attemptingGoogleLogin = false;
  int editingGalaxyID = 0;
  bool initComplete = false;
  bool firstLoad = true;
  bool createAccountMode = false;
  bool attemptingAccountCreation = false;
  bool resetPasswordMode = false;
  bool resettingPassword = false;
  bool changeLoginIDMode = false;
  bool changingLoginID = false;

  bool forgotPasswordMode = false;
  String forgotPasswordStep = 'loginid';
  bool retrievingInfo = false;
  String forgotPasswordLoginID = '';
  String forgotPasswordSeed = '';
  String forgotPasswordSecurityQuestion = '';
  String forgotPasswordSecurityResponse = '';

  bool _loadedHostingStatusOnce = false;
  Map<String, dynamic>? hostingStatus;
  Map<String, dynamic>? billingStatus;
  bool isConfirmingPayment = false;
  int paymentConfirmTicks = 0;
  Timer? checkoutPollTimer;

  Future<void> loadHostingStatus() async {
    if (app.user.isValid) {
      String statusStr = await app.galaxyManager.getPrivateGalaxyStatus();
      if (statusStr != '"NONE"' && statusStr != 'NONE' && statusStr != '0' && statusStr != ProtocolCodes.FAILURE) {
        try {
          dynamic decoded = jsonDecode(statusStr);
          if (decoded is Map<String, dynamic>) {
            hostingStatus = decoded;
          } else if (decoded is Map) {
            hostingStatus = Map<String, dynamic>.from(decoded);
          } else {
            hostingStatus = null;
          }
        } catch (e) {
          print('Error parsing hosting status: $e');
          hostingStatus = null;
        }
      } else {
        hostingStatus = null;
      }

      String billingStr = await app.galaxyManager.getUserBillingStatus();
      if (billingStr.isNotEmpty && billingStr != '0' && billingStr != ProtocolCodes.FAILURE) {
        try {
          dynamic decoded = jsonDecode(billingStr);
          if (decoded is Map<String, dynamic>) {
            billingStatus = decoded;
          } else if (decoded is Map) {
            billingStatus = Map<String, dynamic>.from(decoded);
          } else {
            billingStatus = null;
          }
        } catch (e) {
          print('Error parsing billing status: $e');
          billingStatus = null;
        }
      } else {
        billingStatus = null;
      }

      if (mounted) {
        setState(() {});
      }
    }
  }

  Future<void> _tryResumeSession() async {
    String savedGUID = await Settings.loadSession();
    if (savedGUID.isEmpty) {
      print('SESSION RESUME: No saved session found');
      return;
    }

    print('SESSION RESUME: Found saved GUID, attempting resume...');
    SectorumUser user = await Server.resumeSession(savedGUID);
    if (user.isValid) {
      print('SESSION RESUME: Success — user ${user.loginID} restored');
      app.user = user;
      app.activeUserID = user.userID;

      // Re-save to ensure localStorage is consistent
      Settings.saveSession(user.sessionGUID);

      if (app.galaxyManager.galaxyNames.isEmpty) {
        app.galaxyManager.getGalaxyNames();
        checkGalaxyProgress();
      }

      if (mounted) {
        loadHostingStatus();
        setState(() {});
      }
    } else {
      print('SESSION RESUME: Failed — server returned invalid user');
      Settings.clearSession();
    }
  }

  void startCheckoutPoll() {
    isConfirmingPayment = true;
    paymentConfirmTicks = 0;
    checkoutPollTimer?.cancel();
    
    checkoutPollTimer = Timer.periodic(Duration(seconds: 3), (timer) async {
      paymentConfirmTicks++;
      
      String billingStr = await app.galaxyManager.getUserBillingStatus();
      if (billingStr.isNotEmpty && billingStr != '0' && billingStr != ProtocolCodes.FAILURE) {
        try {
          dynamic bStatus = jsonDecode(billingStr);
          if (bStatus is Map && bStatus['hasPrivateGalaxyBasic'] == true) {
             timer.cancel();
             isConfirmingPayment = false;
             billingStatus = bStatus is Map<String, dynamic> ? bStatus : Map<String, dynamic>.from(bStatus);
             if (mounted) setState(() {});
             return;
          }
        } catch (e) {
          print('Error parsing billing status during checkout poll: $e');
        }
      }
      
      if (paymentConfirmTicks >= 10) { // 30 seconds
        timer.cancel();
        isConfirmingPayment = false;
        if (mounted) setState(() {});
      }
    });
  }

  Widget _buildBillingPortalButton() {
    return AppButtonWidget('BILLING PORTAL',
      width: app.standardButtonWidth, height: app.standardButtonHeight,
      clickFn: () async {
        app.showBanner('REDIRECTING...');
        String url = await app.galaxyManager.billingPortal();
        app.clearBanner();
        if (url == ProtocolCodes.NO_STRIPE_CUSTOMER) {
            app.showFlushbarMessage('YOUR SUBSCRIPTION WAS GIFTED AND IS NOT MANAGED THROUGH STRIPE.');
        } else if (url.startsWith('http')) {
            launchUrlString(url, mode: LaunchMode.platformDefault);
        }
    });
  }

  Widget getHostingWidgets() {
    if (!app.user.isValid) return Container();
    bool hasSubscription = billingStatus != null && billingStatus!['hasPrivateGalaxyBasic'] == true;

    return Container(
      width: app.screenWidth * (app.portraitDisplay ? .33 : .25),
      decoration: BoxDecoration(
        color: Colors.black26,
        border: Border.all(width: 1.0, color: Colors.white54),
      ),
      padding: EdgeInsets.all(app.standardPadding),
      margin: EdgeInsets.only(top: app.standardPadding * 2),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          Text('PRIVATE HOSTING', style: TextStyles.TEXT_LARGE_ACCENT),
          SizedBox(height: app.standardPadding * 2),
          if (isConfirmingPayment) ...[
             Text('CONFIRMING PAYMENT...', style: TextStyle(color: Colors.orangeAccent, fontFamily: Constants.GAME_FONT, fontSize: 14)),
             SizedBox(height: app.standardPadding * 2),
          ] else if (!hasSubscription && hostingStatus == null) ...[
             AppButtonWidget('SUBSCRIBE TO HOST',
               width: app.standardButtonWidth, height: app.standardButtonHeight,
               clickFn: () async {
                 app.showBanner('REDIRECTING...');
                 String url = await app.galaxyManager.startCheckout('private_galaxy_basic');
                 app.clearBanner();
                 if (url.startsWith('http')) {
                     startCheckoutPoll();
                     launchUrlString(url, mode: LaunchMode.platformDefault);
                 }
             })
          ] else if (hasSubscription && hostingStatus == null) ...[
             AppButtonWidget('CREATE GALAXY',
               width: app.standardButtonWidth, height: app.standardButtonHeight,
               clickFn: () {
                 app.showCustomWidgetDialog(PrivateGalaxyCreateWidget(
                    onSuccess: () { 
                      app.closeDialog(); 
                      loadHostingStatus(); 
                      app.galaxyManager.loadingGalaxies = true;
                      app.galaxyManager.galaxyNames.clear();
                      app.galaxyManager.getGalaxyNames();
                      checkGalaxyProgress();
                      if (mounted) setState(() {});
                    },
                    onCancel: () { app.closeDialog(); }
                 ), app.displayWidth * .8, app.screenHeight * .8);
             }),
             SizedBox(height: app.standardPadding),
             _buildBillingPortalButton()
          ] else if (hostingStatus != null) ...[
             AppButtonWidget('DASHBOARD',
               width: app.standardButtonWidth, height: app.standardButtonHeight,
               clickFn: () {
                 app.showCustomWidgetDialog(PrivateGalaxyDashboardWidget(
                    statusData: hostingStatus!,
                    onRefresh: () { loadHostingStatus(); }
                 ), app.displayWidth * .8, app.screenHeight * .8);
             }),
             SizedBox(height: app.standardPadding),
             _buildBillingPortalButton()
          ]
        ]
      )
    );
  }

  @override
  void initState() {
    super.initState();

    if (kIsWeb && _googleClientId.isNotEmpty) {
      _googleSignInSubscription = _googleSignIn.onCurrentUserChanged.listen(_handleGoogleSignIn);
    }

    if (!initComplete) {
      app.homeScreenStreamController.stream.listen(homeScreenStreamControllerListener);

      initComplete = true;
    }
  }

  @override
  void dispose() {
    checkoutPollTimer?.cancel();
    _googleSignInSubscription?.cancel();
    super.dispose();
  }

  Future<void> _handleGoogleSignIn(GoogleSignInAccount? account) async {
    if (account == null || attemptingGoogleLogin || app.user.isValid) {
      return;
    }

    attemptingGoogleLogin = true;
    if (mounted) {
      setState(() {});
    }

    try {
      final GoogleSignInAuthentication authentication = await account.authentication;
      final String? idToken = authentication.idToken;

      if (idToken == null || idToken.isEmpty) {
        app.showFlushbarMessage('GOOGLE DID NOT RETURN A VALID SIGN-IN TOKEN.');
        return;
      }

      final SectorumUser user = await Server.attemptGoogleLogin(idToken);
      if (!mounted || !user.isValid) {
        return;
      }

      app.user = user;
      app.activeUserID = user.userID;
      await Settings.saveSession(user.sessionGUID);

      if (app.galaxyManager.galaxyNames.isEmpty) {
        app.galaxyManager.getGalaxyNames();
        checkGalaxyProgress();
      }

      loadHostingStatus();
      if (user.userLogonMessage.isNotEmpty) {
        Future.delayed(const Duration(milliseconds: 150), () {
          if (mounted) {
            app.showSimpleDialog('LOST TRANSMISSION', user.userLogonMessage, ['OK'], (_) {});
          }
        });
      }
    } catch (error) {
      app.showFlushbarMessage('GOOGLE SIGN-IN FAILED. PLEASE TRY AGAIN.');
    } finally {
      attemptingGoogleLogin = false;
      if (mounted) {
        setState(() {});
      }
    }
  }

  @override
  void didChangeDependencies() async {
    super.didChangeDependencies();

    double sw = MediaQuery.of(context).size.width;
    double sh = MediaQuery.of(context).size.height;
    app.onHomeScreen = true;

    app.initScreen(sw, sh);

    if (firstLoad) {
      if (!app.firstTimeInitComplete) {
        // things in this block only ever execute ONCE per app, even if coming back to the home screen multiple times
        if (kIsWeb) {
          app.platform = Constants.PLATFORM_WEB;
          app.browser = Browser();
        } else if (Platform.isAndroid) {
          app.platform = Constants.PLATFORM_ANDROID;
          app.mobile = true;
        } else if (Platform.isIOS) {
          app.platform = Constants.PLATFORM_IOS;
          app.mobile = true;
        } else if (Platform.isWindows) {
          app.platform = Constants.PLATFORM_WINDOWS;
        } else if (Platform.isMacOS) {
          app.platform = Constants.PLATFORM_MAC;
        }

        app.firstTimeInitComplete = true;
      }

      loginTfw = TextFieldWidget(
        defaultText: Settings.defaultLoginID,
        hintText: '[LOGIN ID]',
        textStyle: _authInputTextStyle,
        maxLength: 25,
        onSubmitText: (value) {
          if (value.isNotEmpty) {
            if (createAccountMode) {
              passwordTfw.requestFocus();
            } else if (forgotPasswordMode) {
              forgotPasswordLoginIDNext();
            } else if (resetPasswordMode) {
            } else if (changeLoginIDMode) {
              attemptLoginIDChange();
            } else {
              passwordTfw.requestFocus();
            }
          }
        },
      );
      passwordTfw = TextFieldWidget(
        defaultText: '',
        hintText: '[PASSWORD]',
        password: true,
        maxLength: 100,
        textStyle: _authInputTextStyle,
        onSubmitText: (value) {
          if (value.isNotEmpty) {
            if (createAccountMode) {
              securityQuestionTfw.requestFocus();
            } else if (forgotPasswordMode) {
              forgotPasswordUpdatePasswordNext();
            } else if (resetPasswordMode) {
              attemptResetPassword();
            } else if (changeLoginIDMode) {
            } else {
              attemptLogin();
            }
          }
        },
      );
      //forgottenPasswordResetTfw = TextFieldWidget(defaultText: '', hintText: '[PASSWORD]', password: false);

      securityQuestionTfw = TextFieldWidget(
        defaultText: '',
        hintText: '[QUESTION]',
        password: false,
        maxLength: 100,
        textStyle: _authInputTextStyle,
        onSubmitText: (value) {
          if (value.isNotEmpty) {
            if (createAccountMode) {
              securityAnswerTfw.requestFocus();
            } else if (forgotPasswordMode) {
            } else if (resetPasswordMode) {
            } else if (changeLoginIDMode) {
            } else {}
          }
        },
      );
      securityAnswerTfw = TextFieldWidget(
        defaultText: '',
        hintText: '[ANSWER]',
        password: true,
        maxLength: 25,
        textStyle: _authInputTextStyle,
        onSubmitText: (value) {
          if (value.isNotEmpty) {
            if (createAccountMode) {
              emailTfw.requestFocus();  // Focus email next during account creation
            } else if (forgotPasswordMode) {
              forgotPasswordSecurityQuestionNext();
            } else if (resetPasswordMode) {
              passwordTfw.requestFocus();
            } else if (changeLoginIDMode) {
              loginTfw.requestFocus();
            } else {}
          }
        },
      );
      emailTfw = TextFieldWidget(
        defaultText: '',
        hintText: '[EMAIL]',
        password: false,
        maxLength: 100,
        textStyle: _authInputTextStyle,
        onSubmitText: (value) {
          if (createAccountMode) {
            attemptAccountCreation();
          }
        },
      );

      loadServerStatus();

      if (app.serverVersion.isEmpty) {
        loadAppServerVersion();
      }

      if (app.galaxyManager.galaxyNames.isEmpty) {
        // this kicks off a network call to start loading names
        app.galaxyManager.getGalaxyNames();
        checkGalaxyProgress(); // this will check every second to see if the names are finished being loaded
      }

      refreshLogMessages();

      if (Settings.autoLogin) {
        if (!app.user.isValid) {
          app.user = SectorumUser();
          app.user.userID = Settings.autoLoginUserID;
          app.user.sessionGUID = Settings.autoLoginGUID;
          app.user.loginID = Settings.autoLoginID;

          app.activeUserID = app.user.userID;

          app.game = SectorumGame();
          app.game.activeGalaxyID = Settings.autoLoginGalaxyID;

          Future.delayed(const Duration(milliseconds: 500), () {
            Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const GameScreen()));
          });
        }
      }

      // Try to restore a saved session (page refresh / revisit)
      if (!app.user.isValid && !Settings.autoLogin) {
        _tryResumeSession();
      }

      firstLoad = false;
    }

    // Load hosting/billing status once when user is logged in
    if (!_loadedHostingStatusOnce && app.user.isValid) {
      _loadedHostingStatusOnce = true;
      loadHostingStatus();
    }
  }

  Future homeScreenStreamControllerListener(Map<String, dynamic> params) async {
    String action = params['action'] as String;

    if (!mounted || action == '' || params.isEmpty) {
      return;
    }

    if (action == Constants.LOG_OUT_MESSAGE) {
      app.game = SectorumGame();
      app.user = SectorumUser();
      app.activeUserID = 0;
      app.galaxyManager.resetGalaxyManager();

      app.closeStreams();
      // app.soundManager.stopAllSounds();
      // app.soundManager.stopBackgroundMusic();

      Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => HomeScreen()));
    } else if (action == Constants.SHOW_FLUSHBAR_MESSAGE) {
      String message = params['message'].toString();
      showFlushbarMessage(
        message,
        duration: Settings.debugMode ? 750 : SectorumGame.getFlushbarDuration(message),
      );
    }
  }

  void showFlushbarMessage(String message, {int? duration}) {
    app.dismissActiveFlushbar();

    Flushbar fb = Flushbar(
      message: message,
      messageColor: Colors.white,
      backgroundColor: Colors.black,
      flushbarStyle: FlushbarStyle.GROUNDED,
      animationDuration: const Duration(milliseconds: 250),
      duration: Duration(
        milliseconds: duration ?? SectorumGame.getFlushbarDuration(message),
      ),
    );

    app.activeFlushbar = fb;
    fb.show(context);
  }

  Future refreshLogMessages([bool manualRefire = false]) async {
    if (!mounted) {
      return;
    }

    app.galaxyManager.getGalaxyLogMessages(0, app.lastAppLogMessageSeen, app.game.activePlayerID, (result) {
      if (result != ProtocolCodes.FAILURE && result != 'INTERNET CONNECTION PROBABLY UNAVAILABLE') {
        dynamic decoded = jsonDecode(result);
        List<dynamic> entries = decoded is List ? decoded : <dynamic>[];
        if (decoded is! List) {
          app.log('Ignoring malformed galaxy log response: expected a list.');
        }

        if (app.appLogMessages == null) {
          app.appLogMessages = [];
        }

        for (dynamic entry in entries) {
          if (entry is! Map<String, dynamic>) {
            app.log('Ignoring malformed galaxy log entry.');
            continue;
          }
          GalaxyLog glog = GalaxyLog.fromJson(entry);

          if (app.appLogMessages!.where((lg) => lg.galaxyLogID == glog.galaxyLogID).isEmpty) {
            app.appLogMessages!.add(glog);
          }
        }

        app.appLogMessages!.sort((a, b) => b.logDate.compareTo(a.logDate));

        if (!mounted) {
          return;
        }

        setState(() {});

        if (!manualRefire) {
          Future.delayed(Duration(milliseconds: 2500), () {
            if (!mounted) {
              return;
            }

            refreshLogMessages();
          });
        }
      } else {
        if (!mounted) {
          return;
        }

        Future.delayed(Duration(milliseconds: 2500), () {
          if (!mounted) {
            return;
          }

          app.appLogMessages = [];

          refreshLogMessages();
        });
      }
    });
  }

  Future loadAppServerVersion() async {
    app.serverVersion = await app.galaxyManager.getServerVersion();

    if (app.serverVersion.contains('UNAVAILABLE') || app.serverVersion == ProtocolCodes.FAILURE) {
      Future.delayed(Duration(milliseconds: 2500), () {
        loadAppServerVersion();
      });

      return;
    }

    setState(() {});
  }

  Future loadServerStatus() async {
    String serverStatus = await app.galaxyManager.getServerStatus();

    if (serverStatus.isEmpty || serverStatus == ProtocolCodes.FAILURE || serverStatus.contains('UNAVAILABLE')) {
      Future.delayed(Duration(milliseconds: 2500), () {
        loadServerStatus();
      });

      return;
    }

    if (serverStatus.isNotEmpty) {
      app.properties = {};

      if (serverStatus != ProtocolCodes.FAILURE && serverStatus != 'INTERNET CONNECTION PROBABLY UNAVAILABLE') {
        try {
          dynamic decoded = jsonDecode(serverStatus);
          if (decoded is Map) {
            Map<String, dynamic> map = Map<String, dynamic>.from(decoded);
            for (String key in map.keys) {
              app.properties[key] = JsonUtil.getStringValue(key, map);
            }
          }
        } catch (_) {}
      }
    }

    setState(() {});
  }

  Future attemptLogin() async {
    String lid = loginTfw.text;
    String pw = passwordTfw.text;

    if (Settings.logAccountCreation) {
      print('LOGGING IN:');
      print('LOGINID: ' + lid);
      print('PW: ' + pw);
    }

    if (lid.trim().isEmpty || pw.trim().isEmpty) {
      app.showFlushbarMessage('LOGIN AND PASSWORD ARE REQUIRED');
      return;
    }

    attemptingLogin = true;

    Future.delayed(Duration(milliseconds: 150), () async {
      if (!mounted) {
        return;
      }

      SectorumUser user = await Server.attemptLogin(lid, pw);
      app.user = user;
      app.activeUserID = user.userID;

      attemptingLogin = false;

      if (app.galaxyManager.galaxyNames.isEmpty) {
        app.galaxyManager.getGalaxyNames();
        checkGalaxyProgress();
      }

      if (user.isValid) {
        Settings.saveSession(user.sessionGUID);
        loadHostingStatus();
        setState(() {});

        if (user.userLogonMessage.isNotEmpty) {
          Future.delayed(Duration(milliseconds: 150), () {
            app.showSimpleDialog('LOST TRANSMISSION', user.userLogonMessage, ['OK'], (_) {});
          });
        }
      } else {
        setState(() {});
        showFlushbarMessage('INVALID CREDENTIALS.');
      }
    });
  }

  Future logOut() async {
    app.user = SectorumUser();
    app.activeUserID = 0;

    _loadedHostingStatusOnce = false;
    hostingStatus = null;
    billingStatus = null;
    checkoutPollTimer?.cancel();
    isConfirmingPayment = false;
    Settings.clearSession();

    if (kIsWeb && _googleClientId.isNotEmpty) {
      try {
        await _googleSignIn.signOut();
      } catch (_) {
        // The Sectorum session is already cleared; Google cleanup is best effort.
      }
    }

    setState(() {});
  }

  Future attemptLoginIDChange() async {
    String newLoginID = loginTfw.text;
    String sa = securityAnswerTfw.text;

    if (newLoginID.trim().isEmpty || sa.trim().isEmpty) {
      app.showFlushbarMessage('NEW LOGIN ID AND SECURITY QUESTION RESPONSE ARE REQUIRED');
      return;
    }

    newLoginID = newLoginID.trim();
    sa = sa.trim().toLowerCase();

    changingLoginID = true;

    if (Settings.logAccountCreation) {
      print('CHANGE LOGIN ID:');
      print('OLD LOGINID: ' + app.user.loginID);
      print('NEW LOGINID: ' + newLoginID);
    }

    Future.delayed(Duration(milliseconds: 150), () async {
      if (!mounted) {
        return;
      }

      app.galaxyManager.changeLoginID(app.user.loginID, sa, newLoginID, (result) {
        if (result == ProtocolCodes.SUCCESS) {
          app.showFlushbarMessage('LOGIN ID CHANGED!');
          app.user.loginID = newLoginID;
          changeLoginIDMode = false;
        } else {
          app.showFlushbarMessage('CANNOT RESET LOGIN ID.');
        }

        changingLoginID = false;

        if (!mounted) {
          return;
        }

        setState(() {});
      });
    });

    setState(() {});
  }

  Future attemptResetPassword() async {
    String pw = passwordTfw.text;
    String sa = securityAnswerTfw.text;

    if (pw.trim().isEmpty || sa.trim().isEmpty) {
      app.showFlushbarMessage('NEW PASSWORD AND SECURITY QUESTION RESPONSE ARE REQUIRED');
      return;
    }

    pw = pw.trim();
    sa = sa.trim().toLowerCase();

    if (Settings.logAccountCreation) {
      print('RESET PASSWORD:');
      print('PW: ' + pw);
      print('SA:' + sa);
    }

    resettingPassword = true;

    Future.delayed(Duration(milliseconds: 150), () async {
      if (!mounted) {
        return;
      }

      app.galaxyManager.resetPassword(app.user.loginID, sa, pw, (result) {
        if (!mounted) {
          return;
        }

        if (result == ProtocolCodes.SUCCESS) {
          app.showFlushbarMessage('PASSWORD CHANGED!');
          resetPasswordMode = false;
        } else {
          app.showFlushbarMessage('CANNOT RESET PASSWORD.');
        }

        resettingPassword = false;

        setState(() {});
      });
    });

    if (!mounted) {
      return;
    }

    setState(() {});
  }

  Future attemptAccountCreation() async {
    String lid = loginTfw.text;
    String pw = passwordTfw.text;
    String sq = securityQuestionTfw.text;
    String sa = securityAnswerTfw.text;
    String email = emailTfw.text;

    if (Settings.logAccountCreation) {
      print('CREATING ACCOUNT:');
      print('LOGINID: ' + lid);
      print('PW: ' + pw);
      print('EMAIL: ' + email);
    }

    if (lid.trim().isEmpty || pw.trim().isEmpty) {
      app.showFlushbarMessage('LOGIN AND PASSWORD ARE REQUIRED');
      return;
    }

    // Sanitize login ID: remove spaces and special characters, lowercase only letters and numbers
    lid = lid.toLowerCase().replaceAll(RegExp(r'[^a-z0-9]'), '');
    
    if (lid.isEmpty) {
      app.showFlushbarMessage('LOGIN ID MUST CONTAIN LETTERS OR NUMBERS');
      return;
    }
    
    // Update the text field to show the sanitized login ID to the user
    loginTfw.updateText(lid);
    
    pw = pw.trim();

    if (sq.trim().isEmpty || sa.trim().isEmpty) {
      app.showFlushbarMessage('SECURITY QUESTION AND ANSWER ARE REQUIRED');
      return;
    }

    if (email.trim().isEmpty || !email.contains('@')) {
      app.showFlushbarMessage('VALID EMAIL ADDRESS IS REQUIRED');
      return;
    }

    sq = sq.trim();
    sa = sa.trim().toLowerCase();
    email = email.trim().toLowerCase();

    attemptingAccountCreation = true;

    Future.delayed(Duration(milliseconds: 150), () async {
      if (!mounted) {
        return;
      }

      String result = await Server.createAccountWithEmail(lid, pw, sq, sa, '', email);

      if (!mounted) {
        return;
      }

      if (result == ProtocolCodes.VERIFICATION_EMAIL_SENT) {
        app.showSimpleMessageDialog('ACCOUNT CREATED', 'VERIFICATION EMAIL SENT! CHECK YOUR INBOX AND SPAM FOLDER.');
        createAccountMode = false;
        // Clear the form
        loginTfw.updateText('');
        passwordTfw.updateText('');
        securityQuestionTfw.updateText('');
        securityAnswerTfw.updateText('');
        emailTfw.updateText('');
      } else if (result == 'EMAIL ALREADY IN USE. FORGOT PASSWORD?') {
        app.showFlushbarMessage('EMAIL ALREADY IN USE. TRY FORGOT PASSWORD.');
      } else if (result == 'LOGIN ALREADY EXISTS') {
        app.showFlushbarMessage('LOGIN ALREADY EXISTS.');
      } else {
        // Try to parse as user JSON (backward compatibility if email not required)
        try {
          SectorumUser user = SectorumUser.fromJsonString(result);
          if (user.isValid) {
            app.user = user;
            app.activeUserID = user.userID;
            createAccountMode = false;

            if (app.galaxyManager.galaxyNames.isEmpty) {
              app.galaxyManager.getGalaxyNames();
              checkGalaxyProgress();
            }
          } else {
            app.showFlushbarMessage('ACCOUNT CREATION FAILED.');
          }
        } catch (e) {
          app.showFlushbarMessage('ACCOUNT CREATION FAILED.');
        }
      }

      setState(() {});

      attemptingAccountCreation = false;
    });
  }

  Future forgotPasswordLoginIDNext() async {
    String lid = loginTfw.text;

    if (lid.trim().isEmpty) {
      app.showFlushbarMessage('LOGIN ID IS REQUIRED');
      return;
    }

    retrievingInfo = true;

    Future.delayed(Duration(milliseconds: 150), () async {
      if (!mounted) {
        return;
      }

      String data = await app.galaxyManager.getSeedAndSecurityQuestionForLoginID(lid.toLowerCase());

      if (!mounted) {
        return;
      }

      if (data.isEmpty || data == ProtocolCodes.FAILURE) {
        app.showFlushbarMessage('INVALID CREDENTIALS.');
        retrievingInfo = false;
        setState(() {});
        return;
      }

      forgotPasswordLoginID = lid.trim();
      forgotPasswordSeed = '';
      forgotPasswordSecurityQuestion = data.split(Constants.TW_SEPARATOR)[0];
      
      bool hasEmail = false;
      if (data.split(Constants.TW_SEPARATOR).length > 1) {
          hasEmail = data.split(Constants.TW_SEPARATOR)[1] == ProtocolCodes.SUCCESS;
      }

      forgotPasswordStep = 'securityquestion';
      retrievingInfo = false;
      
      if (hasEmail) {
         // Show dialog offering email reset
         app.showSimpleDialog(
            'RESET OPTIONS', 
            'This account has a verified email address on file. Would you like to send a password reset link to your email?', 
            ['YES, SEND EMAIL', 'NO, USE SECURITY QUESTION'], 
            (btn) {
                if (btn == 'YES, SEND EMAIL') {
                    requestPasswordResetEmail(lid);
                } else {
                    // Do nothing, just stay on security question screen which is already set
                    setState(() {});
                }
            }
         );
      }
      
      setState(() {});
    });

    setState(() {});
  }

  Future requestPasswordResetEmail(String loginID) async {
      app.showBanner('SENDING EMAIL...');
      
      app.galaxyManager.requestPasswordResetEmail(loginID, (result) {
          app.clearBanner();
          if (result == ProtocolCodes.SUCCESS) {
              app.showSimpleMessageDialog('EMAIL SENT', 'A password reset link has been sent to your email address. Please check your inbox (and spam folder).');
              forgotPasswordMode = false;
              forgotPasswordStep = 'loginid';
          } else {
              app.showFlushbarMessage('FAILED TO SEND EMAIL.');
          }
          setState(() {});
      });
  }

  Future forgotPasswordSecurityQuestionNext() async {
    String sa = securityAnswerTfw.text;

    if (sa.trim().isEmpty) {
      app.showFlushbarMessage('SECURITY QUESTION RESPONSE IS REQUIRED');
      return;
    }

    sa = sa.trim().toLowerCase();

    retrievingInfo = true;

    Future.delayed(Duration(milliseconds: 150), () async {
      if (!mounted) {
        return;
      }

      String result = await app.galaxyManager.validateSecurityQuestionResponseForLoginID(forgotPasswordLoginID.toLowerCase(), sa);

      if (!mounted) {
        return;
      }

      if (result == ProtocolCodes.SUCCESS) {
        forgotPasswordSecurityResponse = sa;
        forgotPasswordStep = 'newpasswordentry';
        forgottenPasswordResetTfw = TextFieldWidget(
          defaultText: '',
          hintText: '[PASSWORD]',
          password: true,
          maxLength: 100,
          textStyle: _authInputTextStyle,
          onSubmitText: (value) {
            if (value.isNotEmpty) {
              if (createAccountMode) {
                securityQuestionTfw.requestFocus();
              } else if (forgotPasswordMode) {
                forgotPasswordUpdatePasswordNext();
              } else if (resetPasswordMode) {
              } else if (changeLoginIDMode) {
              } else {
                attemptLogin();
              }
            }
          },
        );
        forgottenPasswordResetTfw.text = '';
        forgottenPasswordResetTfw.updateText('');
        forgottenPasswordResetTfw.requestFocus();
      } else {
        app.showFlushbarMessage('INVALID CHALLENGE QUESTION RESPONSE');
      }

      retrievingInfo = false;

      setState(() {});
    });

    setState(() {});
  }

  Future forgotPasswordUpdatePasswordNext() async {
    String pw = forgottenPasswordResetTfw.text;

    if (pw.trim().isEmpty) {
      app.showFlushbarMessage('PASSWORD IS REQUIRED.');
      return;
    }

    pw = pw.trim();

    resettingPassword = true;

    Future.delayed(Duration(milliseconds: 150), () async {
      app.galaxyManager.resetForgottenPassword(forgotPasswordLoginID.toLowerCase(), forgotPasswordSecurityResponse, pw, (result) {
        if (result == ProtocolCodes.SUCCESS) {
          app.showFlushbarMessage('PASSWORD CHANGED! YOU CAN NOW TRY LOGGING IN AGAIN.');
          forgotPasswordMode = false;
          forgotPasswordStep = 'loginid';
          forgotPasswordSeed = '';
          forgotPasswordLoginID = '';
          forgotPasswordSecurityQuestion = '';
          forgotPasswordSecurityResponse = '';
        } else {
          app.showFlushbarMessage('CANNOT RESET PASSWORD.');
        }

        resettingPassword = false;
        retrievingInfo = false;

        app.clearBanner();
      });
    });

    app.showBanner('RESETTING PASSWORD...');
  }

  List<Widget> getGalaxyWidgetHeader() {
    List<Widget> widgets = [];

    widgets.add(
      Container(
        color: Colors.black38,
        child: Row(
          mainAxisAlignment: MainAxisAlignment.start,
          children: [
            Container(
              width: app.standardPadding * 3,
              height: app.standardPadding * 3,
              child: Text('#', textAlign: TextAlign.left, style: TextStyles.TEXT_MEDIUM),
            ),
            if (app.landscapeDisplay) SizedBox(width: app.standardPadding),
            Expanded(
              child: Container(
                width: app.standardPadding * 25,
                height: app.standardPadding * 3,
                child: Text(
                  app.portraitDisplay ? 'GALAXY' : 'GALAXY NAME',
                  textAlign: TextAlign.left,
                  style: TextStyles.TEXT_MEDIUM,
                ),
              ),
            ),
            if (app.landscapeDisplay) SizedBox(width: app.standardPadding),
            if (app.landscapeDisplay)
              Container(
                width: app.standardPadding * 5,
                height: app.standardPadding * 3,
                child: Text('AGE', textAlign: TextAlign.left, style: TextStyles.TEXT_MEDIUM),
              ),
            if (app.landscapeDisplay) SizedBox(width: app.standardPadding),
            if (app.landscapeDisplay)
              Container(
                width: app.standardPadding * 12,
                height: app.standardPadding * 3,
                child: Text('PLAYERS', textAlign: TextAlign.left, style: TextStyles.TEXT_MEDIUM),
              ),
            // leave room for 2 blank buttons
            if (app.activeUserID > 0)
              Container(
                width: app.portraitDisplay ? app.standardPadding * 8 : app.standardPadding * 12,
                height: app.standardPadding * 3,
                margin: EdgeInsets.only(left: app.standardPadding),
              ),
            if (app.activeUserID > 0 && app.user.isAdmin)
              Container(
                width: app.standardPadding * 12,
                height: app.standardPadding * 3,
                margin: EdgeInsets.only(left: app.standardPadding),
              ),
          ],
        ),
      ),
    );

    return widgets;
  }

  List<Widget> getGalaxyWidgetRow(int galaxyNumber, Galaxy galaxy, bool loggedOutMode) {
    List<Widget> widgets = [];

    widgets.add(
      Container(
        color: galaxyNumber.isOdd ? Colors.black12 : Colors.black12,
        child: Column(
          children: [
            Row(
              mainAxisAlignment: MainAxisAlignment.start,
              children: [
                Container(
                  width: app.standardPadding * 3,
                  height: app.standardPadding * 3,
                  child: Text(galaxyNumber.toString() + '.', textAlign: TextAlign.left, style: TextStyles.TEXT_MEDIUM),
                ),
                if (app.landscapeDisplay) SizedBox(width: app.standardPadding),
                Expanded(
                  child: Container(
                    width: app.standardPadding * 25,
                    height: app.standardPadding * 3,
                    child: Row(
                      children: [
                        Flexible(child: Text(galaxy.galaxyName.toUpperCase() + (galaxy.privateGame ? '(🔑)' : ''), textAlign: TextAlign.left, overflow: TextOverflow.ellipsis, style: TextStyles.TEXT_MEDIUM)),
                        SizedBox(width: app.standardPadding * .5),
                        Container(
                          padding: EdgeInsets.symmetric(horizontal: app.standardPadding * .5, vertical: app.standardPadding * .15),
                          decoration: BoxDecoration(
                            color: galaxy.pvpEnabled ? Colors.redAccent.withOpacity(.25) : Colors.greenAccent.withOpacity(.25),
                            border: Border.all(color: galaxy.pvpEnabled ? Colors.redAccent : Colors.greenAccent, width: 1),
                            borderRadius: BorderRadius.circular(app.standardPadding * .25),
                          ),
                          child: Text(galaxy.pvpEnabled ? 'PvP' : 'PvE', style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: galaxy.pvpEnabled ? Colors.redAccent : Colors.greenAccent)),
                        ),
                        if (galaxy.isPrivateHosted) SizedBox(width: app.standardPadding * .5),
                        if (galaxy.isPrivateHosted)
                          Container(
                            padding: EdgeInsets.symmetric(horizontal: app.standardPadding * .5, vertical: app.standardPadding * .15),
                            decoration: BoxDecoration(
                              color: Colors.purpleAccent.withOpacity(.25),
                              border: Border.all(color: Colors.purpleAccent, width: 1),
                              borderRadius: BorderRadius.circular(app.standardPadding * .25),
                            ),
                            child: Text('HOSTED BY: ' + galaxy.ownerUsername.toUpperCase(), style: TextStyles.DISPLAY_TEXT_XXSMALL.copyWith(color: Colors.purpleAccent)),
                          ),
                      ],
                    ),
                  ),
                ),
                if (app.landscapeDisplay) SizedBox(width: app.standardPadding),
                if (app.landscapeDisplay)
                  Container(
                    width: app.standardPadding * 5,
                    height: app.standardPadding * 3,
                    child: Text(galaxy.age.floor().toString() + 'D', textAlign: TextAlign.left, style: TextStyles.TEXT_MEDIUM),
                  ),
                if (app.landscapeDisplay) SizedBox(width: app.standardPadding),
                if (app.landscapeDisplay)
                  Container(
                    width: app.standardPadding * 12,
                    height: app.standardPadding * 3,
                    child: Text(galaxy.totalPlayers.toString() + '/500', textAlign: TextAlign.left, style: TextStyles.TEXT_MEDIUM),
                  ),
                if (app.activeUserID > 0 && galaxy.bigBangComplete)
                  Container(
                    width: app.portraitDisplay ? app.standardPadding * 8 : app.standardPadding * 12,
                    height: app.standardPadding * 3,
                    //color: Colors.red,
                    margin: EdgeInsets.only(left: app.standardPadding),
                    alignment: Alignment.centerRight,
                    child: AppButtonWidget(
                      galaxy.lockedForBilling
                          ? 'LOCKED FOR BILLING'
                          : galaxy.locked
                              ? 'LOCKED'
                              : galaxy.closed
                                  ? 'CLOSED'
                                  : app.user.galaxies.contains(galaxy.galaxyID * -1)
                                      ? 'DEAD'
                                      : app.user.galaxies.contains(galaxy.galaxyID)
                                          ? 'LAUNCH'
                                          : (app.galaxyManager.joiningGalaxy
                                              ? 'JOINING...'
                                              : galaxy.readyForJoin
                                                  ? (galaxy.privateGame ? 'PASSWORD' : 'JOIN NOW!')
                                                  : (app.user.isAdmin ? 'ACTIVATE' : 'CLOSED')),
                      width: app.narrowButtonWidth,
                      height: app.narrowButtonHeight,
                      disabled: galaxy.lockedForBilling || app.galaxyManager.joiningGalaxy || (!galaxy.readyForJoin && !app.user.isAdmin) || (app.user.galaxies.contains(galaxy.galaxyID * -1) && !app.user.isAdmin) || (app.versionMismatch && !app.user.isAdmin),
                      disabledClickMsg: galaxy.lockedForBilling
                          ? 'THIS GALAXY IS LOCKED DUE TO BILLING ISSUES. THE HOST MUST REACTIVATE IT.'
                          : (app.versionMismatch && !app.user.isAdmin)
                              ? 'CLIENT VERSION MISMATCH. LOG OUT. CLEAR YOUR CACHE. AND REFRESH'
                              : galaxy.locked
                                  ? 'GALAXY IS TEMPORARILY CLOSED TO NEW LOGINS (MAINTENANCE IS ABOUT TO START)'
                                  : galaxy.closed
                                      ? 'GALAXY IS TEMPORARILY CLOSED FOR MAINTENANCE'
                                      : app.galaxyManager.joiningGalaxy
                                          ? 'JOIN IN PROGRESS'
                                          : (galaxy.bigBangComplete && !galaxy.readyForJoin)
                                              ? 'GALAXY IS NOT OPEN FOR JOINING YET'
                                              : app.user.galaxies.contains(galaxy.galaxyID * -1)
                                                  ? 'YOU WERE KILLED. YOU CANNOT RETURN TO THIS GALAXY UNTIL AFTER THE NEXT EXTURN.'
                                                  : '',
                      clickFn: () {
                        if (galaxy.lockedForBilling || galaxy.locked || galaxy.closed) {
                          return;
                        }

                        if (app.user.galaxies.contains(galaxy.galaxyID * -1)) {
                          // player is dead
                          if (app.user.isAdmin) {
                            app.galaxyManager.revivePlayer(galaxy.galaxyID, 0, (result) {
                              int idx = app.user.galaxies.indexOf(galaxy.galaxyID * -1);
                              if (idx >= 0) {
                                app.user.galaxies[idx] = galaxy.galaxyID;
                              }
                              app.galaxyManager.loadingGalaxies = true;
                              app.galaxyManager.galaxyNames.clear();
                              app.galaxyManager.getGalaxyNames();
                              checkGalaxyProgress();
                              setState(() {});
                            });
                          } else {
                            app.showFlushbarMessage('YOU WERE KILLED. YOU CANNOT RETURN TO THIS GALAXY UNTIL AFTER THE NEXT EXTURN.');
                          }
                          return;
                        }

                        if (galaxy.active && galaxy.bigBangComplete) {
                          if (app.user.galaxies.contains(galaxy.galaxyID)) {
                            launchGalaxy(galaxy.galaxyID, galaxy.dataVersion);
                          } else {
                            if (galaxy.readyForJoin) {
                              if (galaxy.privateGame && !app.user.isSuperAdmin) {
                                app.showTextEntryDialog('ENTER PASSWORD:', '', true, (btn, val) {
                                  if (btn == 'DONE') {
                                    val = FunEncryption.doFunEncrypt(val.trim(), galaxy.galaxyID.toString());
                                    app.galaxyManager.validateGalaxyPassword(galaxy.galaxyID, val.trim(), (result) {
                                      if (result == ProtocolCodes.SUCCESS) {
                                        joinGalaxy(galaxy.galaxyID, val.trim());
                                      } else if (result == ProtocolCodes.PASSWORD_LOCKED_OUT) {
                                        app.showFlushbarMessage('TOO MANY ATTEMPTS. TRY AGAIN IN 5 MINUTES.');
                                      } else {
                                        app.showFlushbarMessage('INVALID PASSWORD');
                                      }
                                    });
                                  }
                                }, maxLength: 100, useDialog2: false, passwordMode: true);
                              } else {
                                joinGalaxy(galaxy.galaxyID);
                              }
                            } else if (app.user.isAdmin) {
                              app.galaxyManager.activateGalaxy(galaxy.galaxyID, () {
                                if (!mounted) {
                                  return;
                                }

                                checkGalaxyProgress();
                              });
                            }
                          }
                        }
                      },
                    ),
                  ),
                // Beta React client button - only shown when the user would see "LAUNCH"
                if (app.activeUserID > 0 && galaxy.bigBangComplete && app.user.galaxies.contains(galaxy.galaxyID) && !galaxy.lockedForBilling && !galaxy.locked && !galaxy.closed)
                  Container(
                    height: app.standardPadding * 3,
                    margin: EdgeInsets.only(left: app.standardPadding * 0.5),
                    alignment: Alignment.centerRight,
                    child: AppButtonWidget(
                      'LAUNCH NEW',
                      width: app.narrowButtonWidth,
                      height: app.narrowButtonHeight,
                      clickFn: () {
                        app.showSimpleDialog(
                          'BETA REACT CLIENT',
                          'WARNING: THIS IS THE NEW BETA CLIENT AND MAY HAVE BUGS OR MISSING FEATURES.\n\nDO NOT USE BOTH CLIENTS AT THE SAME TIME IN SEPARATE WINDOWS OR TABS.\n\nYOU WILL BE LOGGED OUT OF THIS CLIENT AUTOMATICALLY.\n\nPLEASE REPORT ANY ISSUES OR FEEDBACK ON DISCORD!\n\nLAUNCH THE NEW CLIENT?',
                          ['LAUNCH', 'CANCEL'],
                          (btn) {
                            if (btn == 'LAUNCH') {
                              launchUrlString('https://game.sectorum.net/');
                              logOut();
                            }
                          },
                          type: 'largeLandscapeDialog',
                        );
                      },
                    ),
                  ),
                if (app.activeUserID > 0 && !galaxy.bigBangComplete && !app.user.isAdmin)
                  Container(
                    width: app.portraitDisplay ? app.standardPadding * 8 : app.standardPadding * 12,
                    height: app.standardPadding * 3,
                    //color: Colors.red,
                    margin: EdgeInsets.only(left: app.standardPadding),
                    alignment: Alignment.centerRight,
                    child: AppButtonWidget(
                      'JOIN',
                      width: app.narrowButtonWidth,
                      height: app.narrowButtonHeight,
                      disabled: true,
                      disabledClickMsg: 'THIS GALAXY IS NOT YET READY FOR JOINING',
                      clickFn: () {},
                    ),
                  ),
                if (app.activeUserID > 0 && app.user.isAdmin && !galaxy.bigBangComplete)
                  Container(
                    width: app.portraitDisplay ? app.standardPadding * 8 : app.standardPadding * 12,
                    height: app.standardPadding * 3,
                    margin: EdgeInsets.only(left: app.standardPadding),
                    alignment: Alignment.centerRight,
                    child: AppButtonWidget(
                      app.galaxyManager.runningBigBang && app.galaxyManager.runningProcessArg == galaxy.galaxyID ? 'BANGING' : 'BIG BANG',
                      width: app.narrowButtonWidth,
                      height: app.narrowButtonHeight,
                      disabled: app.galaxyManager.runningBigBang,
                      clickFn: () {
                        runBigBang(galaxy.galaxyID);
                      },
                    ),
                  ),
                if (app.activeUserID > 0 && app.user.isAdmin)
                  Container(
                    width: app.portraitDisplay ? app.standardPadding * 8 : app.standardPadding * 12,
                    height: app.standardPadding * 3,
                    margin: EdgeInsets.only(left: app.standardPadding),
                    //color: Colors.red,
                    alignment: Alignment.centerRight,
                    child: AppButtonWidget(
                      'CONFIGURE',
                      width: app.narrowButtonWidth,
                      height: app.narrowButtonHeight,
                      margin: EdgeInsets.only(left: app.standardPadding),
                      disabled: app.galaxyManager.runningBigBang,
                      clickFn: () {
                        if (!app.galaxyManager.runningBigBang) {
                          if (!mounted) {
                            return;
                          }

                          editingGalaxyID = galaxy.galaxyID;
                          setState(() {});
                        }
                      },
                    ),
                  ),
              ],
            ),
            Container(
              padding: EdgeInsets.all(1),
              decoration: BoxDecoration(
                color: Colors.black12,
                border: Border(bottom: BorderSide(width: 1.0, color: Colors.white54)),
              ),
              child: Row(
                mainAxisAlignment: MainAxisAlignment.start,
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Flexible(
                      child: RichText(
                          text: TextSpan(children: [
                    TextSpan(text: 'PORT COUNT: ', style: TextStyles.DISPLAY_TEXT_XSMALL),
                    TextSpan(text: galaxy.parsedGameStats.portCount.toString() + ' / ' + TextStyles.MONEY_FORMATTER.format(galaxy.parsedGameStats.portMoneyCount), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.yellow)),
                    TextSpan(text: ' PLANETS: ', style: TextStyles.DISPLAY_TEXT_XSMALL),
                    TextSpan(text: galaxy.parsedGameStats.planetCount.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.yellow)),
                    TextSpan(text: ' CITADELS: ', style: TextStyles.DISPLAY_TEXT_XSMALL),
                    TextSpan(text: galaxy.parsedGameStats.numberWithCitadels.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.yellow)),
                    TextSpan(text: ' PLAYERS: ', style: TextStyles.DISPLAY_TEXT_XSMALL),
                    TextSpan(text: galaxy.parsedGameStats.numberOfPlayers.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.yellow)),
                    TextSpan(text: ' EVIL PLAYERS: ', style: TextStyles.DISPLAY_TEXT_XSMALL),
                    TextSpan(text: galaxy.parsedGameStats.numberOfEvilPlayers.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.red)),
                    TextSpan(text: ' ALIENS: ', style: TextStyles.DISPLAY_TEXT_XSMALL),
                    TextSpan(text: galaxy.parsedGameStats.numberOfAliens.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.yellow)),
                    TextSpan(text: ' EVIL ALIENS: ', style: TextStyles.DISPLAY_TEXT_XSMALL),
                    TextSpan(text: galaxy.parsedGameStats.numberOfEvilAliens.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.red)),
                    TextSpan(text: ' TROPHIES: ', style: TextStyles.DISPLAY_TEXT_XSMALL),
                    TextSpan(text: galaxy.parsedGameStats.numberOfAchievements.toString() + ' / ' + galaxy.maxAchievements.toString(), style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.yellow)),
                  ]))),
                ],
              ),
            ),
            if (galaxy.description.isNotEmpty)
              Container(
                color: Colors.black12,
                padding: EdgeInsets.all(app.standardPadding),
                child: Row(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Flexible(child: Text(galaxy.description, style: TextStyles.DISPLAY_TEXT_SMALL)),
                  ],
                ),
              ),
          ],
        ),
      ),
    );

    return widgets;
  }

  List<Widget> getGalaxyWidgets(bool loggedOutMode) {
    List<Widget> widgets = [];

    int galaxyNumber = 0;

    if (!app.galaxyManager.loadingGalaxies) {
      for (Galaxy galaxy in app.galaxyManager.galaxyNames) {
        if (widgets.isEmpty) {
          widgets.addAll(getGalaxyWidgetHeader());
          widgets.add(SizedBox(height: app.standardPadding));
        }

        galaxyNumber++;

        widgets.add(SizedBox(height: app.standardPadding));
        widgets.addAll(getGalaxyWidgetRow(galaxyNumber, galaxy, loggedOutMode));
        widgets.add(SizedBox(height: app.standardPadding));
      }

      if (widgets.isEmpty) {
        widgets.add(
          Text(
            'NO GALAXIES FOUND!',
            style: TextStyles.TEXT_XL,
            textAlign: TextAlign.center,
          ),
        );
      }
    } else {
      widgets.add(
        Text(
          'LOADING GALAXIES...',
          style: TextStyles.TEXT_XL,
          textAlign: TextAlign.center,
        ),
      );
    }

    return widgets;
  }

  List<Widget> getAdminWidgets() {
    List<Widget> widgets = [];

    widgets.add(AppButtonWidget(
      app.galaxyManager.creatingGalaxy ? 'GENERATING...' : 'CREATE GALAXY',
      width: app.standardButtonWidth,
      height: app.standardButtonHeight,
      disabled: app.galaxyManager.creatingGalaxy,
      clickFn: createGalaxy,
    ));

    widgets.add(SizedBox(height: app.standardPadding * 2));

    widgets.add(AppButtonWidget(
      'RESET SERVER CACHE',
      width: app.standardButtonWidth,
      height: app.standardButtonHeight,
      disabled: app.galaxyManager.creatingGalaxy,
      clickFn: resetServerCache,
    ));

    return widgets;
  }

  Future createGalaxy() async {
    if (app.galaxyManager.creatingGalaxy) {
      return;
    }

    app.galaxyManager.createGalaxy();
    setState(() {});

    Future.delayed(const Duration(milliseconds: 1000), () {
      if (!mounted) {
        return;
      }

      checkGalaxyProgress();
    });
  }

  Future resetServerCache() async {
    await Server.resetServerCache();

    showFlushbarMessage('SERVER CACHE REFRESHED');

    Future.delayed(Duration(milliseconds: 500), () {
      app.sendLogOutMessage();
    });
  }

  Future runBigBang(int galaxyID) async {
    app.galaxyManager.runBigBang(galaxyID, () {
      if (!mounted) {
        return;
      }

      checkGalaxyProgress();
    });
    setState(() {});
  }

  Future resetGalaxy(int galaxyID) async {
    app.galaxyManager.resetGalaxy(galaxyID, () {
      if (!mounted) {
        return;
      }
      showFlushbarMessage('RESET COMPLETE.');
    });
    setState(() {});

    Future.delayed(const Duration(milliseconds: 1000), () {
      checkGalaxyProgress();
    });
  }

  Future launchGalaxy(int galaxyID, int activeGalaxyDataVersion) async {
    if (app.versionMismatch && !app.user.isAdmin) {
      app.showFlushbarMessage('CLIENT VERSION MISMATCH. LOG OUT. CLEAR YOUR CACHE. AND REFRESH.');
      return;
    }

    app.game = SectorumGame();
    app.game.activeGalaxyID = galaxyID;
    app.game.activeGalaxyDataVersion = activeGalaxyDataVersion;

    app.game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.playerLaunchedGalaxy(galaxyID, (result) {
        app.game.actionInProgress = false;

        Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (BuildContext context) => const GameScreen()));
        app.clearBanner();
      });
    });

    app.showBanner('LAUNCHING GALAXY...');
  }

  Future<String> promptForNewShipName(String playerName) async {
    Completer<String> shipNameCompleter = Completer();

    void askForShipName() {
      String presetName = '';
      if (app.user.loginID == 'chuck') {
        presetName = 'Spaceball One';
      }
      app.showTextEntryDialog('ENTER YOUR NEW SHIP NAME:', presetName.isNotEmpty ? presetName : NameUtil.getShipName(), false, (btn, val) {
        if (btn == 'DONE' && val.isNotEmpty) {
          // Regular expression to match special characters and replace them with an empty string
          RegExp specialChars = RegExp(r'[!@#$%^&*(),.?":{}|<>]');
          String sanitizedVal = val.trim().replaceAll(specialChars, '');

          // Proceed after removing special characters
          app.showSimpleDialog('CONFIRM SHIP NAME', playerName + ' is piloting the ' + sanitizedVal + '?', ['GREAT', 'TRY AGAIN'], (confirmationBtn) {
            if (confirmationBtn == 'GREAT') {
              shipNameCompleter.complete(sanitizedVal);
            } else {
              askForShipName(); // Re-prompt if "TRY AGAIN" is selected
            }
          });
        } else if (btn == 'CANCEL') {
          return '__CANCEL__';
        } else {
          askForShipName(); // Re-prompt if no name is entered or button other than 'DONE' is pressed
        }
      }, maxLength: 25, useDialog2: false, passwordMode: false);
    }

    askForShipName();
    return await shipNameCompleter.future; // Wait and return the ship name once it's set
  }

  Future<String> promptForNewPlayerName() async {
    Completer<String> playerNameCompleter = Completer();

    void askForPlayerName() {
      String presetName = '';
      if (app.user.loginID == 'chuck') {
        presetName = 'Dark Helmet';
      }
      app.showTextEntryDialog('ENTER YOUR NEW PLAYER NAME:', presetName.isNotEmpty ? presetName : NameUtil.getRandomName(), false, (btn, val) {
        if (btn == 'DONE' && val.isNotEmpty) {
          String sanitizedVal = val.trim().replaceAll(RegExp(r'[!@#$%^&*(),.?":{}|<>]'), '');

          // Add an exclusion for 'chuck'
          if ((sanitizedVal.toLowerCase().startsWith('alien') ||
              sanitizedVal.toLowerCase().startsWith('pirate') ||
              sanitizedVal.toLowerCase().startsWith('police') ||
              sanitizedVal.toLowerCase().startsWith('lenny') ||
              (sanitizedVal.toLowerCase().startsWith('dark helmet') && app.user.loginID != 'chuck'))) {
            app.showFlushbarMessage('RESTRICTED NAME. PLEASE CHOOSE ANOTHER.');
            askForPlayerName();
          } else {
            app.showSimpleDialog('CONFIRM PLAYER NAME', 'YOU WILL BE KNOWN AS \n"' + sanitizedVal + '"', ['PERFECT', 'NOPE'], (confirmationBtn) {
              if (confirmationBtn == 'PERFECT') {
                playerNameCompleter.complete(sanitizedVal);
              } else {
                askForPlayerName(); // Re-prompt if "NOPE" is selected or for entering a new name
              }
            });
          }
        } else if (btn == 'CANCEL') {
          return '__CANCEL__';
        } else {
          askForPlayerName();
        }
      }, maxLength: 25, useDialog2: false, passwordMode: false);
    }

    askForPlayerName();
    return await playerNameCompleter.future; // Wait and return the player name once it's set
  }

  Future joinGalaxy(int galaxyID, [String password = '']) async {
    String playerName = await promptForNewPlayerName();

    if (playerName == '__CANCEL__') {
      return;
    }

    String shipName = await promptForNewShipName(playerName);

    if (shipName == '__CANCEL__') {
      return;
    }

    Completer<String> originStoryCompleter = Completer();
    app.showCustomWidgetDialog(
      OriginStorySelectionDialog((storyKey) {
        originStoryCompleter.complete(storyKey);
      }),
      app.stageContentWidth * .85,
      app.stageContentHeight * .9,
    );

    String originStory = await originStoryCompleter.future;

    await app.galaxyManager.joinGalaxy(galaxyID, playerName, shipName, password, originStory, (result) {
      if (!mounted) {
        return;
      }

      if (result == 'SUCCESS') {
        refreshLogMessages(true);
        setState(() {});
        app.showFlushbarMessage('JOIN SUCCESSFUL!');
      } else {
        if (result == 'INVALIDPASSWORD') {
          app.showFlushbarMessage('INVALID PASSWORD');
        } else if (result == 'NAMEINUSE') {
          app.showFlushbarMessage('NAME ALREADY IN USE OR IS RESTRICTED');
        } else {
          app.showFlushbarMessage('UNABLE TO JOIN GALAXY');
        }
      }
    });
  }

  Future checkGalaxyProgress() async {
    if (!mounted) {
      return;
    }

    if (app.galaxyManager.galaxyNames.isEmpty) {
      // check every second to see if the galaxy response is complete
      Future.delayed(const Duration(milliseconds: 1500), () {
        if (!mounted) {
          return;
        }

        checkGalaxyProgress();
      });
    } else {
      // once the galaxies are loaded, we can update the page
      if (!attemptingLogin) {
        // if we are attempting a login, the state will be refreshed when that is done so we don't need to do it twice
        setState(() {});
      }
    }
  }

  Widget getRecentActivityWidget() {
    DateFormat df = DateFormat('MM/dd/yyyy h:mm:ss a');
    final List<GalaxyLog> recentMessages = app.appLogMessages == null
        ? <GalaxyLog>[]
        : List<GalaxyLog>.from(app.appLogMessages!);

    if (recentMessages.isNotEmpty) {
      app.lastAppLogMessageSeen = recentMessages.first.galaxyLogID;
    }

    final List<Widget> activityRows = <Widget>[];
    int rowNumber = 0;
    for (final GalaxyLog log in recentMessages) {
      rowNumber++;
      String activityText;
      try {
        activityText = '${df.format(log.logDate.toLocal())} '
            '(${log.galaxyName}): '
            '${log.message.replaceAll('__QT__', '"')}';
      } catch (error) {
        app.log('Unable to render galaxy log ${log.galaxyLogID}: $error');
        activityText = 'Activity entry unavailable';
      }
      activityRows.add(
        Container(
          padding: EdgeInsets.all(app.standardPadding * .5),
          child: Text(
            activityText,
            style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(
              fontWeight: FontWeight.bold,
              color: rowNumber.isOdd ? Colors.blue : Colors.red,
            ),
          ),
        ),
      );
    }

    return Container(
      width: app.screenWidth * .25,
      height: app.screenHeight * .6,
      decoration: BoxDecoration(
        color: Colors.black26,
        border: Border.all(width: 1.0, color: Colors.white54),
      ),
      padding: EdgeInsets.all(app.standardPadding),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceBetween,
            children: [
              Icon(Icons.refresh,
                  size: TextStyles.LARGE_FONT_SIZE, color: Colors.transparent),
              GestureDetector(
                child: Container(
                  color: Colors.transparent,
                  child: Text('RECENT ACTIVITY',
                      style: TextStyles.TEXT_LARGE_ACCENT),
                ),
              ),
              MouseRegion(
                cursor: SystemMouseCursors.click,
                child: GestureDetector(
                  onTap: () {
                    refreshLogMessages(true);
                  },
                  child: Icon(Icons.refresh,
                      size: TextStyles.LARGE_FONT_SIZE, color: Colors.white),
                ),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding * 2),
          Container(
            width: (app.screenWidth * .25) - (app.standardPadding * 2),
            height: (app.screenHeight * .6) - (app.standardPadding * 9),
            child: SingleChildScrollView(
              child: Container(
                width: (app.screenWidth * .25) - (app.standardPadding * 2),
                height: app.screenHeight * 5,
                child: Column(
                  mainAxisAlignment: MainAxisAlignment.start,
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    if (app.appLogMessages == null)
                      Text('LOADING ACTIVITY...', style: TextStyles.TEXT_SMALL),
                    if (app.appLogMessages != null && recentMessages.isEmpty)
                      Text('NO MESSAGES FOUND.', style: TextStyles.TEXT_SMALL),
                    ...activityRows,
                  ],
                ),
              ),
            ),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    double screenWidth = MediaQuery.of(context).size.width;
    //double screenHeight = MediaQuery.of(context).size.height;

    return Scaffold(
      body: PropertyChangeProvider<Notifier, String>(
        value: app.notifier,
        child: PropertyChangeConsumer<Notifier, String>(
          properties: [Notifier.REBUILD_ALL, Notifier.REBUILD_HOME_SCREEN],
          builder: (context, notifier, properties) {
            return Stack(
              children: [
                Container(
                  decoration: BoxDecoration(
                    image: DecorationImage(
                      image: AssetImage('assets/images/loginbackground.jpg'),
                      fit: app.portraitDisplay ? BoxFit.fitHeight : BoxFit.fill,
                    ),
                  ),
                ),
                if (editingGalaxyID == 0)
                  Positioned(
                    left: -10, //app.standardPadding,
                    top: app.standardPadding,
                    width: app.screenWidth * (app.portraitDisplay ? .5 : .3),
                    height: app.screenWidth * (app.portraitDisplay ? .5 : .3) * (51 / 120),
                    child: Container(
                      width: app.screenWidth * (app.portraitDisplay ? .5 : .3),
                      height: app.screenWidth * (app.portraitDisplay ? .5 : .3) * (51 / 120),
                      padding: EdgeInsets.all(0),
                      decoration: BoxDecoration(
                        //color: Colors.black.withOpacity(.2),
                        borderRadius: BorderRadius.all(Radius.circular(app.standardPadding)),
                      ),
                      child: Center(
                        child: Container(
                          width: (app.screenWidth * (app.portraitDisplay ? .5 : .3)) - (app.standardPadding * 2),
                          height: ((app.screenWidth * (app.portraitDisplay ? .5 : .3)) - (app.standardPadding * 2)) * (51 / 120),
                          child: Image.asset('assets/images/logo.png', fit: BoxFit.fill),
                        ),
                      ),
                    ),
                  ),
                if (editingGalaxyID == 0 && app.platform == Constants.PLATFORM_WINDOWS && SectorumApp.SERVER_URL.contains('sectorum.net'))
                  Positioned(
                    right: 0,
                    top: 0,
                    width: app.screenWidth * 1,
                    height: app.screenHeight * .1,
                    child: Container(
                      width: app.screenWidth * 1,
                      height: app.screenHeight * .1,
                      color: Colors.red,
                      child: Center(
                        child: Row(
                          mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                          children: [
                            Text('PRODUCTION VERSION', style: TextStyles.DISPLAY_TEXT_LARGE),
                            Text('PRODUCTION VERSION', style: TextStyles.DISPLAY_TEXT_LARGE),
                            Text('PRODUCTION VERSION', style: TextStyles.DISPLAY_TEXT_LARGE),
                          ],
                        ),
                      ),
                    ),
                  ),
                if (editingGalaxyID == 0)
                  Positioned(
                    left: app.standardPadding,
                    bottom: app.standardPadding,
                    width: app.screenWidth * .5,
                    height: app.standardPadding * 5,
                    child: Container(
                      width: app.screenWidth * .5,
                      height: app.standardPadding * 5,
                      alignment: Alignment.bottomLeft,
                      child: Row(
                        mainAxisAlignment: MainAxisAlignment.start,
                        children: [
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                String credits = 'DESIGN:\n\nMichael Jacobs\nChuck Culver\nCopyright 2023-' +
                                    DateTime.now().year.toString() +
                                    '\n\n\nPROGRAMMING:\n\nMichael Jacobs\nChuck Culver\n\n\nGAMEPLAY TESTING:\n\nMichael Jacobs\nChuck Culver\nTom Szczygielski\nRowena Koelemeijer\n\n\nART:\n\nCraftpix.net\nFreepik.com\n\n\n';

                                app.showCustomWidgetDialog(
                                    ScrollableCenterContentWidget(
                                      'CREDITS',
                                      credits,
                                      null,
                                      app.displayWidth * .8,
                                      app.stageContentHeight * .8,
                                      'CLOSE',
                                      () {
                                        app.closeDialog();
                                      },
                                      contentTextStyle: TextStyles.DISPLAY_TEXT_MEDIUM,
                                    ),
                                    app.displayWidth * .8,
                                    app.stageContentHeight * .8);
                              },
                              child: Text('CREDITS', textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(decoration: TextDecoration.underline) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(decoration: TextDecoration.underline)),
                            ),
                          ),
                          Text(' / ', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_XSMALL),
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                String attributions =
                                    'Wifi:\n https://www.freepik.com/free-vector/set-erorr-secure-no-wifi-signs_37682303.htm#query=wifi&position=0&from_view=search&track=sph \n Image by juicy_fish on Freepik \n\n Good/Bad Badge:\n https://www.freepik.com/free-ai-image/abstract-glowing-graphics-template-team-versus-team-b-sport-event-generative-ai_43185247.htm#query=sci-fi%20flags&position=39&from_view=search&track=ais \n Image By tohamina \n\n Home screen:\n https://www.freepik.com/free-photo/science-fiction-scene_14541114.htm#page=2&query=space%20battle&position=14&from_view=search&track=ais \n Image by liuzishan on Freepik \n\n Home screen sectorum font:\n https://www.freepik.com/free-psd/galaxy-editable-psd-text-effect-template_18412394.htm#query=sci%20fi%20logo&position=14&from_view=search&track=ais \nImage by rawpixel.com on Freepik \n\n Trade Agreement:\n https://www.freepik.com/free-vector/polygonal-wireframe-handshake-abstract-blue-composition-as-symbol-friendship-business-partnership-vector-illustration_7200955.htm#page=2&query=trade%20agreement&position=30&from_view=search&track=ais \nImage by macrovector on Freepik \n\n Button texture:\n https://www.freepik.com/free-vector/3d-black-techno-abstract-background-overlap-layer_36325405.htm#&position=0&from_view=search&track=ais \nImage by almumtazza on Freepik \n\n Colorful Space Hex:\n https://www.freepik.com/free-photo/ultra-detailed-nebula-abstract-wallpaper-4_39994508.htm#query=space%20images&position=0&from_view=search&track=ais&uuid=befe0bd8-4a64-4db8-b5f7-df7e5f3e9d15 \nImage by Vaynakh</a> on Freepik \n\n Empty Space Hex:\n https://www.freepik.com/free-vector/watercolor-galaxy-background_21449245.htm#page=6&query=space%20images&position=5&from_view=search&track=ais&uuid=0d12eac3-32f8-48c7-9ee0-4a5755b463a2\n Freepik \n\n';

                                app.showCustomWidgetDialog(
                                    ScrollableCenterContentWidget(
                                      'ATTRIBUTIONS',
                                      attributions,
                                      null,
                                      app.displayWidth * .8,
                                      app.stageContentHeight * .8,
                                      'CLOSE',
                                      () {
                                        app.closeDialog();
                                      },
                                      contentTextStyle: TextStyles.DISPLAY_TEXT_MEDIUM,
                                    ),
                                    app.displayWidth * .8,
                                    app.stageContentHeight * .8);
                              },
                              child: Text('ATTRIBUTIONS', textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(decoration: TextDecoration.underline) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(decoration: TextDecoration.underline)),
                            ),
                          ),
                          Text(' / ', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_XSMALL),
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                launchUrlString('https://discord.gg/698xYCbpcd');
                              },
                              child: Text('DISCORD', textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(decoration: TextDecoration.underline) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(decoration: TextDecoration.underline)),
                            ),
                          ),
                          Text(' / ', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_XSMALL),
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                launchUrlString('https://sectorum.net');
                              },
                              child: Text('WEBSITE', textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(decoration: TextDecoration.underline) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(decoration: TextDecoration.underline)),
                            ),
                          ),
                          Text(' / ', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_XSMALL),
                          MouseRegion(
                            cursor: SystemMouseCursors.click,
                            child: GestureDetector(
                              onTap: () {
                                launchUrlString('https://ko-fi.com/dhelmet78');
                              },
                              child: Text('FUEL THE ENGINE', textAlign: TextAlign.left, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(decoration: TextDecoration.underline) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(decoration: TextDecoration.underline)),
                            ),
                          ),
                        ],
                      ),
                    ),
                  ),
                if (editingGalaxyID == 0)
                  Positioned(
                    right: app.standardPadding,
                    bottom: app.standardPadding,
                    width: app.screenWidth * .5,
                    height: app.standardPadding * 5,
                    child: Container(
                      width: app.screenWidth * .25,
                      height: app.standardPadding * 5,
                      alignment: Alignment.bottomRight,
                      child: Text((app.serverVersion != Constants.APP_VERSION ? 'YOUR CLIENT MAY BE OUT OF DATE! CLEAR YOUR CACHE AND REFRESH!\n' : '') + 'SERVER VERSION ' + app.serverVersion + ' | PAGE VERSION ' + Constants.APP_VERSION,
                          textAlign: TextAlign.right,
                          style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: app.serverVersion != Constants.APP_VERSION ? Colors.red : Colors.white) : TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: app.serverVersion != Constants.APP_VERSION ? Colors.red : Colors.white)),
                    ),
                  ),
                Container(
                  padding: EdgeInsets.fromLTRB(app.standardPadding, editingGalaxyID == 0 ? app.screenHeight * .3 : 0, app.standardPadding, editingGalaxyID == 0 ? app.standardPadding : 0),
                  child: Column(
                    mainAxisAlignment: MainAxisAlignment.start,
                    children: app.user.isAdmin && editingGalaxyID > 0
                        ? [
                            Container(
                              width: app.screenWidth,
                              height: app.screenHeight,
                              color: Colors.transparent,
                              child: GalaxyEditWidget(editingGalaxyID, () {
                                if (!mounted) {
                                  return;
                                }

                                editingGalaxyID = 0;
                                setState(() {});
                              }),
                            ),
                          ]
                        : forgotPasswordMode
                            ? [
                                Row(
                                  mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                  children: [
                                    Container(
                                      width: app.screenWidth * (app.portraitDisplay ? .33 : .25),
                                      height: app.screenHeight * .6,
                                      color: Colors.black26,
                                      padding: EdgeInsets.all(app.standardPadding),
                                      child: Column(
                                        mainAxisAlignment: MainAxisAlignment.start,
                                        crossAxisAlignment: CrossAxisAlignment.center,
                                        children: [
                                          if (forgotPasswordStep == 'loginid')
                                            Text(
                                              'LOGIN ID:',
                                              textAlign: TextAlign.center,
                                              style: TextStyles.TEXT_LARGE_ACCENT,
                                            ),
                                          if (forgotPasswordStep == 'loginid')
                                            Row(
                                              mainAxisAlignment: MainAxisAlignment.center,
                                              children: [
                                                SizedBox(
                                                  width: app.screenWidth * .2,
                                                  child: loginTfw,
                                                ),
                                              ],
                                            ),
                                          if (forgotPasswordStep == 'securityquestion')
                                            Text(
                                              'SECURITY QUESTION:',
                                              textAlign: TextAlign.center,
                                              style: TextStyles.TEXT_LARGE_ACCENT,
                                            ),
                                          if (forgotPasswordStep == 'securityquestion')
                                            Row(
                                              mainAxisAlignment: MainAxisAlignment.center,
                                              children: [
                                                SizedBox(
                                                  width: screenWidth * .2,
                                                  child: Text(FunEncryption.doFunDecrypt(forgotPasswordSecurityQuestion), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                ),
                                              ],
                                            ),
                                          if (forgotPasswordStep == 'securityquestion') SizedBox(height: app.standardPadding * 2),
                                          if (forgotPasswordStep == 'securityquestion')
                                            Text(
                                              'ANSWER:',
                                              textAlign: TextAlign.center,
                                              style: TextStyles.TEXT_LARGE_ACCENT,
                                            ),
                                          if (forgotPasswordStep == 'securityquestion')
                                            Row(
                                              mainAxisAlignment: MainAxisAlignment.center,
                                              children: [
                                                SizedBox(
                                                  width: screenWidth * .2,
                                                  child: securityAnswerTfw,
                                                ),
                                              ],
                                            ),
                                          if (forgotPasswordStep == 'newpasswordentry') SizedBox(height: app.standardPadding * 2),
                                          if (forgotPasswordStep == 'newpasswordentry')
                                            Text(
                                              'NEW PASSWORD:',
                                              textAlign: TextAlign.center,
                                              style: TextStyles.TEXT_LARGE_ACCENT,
                                            ),
                                          if (forgotPasswordStep == 'newpasswordentry')
                                            Row(
                                              mainAxisAlignment: MainAxisAlignment.center,
                                              children: [
                                                SizedBox(
                                                  width: screenWidth * .2,
                                                  child: forgottenPasswordResetTfw,
                                                ),
                                              ],
                                            ),
                                          SizedBox(height: app.standardPadding * 2),
                                          AppButtonWidget(
                                            'NEXT',
                                            width: app.standardButtonWidth,
                                            height: app.standardButtonHeight,
                                            forceBgColor: retrievingInfo ? Colors.grey : null,
                                            clickFn: () {
                                              if (forgotPasswordStep == 'loginid') {
                                                forgotPasswordLoginIDNext();
                                              } else if (forgotPasswordStep == 'securityquestion') {
                                                forgotPasswordSecurityQuestionNext();
                                              } else if (forgotPasswordStep == 'newpasswordentry') {
                                                forgotPasswordUpdatePasswordNext();
                                              }
                                            },
                                          ),
                                          SizedBox(height: app.standardPadding * 2),
                                          AppButtonWidget(
                                            'CANCEL',
                                            width: app.standardButtonWidth,
                                            height: app.standardButtonHeight,
                                            forceBgColor: changingLoginID ? Colors.grey : null,
                                            clickFn: () {
                                              forgotPasswordMode = false;
                                              forgotPasswordStep = 'loginid';
                                              forgotPasswordSeed = '';
                                              forgotPasswordLoginID = '';
                                              forgotPasswordSecurityQuestion = '';
                                              forgotPasswordSecurityResponse = '';

                                              setState(() {});
                                            },
                                          ),
                                        ],
                                      ),
                                    ),
                                    Container(
                                      width: app.screenWidth * (app.portraitDisplay ? .6 : .45),
                                      height: app.screenHeight * .6,
                                      color: Colors.black26,
                                      padding: EdgeInsets.all(app.standardPadding),
                                      child: Column(
                                        mainAxisAlignment: MainAxisAlignment.start,
                                        crossAxisAlignment: CrossAxisAlignment.center,
                                        children: [
                                          Row(
                                            mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                            children: [
                                              Icon(Icons.refresh, color: Colors.transparent, size: TextStyles.LARGE_FONT_SIZE),
                                              GestureDetector(
                                                child: Container(
                                                  color: Colors.transparent,
                                                  child: Text('ACTIVE GALAXIES', style: TextStyles.TEXT_LARGE_ACCENT),
                                                ),
                                              ),
                                              MouseRegion(
                                                cursor: SystemMouseCursors.click,
                                                child: GestureDetector(
                                                  onTap: () {
                                                    app.galaxyManager.loadingGalaxies = true;
                                                    app.galaxyManager.galaxyNames.clear();
                                                    app.galaxyManager.getGalaxyNames();
                                                    checkGalaxyProgress();
                                                    setState(() {});
                                                  },
                                                  child: Icon(Icons.refresh, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                                                ),
                                              ),
                                            ],
                                          ),
                                          SizedBox(height: app.standardPadding * 2),
                                          for (Widget w in getGalaxyWidgets(true)) w,
                                        ],
                                      ),
                                    ),
                                    if (app.landscapeDisplay) getRecentActivityWidget(),
                                  ],
                                ),
                              ]
                            : resetPasswordMode
                                ? [
                                    Row(
                                      mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                      children: [
                                        Container(
                                          width: app.screenWidth * (app.portraitDisplay ? .33 : .25),
                                          height: app.screenHeight * .6,
                                          color: Colors.black26,
                                          padding: EdgeInsets.all(app.standardPadding),
                                          child: Column(
                                            mainAxisAlignment: MainAxisAlignment.start,
                                            crossAxisAlignment: CrossAxisAlignment.center,
                                            children: [
                                              Text(
                                                'SECURITY QUESTION:',
                                                textAlign: TextAlign.center,
                                                style: TextStyles.TEXT_LARGE_ACCENT,
                                              ),
                                              Row(
                                                mainAxisAlignment: MainAxisAlignment.center,
                                                children: [
                                                  SizedBox(
                                                    width: screenWidth * .2,
                                                    child: Text(FunEncryption.doFunDecrypt(app.user.securityQuestion), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                  ),
                                                ],
                                              ),
                                              SizedBox(height: app.standardPadding * 2),
                                              Text(
                                                'ANSWER:',
                                                textAlign: TextAlign.center,
                                                style: TextStyles.TEXT_LARGE_ACCENT,
                                              ),
                                              Row(
                                                mainAxisAlignment: MainAxisAlignment.center,
                                                children: [
                                                  SizedBox(
                                                    width: screenWidth * .2,
                                                    child: securityAnswerTfw,
                                                  ),
                                                ],
                                              ),
                                              SizedBox(height: app.standardPadding * 2),
                                              Text(
                                                'NEW PASSWORD:',
                                                textAlign: TextAlign.center,
                                                style: TextStyles.TEXT_LARGE_ACCENT,
                                              ),
                                              Row(
                                                mainAxisAlignment: MainAxisAlignment.center,
                                                children: [
                                                  SizedBox(
                                                    width: screenWidth * .2,
                                                    child: passwordTfw,
                                                  ),
                                                ],
                                              ),
                                              SizedBox(height: app.standardPadding * 2),
                                              if (!createAccountMode)
                                                Row(
                                                  mainAxisAlignment: MainAxisAlignment.center,
                                                  children: [
                                                    AppButtonWidget(
                                                      resettingPassword ? 'RESETTING...' : 'RESET PASSWORD',
                                                      width: app.standardButtonWidth,
                                                      height: app.standardButtonHeight,
                                                      forceBgColor: attemptingLogin ? Colors.grey : null,
                                                      clickFn: () {
                                                        if (resettingPassword) {
                                                          return;
                                                        }

                                                        attemptResetPassword();
                                                      },
                                                    ),
                                                  ],
                                                ),
                                              SizedBox(height: app.standardPadding * 2),
                                              Row(
                                                mainAxisAlignment: MainAxisAlignment.center,
                                                children: [
                                                  AppButtonWidget(
                                                    'CANCEL',
                                                    width: app.standardButtonWidth,
                                                    height: app.standardButtonHeight,
                                                    forceBgColor: attemptingAccountCreation ? Colors.grey : null,
                                                    clickFn: () {
                                                      resetPasswordMode = false;

                                                      setState(() {});
                                                    },
                                                  ),
                                                ],
                                              ),
                                            ],
                                          ),
                                        ),
                                        Container(
                                          width: app.screenWidth * (app.portraitDisplay ? .6 : .45),
                                          height: app.screenHeight * .6,
                                          color: Colors.black26,
                                          padding: EdgeInsets.all(app.standardPadding),
                                          child: Column(
                                            mainAxisAlignment: MainAxisAlignment.start,
                                            crossAxisAlignment: CrossAxisAlignment.center,
                                            children: [
                                              Row(
                                                mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                                children: [
                                                  Icon(Icons.refresh, color: Colors.transparent, size: TextStyles.LARGE_FONT_SIZE),
                                                  GestureDetector(
                                                    child: Container(
                                                      color: Colors.transparent,
                                                      child: Text('ACTIVE GALAXIES', style: TextStyles.TEXT_LARGE_ACCENT),
                                                    ),
                                                  ),
                                                  MouseRegion(
                                                    cursor: SystemMouseCursors.click,
                                                    child: GestureDetector(
                                                      onTap: () {
                                                        app.galaxyManager.loadingGalaxies = true;
                                                        app.galaxyManager.galaxyNames.clear();
                                                        app.galaxyManager.getGalaxyNames();
                                                        checkGalaxyProgress();
                                                        setState(() {});
                                                      },
                                                      child: Icon(Icons.refresh, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                                                    ),
                                                  ),
                                                ],
                                              ),
                                              SizedBox(height: app.standardPadding * 2),
                                              for (Widget w in getGalaxyWidgets(true)) w,
                                            ],
                                          ),
                                        ),
                                        if (app.landscapeDisplay) getRecentActivityWidget(),
                                      ],
                                    ),
                                  ]
                                : changeLoginIDMode
                                    ? [
                                        Row(
                                          mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                          children: [
                                            Container(
                                              width: app.screenWidth * (app.portraitDisplay ? .33 : .25),
                                              height: app.screenHeight * .6,
                                              color: Colors.black26,
                                              padding: EdgeInsets.all(app.standardPadding),
                                              child: Column(
                                                mainAxisAlignment: MainAxisAlignment.start,
                                                crossAxisAlignment: CrossAxisAlignment.center,
                                                children: [
                                                  Text(
                                                    'SECURITY QUESTION:',
                                                    textAlign: TextAlign.center,
                                                    style: TextStyles.TEXT_LARGE_ACCENT,
                                                  ),
                                                  Row(
                                                    mainAxisAlignment: MainAxisAlignment.center,
                                                    children: [
                                                      SizedBox(
                                                        width: screenWidth * .2,
                                                        child: Text(FunEncryption.doFunDecrypt(app.user.securityQuestion), textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
                                                      ),
                                                    ],
                                                  ),
                                                  SizedBox(height: app.standardPadding * 2),
                                                  Text(
                                                    'ANSWER:',
                                                    textAlign: TextAlign.center,
                                                    style: TextStyles.TEXT_LARGE_ACCENT,
                                                  ),
                                                  Row(
                                                    mainAxisAlignment: MainAxisAlignment.center,
                                                    children: [
                                                      SizedBox(
                                                        width: screenWidth * .2,
                                                        child: securityAnswerTfw,
                                                      ),
                                                    ],
                                                  ),
                                                  SizedBox(height: app.standardPadding * 2),
                                                  Text(
                                                    'NEW LOGIN ID:',
                                                    textAlign: TextAlign.center,
                                                    style: TextStyles.TEXT_LARGE_ACCENT,
                                                  ),
                                                  Row(
                                                    mainAxisAlignment: MainAxisAlignment.center,
                                                    children: [
                                                      SizedBox(
                                                        width: screenWidth * .2,
                                                        child: loginTfw,
                                                      ),
                                                    ],
                                                  ),
                                                  SizedBox(height: app.standardPadding * 2),
                                                  if (!createAccountMode)
                                                    Row(
                                                      mainAxisAlignment: MainAxisAlignment.center,
                                                      children: [
                                                        AppButtonWidget(
                                                          changingLoginID ? 'CHANGING...' : 'CHANGE LOGINID',
                                                          width: app.standardButtonWidth,
                                                          height: app.standardButtonHeight,
                                                          forceBgColor: changingLoginID ? Colors.grey : null,
                                                          clickFn: () {
                                                            if (changingLoginID) {
                                                              return;
                                                            }

                                                            attemptLoginIDChange();
                                                          },
                                                        ),
                                                      ],
                                                    ),
                                                  SizedBox(height: app.standardPadding * 2),
                                                  Row(
                                                    mainAxisAlignment: MainAxisAlignment.center,
                                                    children: [
                                                      AppButtonWidget(
                                                        'CANCEL',
                                                        width: app.standardButtonWidth,
                                                        height: app.standardButtonHeight,
                                                        forceBgColor: changingLoginID ? Colors.grey : null,
                                                        clickFn: () {
                                                          changeLoginIDMode = false;

                                                          setState(() {});
                                                        },
                                                      ),
                                                    ],
                                                  ),
                                                ],
                                              ),
                                            ),
                                            Container(
                                              width: app.screenWidth * (app.portraitDisplay ? .6 : .45),
                                              height: app.screenHeight * .6,
                                              color: Colors.black26,
                                              padding: EdgeInsets.all(app.standardPadding),
                                              child: Column(
                                                mainAxisAlignment: MainAxisAlignment.start,
                                                crossAxisAlignment: CrossAxisAlignment.center,
                                                children: [
                                                  Row(
                                                    mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                                    children: [
                                                      Icon(Icons.refresh, color: Colors.transparent, size: TextStyles.LARGE_FONT_SIZE),
                                                      GestureDetector(
                                                        child: Container(
                                                          color: Colors.transparent,
                                                          child: Text('ACTIVE GALAXIES', style: TextStyles.TEXT_LARGE_ACCENT),
                                                        ),
                                                      ),
                                                      MouseRegion(
                                                        cursor: SystemMouseCursors.click,
                                                        child: GestureDetector(
                                                          onTap: () {
                                                            app.galaxyManager.loadingGalaxies = true;
                                                            app.galaxyManager.galaxyNames.clear();
                                                            app.galaxyManager.getGalaxyNames();
                                                            checkGalaxyProgress();
                                                            setState(() {});
                                                          },
                                                          child: Icon(Icons.refresh, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                                                        ),
                                                      ),
                                                    ],
                                                  ),
                                                  SizedBox(height: app.standardPadding * 2),
                                                  for (Widget w in getGalaxyWidgets(true)) w,
                                                ],
                                              ),
                                            ),
                                            if (app.landscapeDisplay) getRecentActivityWidget(),
                                          ],
                                        ),
                                      ]
                                    : app.user.isValid
                                        ? [
                                            Row(
                                              mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                              crossAxisAlignment: CrossAxisAlignment.start,
                                              children: [
                                                Column(
                                                  mainAxisSize: MainAxisSize.min,
                                                  children: [
                                                    Container(
                                                      width: app.screenWidth * (app.portraitDisplay ? .33 : .25),
                                                      decoration: BoxDecoration(
                                                        color: Colors.black26,
                                                        border: Border.all(width: 1.0, color: Colors.white54),
                                                      ),
                                                      padding: EdgeInsets.all(app.standardPadding),
                                                      child: Column(
                                                        mainAxisAlignment: MainAxisAlignment.start,
                                                        crossAxisAlignment: CrossAxisAlignment.center,
                                                        children: [
                                                          Text('PROFILE', style: TextStyles.TEXT_LARGE_ACCENT),
                                                          SizedBox(height: app.standardPadding * 2),
                                                          AppButtonWidget(
                                                            app.user.loginID,
                                                            width: app.standardButtonWidth,
                                                            height: app.standardButtonHeight,
                                                            forceBgColor: Colors.black12,
                                                            disabled: true,
                                                            clickFn: () {},
                                                          ),
                                                          SizedBox(height: app.standardPadding * 2),
                                                          Row(
                                                            children: [
                                                              Expanded(
                                                                child: AppButtonWidget(
                                                                  'CHANGE LOGIN ID',
                                                                  width: double.infinity,
                                                                  height: app.standardButtonHeight,
                                                                  clickFn: () {
                                                                    changeLoginIDMode = true;
                                                                    setState(() {});
                                                                  },
                                                                ),
                                                              ),
                                                              SizedBox(width: app.standardPadding),
                                                              Expanded(
                                                                child: AppButtonWidget(
                                                                  'RESET PASSWORD',
                                                                  width: double.infinity,
                                                                  height: app.standardButtonHeight,
                                                                  disabled: app.user.securityQuestion.isEmpty,
                                                                  disabledClickMsg: 'CANNOT RESET PASSWORD. NO SECURITY QUESTION HAS BEEN ENABLED FOR THIS ACCOUNT.',
                                                                  clickFn: () {
                                                                    resetPasswordMode = true;
                                                                    setState(() {});
                                                                  },
                                                                ),
                                                              ),
                                                            ],
                                                          ),
                                                          SizedBox(height: app.standardPadding),
                                                          Row(
                                                            children: [
                                                              Expanded(
                                                                child: AppButtonWidget(
                                                                  'LOG OUT',
                                                                  width: double.infinity,
                                                                  height: app.standardButtonHeight,
                                                                  clickFn: () {
                                                                    logOut();
                                                                  },
                                                                ),
                                                              ),
                                                              SizedBox(width: app.standardPadding),
                                                              Expanded(
                                                                child: AppButtonWidget(
                                                                  'CUSTOM LOGO',
                                                                  width: double.infinity,
                                                                  height: app.standardButtonHeight,
                                                                  clickFn: () {
                                                                    showDialog(
                                                                      context: context,
                                                                      builder: (context) => CustomLogoManagementWidget(),
                                                                    );
                                                                  },
                                                                ),
                                                              ),
                                                            ],
                                                          ),
                                                          if (app.activeUserID > 0 && app.user.isAdmin) SizedBox(height: app.standardPadding * 3),
                                                          if (app.activeUserID > 0 && app.user.isAdmin)
                                                            for (Widget w in getAdminWidgets()) w,
                                                        ],
                                                      ),
                                                    ),
                                                    getHostingWidgets(),
                                                  ],
                                                ),
                                                Container(
                                                  width: app.screenWidth * (app.portraitDisplay ? .6 : .45),
                                                  height: app.screenHeight * .6,
                                                  decoration: BoxDecoration(
                                                    color: Colors.black26,
                                                    border: Border.all(width: 1.0, color: Colors.white54),
                                                  ),
                                                  padding: EdgeInsets.all(app.standardPadding),
                                                  child: Column(
                                                    mainAxisAlignment: MainAxisAlignment.start,
                                                    crossAxisAlignment: CrossAxisAlignment.center,
                                                    children: [
                                                      Row(
                                                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                                        children: [
                                                          Icon(Icons.refresh, color: Colors.transparent, size: TextStyles.LARGE_FONT_SIZE),
                                                          GestureDetector(
                                                            child: Container(
                                                              color: Colors.transparent,
                                                              child: Text('ACTIVE GALAXIES', style: TextStyles.TEXT_LARGE_ACCENT),
                                                            ),
                                                          ),
                                                          MouseRegion(
                                                            cursor: SystemMouseCursors.click,
                                                            child: GestureDetector(
                                                              onTap: () {
                                                                app.galaxyManager.loadingGalaxies = true;
                                                                app.galaxyManager.galaxyNames.clear();
                                                                app.galaxyManager.getGalaxyNames();
                                                                checkGalaxyProgress();
                                                                setState(() {});
                                                              },
                                                              child: Icon(Icons.refresh, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                                                            ),
                                                          ),
                                                        ],
                                                      ),
                                                      SizedBox(height: app.standardPadding * 2),
                                                      for (Widget w in getGalaxyWidgets(true)) w,
                                                    ],
                                                  ),
                                                ),
                                                if (app.landscapeDisplay) getRecentActivityWidget(),
                                              ],
                                            ),
                                          ]
                                        : [
                                            Row(
                                              mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                              children: [
                                                Container(
                                                  width: app.screenWidth * (app.portraitDisplay ? .33 : .25),
                                                  height: app.screenHeight * .6,
                                                  color: Colors.black26,
                                                  padding: EdgeInsets.all(app.standardPadding),
                                                  child: Column(
                                                    mainAxisAlignment: MainAxisAlignment.start,
                                                    crossAxisAlignment: CrossAxisAlignment.center,
                                                    children: [
                                                      Text(
                                                        'LOGIN ID:',
                                                        textAlign: TextAlign.center,
                                                        style: TextStyles.TEXT_MEDIUM_ACCENT,
                                                      ),
                                                      Row(
                                                        mainAxisAlignment: MainAxisAlignment.center,
                                                        children: [
                                                          SizedBox(
                                                            width: app.screenWidth * .2,
                                                            height: app.standardPadding * 3,
                                                            child: loginTfw,
                                                          ),
                                                        ],
                                                      ),
                                                      SizedBox(height: app.standardPadding * 2),
                                                      Text(
                                                        'PASSWORD:',
                                                        textAlign: TextAlign.center,
                                                        style: TextStyles.TEXT_MEDIUM_ACCENT,
                                                      ),
                                                      Row(
                                                        mainAxisAlignment: MainAxisAlignment.center,
                                                        children: [
                                                          SizedBox(
                                                            width: screenWidth * .2,
                                                            height: app.standardPadding * 3,
                                                            child: passwordTfw,
                                                          ),
                                                        ],
                                                      ),
                                                      if (app.portraitDisplay) SizedBox(height: app.standardPadding),
                                                      MouseRegion(
                                                        cursor: SystemMouseCursors.click,
                                                        child: GestureDetector(
                                                          onTap: () {
                                                            forgotPasswordMode = true;
                                                            loginTfw.reset();
                                                            passwordTfw.reset();
                                                            securityAnswerTfw.reset();
                                                            securityAnswerTfw.requestFocus();
                                                            setState(() {});
                                                          },
                                                          child: Container(
                                                            child: RichText(
                                                              text: TextSpan(
                                                                children: [
                                                                  TextSpan(
                                                                    text: 'Forgot your password? Click ',
                                                                    style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                                                                  ),
                                                                  TextSpan(text: 'HERE', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(decoration: TextDecoration.underline) : TextStyles.DISPLAY_TEXT_SMALL.copyWith(decoration: TextDecoration.underline)),
                                                                  TextSpan(
                                                                    text: '!',
                                                                    style: TextStyles.DISPLAY_TEXT_SMALL,
                                                                  ),
                                                                ],
                                                              ),
                                                            ),
                                                          ),
                                                        ),
                                                      ),
                                                      if (createAccountMode) SizedBox(height: app.standardPadding * 2),
                                                      if (createAccountMode)
                                                        Text(
                                                          'SECURITY QUESTION:',
                                                          textAlign: TextAlign.center,
                                                          style: TextStyles.TEXT_MEDIUM_ACCENT,
                                                        ),
                                                      if (createAccountMode)
                                                        Row(
                                                          mainAxisAlignment: MainAxisAlignment.center,
                                                          children: [
                                                            SizedBox(
                                                              width: screenWidth * .2,
                                                              height: app.standardPadding * 3,
                                                              child: securityQuestionTfw,
                                                            ),
                                                          ],
                                                        ),
                                                      if (createAccountMode) SizedBox(height: app.standardPadding * 2),
                                                      if (createAccountMode)
                                                        Text(
                                                          'ANSWER:',
                                                          textAlign: TextAlign.center,
                                                          style: TextStyles.TEXT_MEDIUM_ACCENT,
                                                        ),
                                                      if (createAccountMode)
                                                        Row(
                                                          mainAxisAlignment: MainAxisAlignment.center,
                                                          children: [
                                                            SizedBox(
                                                              width: screenWidth * .2,
                                                              height: app.standardPadding * 3,
                                                              child: securityAnswerTfw,
                                                            ),
                                                          ],
                                                        ),
                                                      if (createAccountMode) SizedBox(height: app.standardPadding * 2),
                                                      if (createAccountMode)
                                                        Text(
                                                          'EMAIL:',
                                                          textAlign: TextAlign.center,
                                                          style: TextStyles.TEXT_MEDIUM_ACCENT,
                                                        ),
                                                      if (createAccountMode)
                                                        Row(
                                                          mainAxisAlignment: MainAxisAlignment.center,
                                                          children: [
                                                            SizedBox(
                                                              width: screenWidth * .2,
                                                              height: app.standardPadding * 3,
                                                              child: emailTfw,
                                                            ),
                                                          ],
                                                        ),
                                                      SizedBox(height: app.standardPadding * 2),
                                                      if (!createAccountMode)
                                                        Row(
                                                          mainAxisAlignment: MainAxisAlignment.center,
                                                          children: [
                                                            AppButtonWidget(
                                                              attemptingLogin ? 'ATTEMPTING LOGIN...' : 'LOGIN!',
                                                              width: app.standardButtonWidth,
                                                              height: app.standardButtonHeight,
                                                              forceBgColor: attemptingLogin ? Colors.grey : null,
                                                              clickFn: () {
                                                                if (attemptingLogin) {
                                                                  return;
                                                                }

                                                                attemptLogin();

                                                                setState(() {});
                                                              },
                                                            ),
                                                          ],
                                                        ),
                                                      if (!createAccountMode && kIsWeb) SizedBox(height: app.standardPadding),
                                                      if (!createAccountMode && kIsWeb)
                                                        _googleClientId.isEmpty
                                                            ? Text(
                                                                'GOOGLE SIGN-IN IS NOT CONFIGURED',
                                                                style: TextStyles.DISPLAY_TEXT_XSMALL.copyWith(color: Colors.white54),
                                                              )
                                                            : IgnorePointer(
                                                                ignoring: attemptingGoogleLogin,
                                                                child: Opacity(
                                                                  opacity: attemptingGoogleLogin ? .55 : 1,
                                                                  child: _googleSignInButton,
                                                                ),
                                                              ),
                                                      if (createAccountMode) Expanded(child: SizedBox()),
                                                      if (createAccountMode)
                                                        Row(
                                                          mainAxisAlignment: MainAxisAlignment.center,
                                                          children: [
                                                            AppButtonWidget(
                                                              'CREATE ACCOUNT',
                                                              width: app.standardButtonWidth,
                                                              height: app.standardButtonHeight,
                                                              forceBgColor: attemptingAccountCreation ? Colors.grey : null,
                                                              clickFn: () {
                                                                if (attemptingAccountCreation) {
                                                                  return;
                                                                }

                                                                attemptAccountCreation();

                                                                setState(() {});
                                                              },
                                                            ),
                                                          ],
                                                        ),
                                                      SizedBox(height: app.standardPadding * 2),
                                                      if (createAccountMode)
                                                        Row(
                                                          mainAxisAlignment: MainAxisAlignment.center,
                                                          children: [
                                                            AppButtonWidget(
                                                              'CANCEL',
                                                              width: app.standardButtonWidth,
                                                              height: app.standardButtonHeight,
                                                              forceBgColor: attemptingAccountCreation ? Colors.grey : null,
                                                              clickFn: () {
                                                                createAccountMode = false;

                                                                setState(() {});
                                                              },
                                                            ),
                                                          ],
                                                        ),
                                                      if (createAccountMode) SizedBox(height: app.standardPadding),
                                                      if (!createAccountMode) Expanded(child: SizedBox()),
                                                      if (!createAccountMode)
                                                        MouseRegion(
                                                          cursor: SystemMouseCursors.click,
                                                          child: GestureDetector(
                                                            onTap: () {
                                                              createAccountMode = true;
                                                              setState(() {});
                                                              loginTfw.reset();
                                                              passwordTfw.reset();
                                                              loginTfw.requestFocus();
                                                            },
                                                            child: Container(
                                                              child: RichText(
                                                                text: TextSpan(
                                                                  children: [
                                                                    TextSpan(
                                                                      text: 'Don\'t have an account? Click ',
                                                                      style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_SMALL,
                                                                    ),
                                                                    TextSpan(text: 'HERE', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(decoration: TextDecoration.underline) : TextStyles.DISPLAY_TEXT_SMALL.copyWith(decoration: TextDecoration.underline)),
                                                                    TextSpan(
                                                                      text: '!',
                                                                      style: TextStyles.DISPLAY_TEXT_SMALL,
                                                                    ),
                                                                  ],
                                                                ),
                                                              ),
                                                            ),
                                                          ),
                                                        ),
                                                    ],
                                                  ),
                                                ),
                                                Container(
                                                  width: app.screenWidth * (app.portraitDisplay ? .6 : .45),
                                                  height: app.screenHeight * .6,
                                                  color: Colors.black26,
                                                  padding: EdgeInsets.all(app.standardPadding),
                                                  child: Column(
                                                    mainAxisAlignment: MainAxisAlignment.start,
                                                    crossAxisAlignment: CrossAxisAlignment.center,
                                                    children: [
                                                      Row(
                                                        mainAxisAlignment: MainAxisAlignment.spaceBetween,
                                                        children: [
                                                          Icon(Icons.refresh, color: Colors.transparent, size: TextStyles.LARGE_FONT_SIZE),
                                                          GestureDetector(
                                                            child: Container(
                                                              color: Colors.transparent,
                                                              child: Text('ACTIVE GALAXIES', style: TextStyles.TEXT_LARGE_ACCENT),
                                                            ),
                                                          ),
                                                          MouseRegion(
                                                            cursor: SystemMouseCursors.click,
                                                            child: GestureDetector(
                                                              onTap: () {
                                                                app.galaxyManager.loadingGalaxies = true;
                                                                app.galaxyManager.galaxyNames.clear();
                                                                app.galaxyManager.getGalaxyNames();
                                                                checkGalaxyProgress();
                                                                setState(() {});
                                                              },
                                                              child: Icon(Icons.refresh, color: Colors.white, size: TextStyles.LARGE_FONT_SIZE),
                                                            ),
                                                          ),
                                                        ],
                                                      ),
                                                      SizedBox(height: app.standardPadding * 2),
                                                      for (Widget w in getGalaxyWidgets(true)) w,
                                                    ],
                                                  ),
                                                ),
                                                if (app.landscapeDisplay) getRecentActivityWidget(),
                                              ],
                                            ),
                                          ],
                  ),
                ),
                if (app.properties.containsKey('alertMessage') && app.properties['alertMessage'] != 'EMPTY')
                  Positioned(
                    left: 0,
                    top: 0,
                    width: app.screenWidth,
                    height: app.standardPadding * 5,
                    child: Container(
                      width: app.screenWidth,
                      height: app.standardPadding * 5,
                      color: Colors.red,
                      child: Center(
                        child: Text(app.properties['alertMessage']!, textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_LARGE),
                      ),
                    ),
                  ),
                if (app.properties.containsKey('textMessage') && app.properties['textMessage'] != 'EMPTY' && editingGalaxyID == 0)
                  Positioned(
                    left: 0,
                    bottom: app.standardPadding * 3,
                    width: app.screenWidth,
                    height: app.standardPadding * 5,
                    child: Container(
                      width: app.screenWidth,
                      height: app.standardPadding * 5,
                      color: Colors.black87,
                      child: Center(
                        child: Text(app.properties['textMessage']!, textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_LARGE),
                      ),
                    ),
                  ),
                Positioned(
                  top: app.standardPadding,
                  right: app.standardPadding,
                  width: app.screenWidth * .25,
                  height: app.standardPadding * 6,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        launchUrlString('https://discord.gg/698xYCbpcd');
                      },
                      child: Container(
                        width: app.screenWidth * .25,
                        height: app.standardPadding * 6,
                        child: Row(
                          mainAxisAlignment: MainAxisAlignment.end,
                          children: [
                            SizedBox(
                              width: app.standardPadding * 5,
                              height: app.standardPadding * 5,
                              child: Image.asset('assets/images/discordlogo.png', fit: BoxFit.fill),
                            ),
                            SizedBox(width: app.standardPadding),
                            Text('SECTORUM ON DISCORD', style: TextStyles.DISPLAY_TEXT_SMALL),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
                Positioned(
                  top: app.standardPadding * 8,
                  right: app.standardPadding,
                  width: app.screenWidth * .25,
                  height: app.standardPadding * 6,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        launchUrlString('https://sectorum.net');
                      },
                      child: Container(
                        width: app.screenWidth * .25,
                        height: app.standardPadding * 6,
                        child: Row(
                          mainAxisAlignment: MainAxisAlignment.end,
                          children: [
                            SizedBox(
                              width: app.standardPadding * 5,
                              height: app.standardPadding * 5,
                              child: Image.asset('assets/images/hex_logo.png', fit: BoxFit.fill),
                            ),
                            SizedBox(width: app.standardPadding),
                            Text('SECTORUM WEBSITE', style: TextStyles.DISPLAY_TEXT_SMALL),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
                Positioned(
                  top: app.standardPadding * 15,
                  right: app.standardPadding,
                  width: app.screenWidth * .25,
                  height: app.standardPadding * 6,
                  child: MouseRegion(
                    cursor: SystemMouseCursors.click,
                    child: GestureDetector(
                      onTap: () {
                        launchUrlString('https://ko-fi.com/dhelmet78');
                      },
                      child: Container(
                        width: app.screenWidth * .25,
                        height: app.standardPadding * 6,
                        child: Row(
                          mainAxisAlignment: MainAxisAlignment.end,
                          children: [
                            SizedBox(
                              width: app.standardPadding * 5,
                              height: app.standardPadding * 5,
                              child: Image.asset('assets/images/future_coffee.png', fit: BoxFit.fill),
                            ),
                            SizedBox(width: app.standardPadding),
                            Text('FUEL THE ENGINE', style: TextStyles.DISPLAY_TEXT_SMALL),
                          ],
                        ),
                      ),
                    ),
                  ),
                ),
                if (app.showingBanner) BannerWidget(app.bannerData),
                if (app.showingBanner)
                  Positioned(
                    left: 0,
                    top: 0,
                    width: app.screenWidth,
                    height: app.screenHeight,
                    child: GestureDetector(
                      onTap: () {
                        if (app.bannerData.clearable) {
                          app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                        }
                      },
                      child: Container(
                        width: app.screenWidth,
                        height: app.screenHeight,
                        color: Colors.transparent,
                      ),
                    ),
                  ),
                 if (app.showingDialog)
                  Container(
                    key: const ValueKey('home_dialog_overlay_bg'),
                    color: Colors.black87,
                  ),
                if (app.showingDialog)
                  Container(
                    key: const ValueKey('home_dialog_overlay_container'),
                    child: Center(
                      child: DialogWidget(key: const ValueKey('home_dialog_widget')),
                    ),
                  ),
              ],
            );
          },
        ),
      ),
    );
  }
}
