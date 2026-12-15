import 'package:sectorum/constants.dart';
import 'package:sectorum/models/sectorum_user.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/utils/http_util.dart';
import 'package:http/http.dart' as http;
import 'dart:math' as dart_math;

class Server {
  static Future<SectorumUser> attemptGoogleLogin(String idToken) async {
    SectorumApp app = SectorumApp.instance;

    String result = await HttpUtil.postStringToUrl(
      '${SectorumApp.SERVER_URL}server/GoogleLogin',
      idToken,
    );

    if (result == ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
      app.showFlushbarMessage('UNABLE TO COMPLETE TRANSACTION. SERVER MAY BE DOWN.');
      return SectorumUser();
    }

    if (result == ProtocolCodes.GOOGLE_SIGN_IN_NOT_CONFIGURED) {
      app.showFlushbarMessage('GOOGLE SIGN-IN IS NOT CONFIGURED YET.');
      return SectorumUser();
    }

    if (result == ProtocolCodes.ACCOUNT_BANNED) {
      app.showFlushbarMessage('YOUR ACCOUNT HAS BEEN BANNED.');
      return SectorumUser();
    }

    if (result == ProtocolCodes.INVALID_GOOGLE_TOKEN) {
      app.showFlushbarMessage('GOOGLE COULD NOT VERIFY THIS SIGN-IN. PLEASE TRY AGAIN.');
      return SectorumUser();
    }

    if (result == ProtocolCodes.GOOGLE_ACCOUNT_SETUP_FAILED) {
      app.showFlushbarMessage('GOOGLE WAS VERIFIED, BUT SECTORUM COULD NOT FINISH SETTING UP YOUR ACCOUNT.');
      return SectorumUser();
    }

    if (result == ProtocolCodes.FAILURE || result == ProtocolCodes.INVALID_APP_SOURCE) {
      app.showFlushbarMessage('GOOGLE SIGN-IN COULD NOT BE COMPLETED BY THE SERVER.');
      return SectorumUser();
    }

    try {
      app.user = SectorumUser.fromJsonString(result);
    } catch (_) {
      app.showFlushbarMessage('GOOGLE SIGN-IN FAILED. PLEASE TRY AGAIN.');
    }

    return app.user;
  }

  static Future<SectorumUser> attemptLogin(String loginID, String password) async {
    SectorumApp app = SectorumApp.instance;

    String result = await HttpUtil.postStringToUrl('${SectorumApp.SERVER_URL}server/Login', loginID + Constants.TW_SEPARATOR + password);

    // The classic password field historically stored only the first 25
    // characters. Try the complete password first, then retry that legacy
    // prefix only after a generic credential rejection.
    if (result == ProtocolCodes.FAILURE &&
        password.length > 25 &&
        password.length <= 100) {
      result = await HttpUtil.postStringToUrl(
        '${SectorumApp.SERVER_URL}server/Login',
        loginID + Constants.TW_SEPARATOR + password.substring(0, 25),
      );
    }

    if (result == ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
      app.showFlushbarMessage('UNABLE TO COMPLETE TRANSACTION. SERVER MAY BE DOWN.');
      return SectorumUser();
    }

    if (result == ProtocolCodes.EMAIL_NOT_VERIFIED) {
      app.showFlushbarMessage('PLEASE VERIFY YOUR EMAIL BEFORE LOGGING IN.');
      return SectorumUser();
    }

    if (result == ProtocolCodes.ACCOUNT_BANNED) {
      app.showFlushbarMessage('YOUR ACCOUNT HAS BEEN BANNED.');
      return SectorumUser();
    }

    if (result != ProtocolCodes.FAILURE && result != ProtocolCodes.INVALID_APP_SOURCE) {
      app.user = SectorumUser.fromJsonString(result);
    }

    return app.user;
  }

  static Future<SectorumUser> createAccount(String loginID, String password, String securityQuestion, String securityAnswer, String seed) async {
    SectorumApp app = SectorumApp.instance;

    String result = await HttpUtil.postStringToUrl('${SectorumApp.SERVER_URL}server/CreateAccount', loginID + Constants.TW_SEPARATOR + password + Constants.TW_SEPARATOR + securityQuestion + Constants.TW_SEPARATOR + securityAnswer + Constants.TW_SEPARATOR + seed);

    if (result == ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
      app.showFlushbarMessage('UNABLE TO COMPLETE TRANSACTION. SERVER MAY BE DOWN.');
      return SectorumUser();
    } else if (result == ProtocolCodes.LOGIN_ALREADY_EXISTS) {
      app.showFlushbarMessage('LOGIN ALREADY EXISTS.');
      return SectorumUser();
    }

    if (result != ProtocolCodes.FAILURE && result != ProtocolCodes.INVALID_APP_SOURCE) {
      app.user = SectorumUser.fromJsonString(result);
    } else {
      app.showFlushbarMessage('INVALID CREDENTIALS.');
    }

    return app.user;
  }

  static Future<String> createAccountWithEmail(String loginID, String password, String securityQuestion, String securityAnswer, String seed, String email) async {
    SectorumApp app = SectorumApp.instance;

    String result = await HttpUtil.postStringToUrl('${SectorumApp.SERVER_URL}server/CreateAccount', loginID + Constants.TW_SEPARATOR + password + Constants.TW_SEPARATOR + securityQuestion + Constants.TW_SEPARATOR + securityAnswer + Constants.TW_SEPARATOR + seed + Constants.TW_SEPARATOR + email);

    if (result == ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
      app.showFlushbarMessage('UNABLE TO COMPLETE TRANSACTION. SERVER MAY BE DOWN.');
      return 'ERROR';
    }

    return result;
  }

  /// Attempts to resume a session using a saved session GUID.
  /// Returns a valid SectorumUser if the session is still active, or an invalid user if expired.
  static Future<SectorumUser> resumeSession(String savedGUID) async {
    SectorumApp app = SectorumApp.instance;

    String result = await HttpUtil.postStringToUrl(
      '${SectorumApp.SERVER_URL}server/Command',
      'resumesession___TWALT___',
      sessionGuid: savedGUID,
    );

    print('SESSION RESUME: server response length=${result.length}, starts=${result.substring(0, result.length > 50 ? 50 : result.length)}');

    if (result != ProtocolCodes.FAILURE &&
        result != ProtocolCodes.SESSION_EXPIRED &&
        result != ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
      app.user = SectorumUser.fromJsonString(result);
      app.activeUserID = app.user.userID;
      return app.user;
    }

    print('SESSION RESUME: server rejected — result=$result');
    return SectorumUser();
  }

  static Future<String> resetServerCache() async {
    return await runCommand('resetservercache');
  }

  static final Map<String, String> _activeRequests = {};
  static final _mathRandom = dart_math.Random();

  static String _getRequestId(String type, String data) {
    final normalizedType = type.toLowerCase();
    if (normalizedType == 'makebuyfromportoffer' || normalizedType == 'makeselltoportoffer') {
      final arguments = data.split('|');
      if (arguments.length > 7 && arguments[7].trim().isNotEmpty) {
        return arguments[7].trim();
      }
    }

    final key = normalizedType + '|' + data;
    if (_activeRequests.containsKey(key)) {
      return _activeRequests[key]!;
    }
    final newId = DateTime.now().millisecondsSinceEpoch.toString() + _mathRandom.nextInt(1000000000).toString();
    _activeRequests[key] = newId;
    return newId;
  }

  static void _clearRequestId(String type, String data) {
    final key = type.toLowerCase() + '|' + data;
    _activeRequests.remove(key);
  }

  static Future<String> postCommand(String type, [dynamic arg1, dynamic arg2, dynamic arg3, dynamic arg4, dynamic arg5, dynamic arg6, dynamic arg7, dynamic arg8, dynamic arg9, dynamic arg10]) async {
    SectorumApp app = SectorumApp.instance;

    String guid = app.user.sessionGUID;

    String data = '';
    Function? callbackFn;

    final buffer = StringBuffer();
    bool first = true;
    final args = [arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10];

    for (var arg in args) {
      if (arg != null) {
        if (arg is Function) {
          callbackFn = arg;
        } else {
          if (!first) {
            buffer.write('|');
          }
          buffer.write(arg.toString().replaceAll('|', ''));
          first = false;
        }
      }
    }

    data = buffer.toString();
    String requestId = _getRequestId(type, data);

    String result = await HttpUtil.postStringToUrl(
      '${SectorumApp.SERVER_URL}server/Command',
      type + '___TWALT___' + data,
      sessionGuid: guid,
      requestId: requestId,
    );

    if (result != ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
      _clearRequestId(type, data);
    }

    if (callbackFn != null) {
      if (result == ProtocolCodes.SESSION_EXPIRED) {
        app.sendLogOutMessage();
      } else {
        callbackFn(result);
      }
    }

    return result;
  }

  static Future<String> runThrottledCommand(String type, [dynamic arg1, dynamic arg2, dynamic arg3, dynamic arg4, dynamic arg5, dynamic arg6, dynamic arg7, dynamic arg8, dynamic arg9, dynamic arg10]) async {
    return await runCommand(type, arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10, null, Settings.defaultThrottle);
  }

  static Future<String> runCommand(String type, [dynamic arg1, dynamic arg2, dynamic arg3, dynamic arg4, dynamic arg5, dynamic arg6, dynamic arg7, dynamic arg8, dynamic arg9, dynamic arg10, dynamic arg11, int throttle = 0]) async {
    SectorumApp app = SectorumApp.instance;

    String guid = app.user.sessionGUID;

    String sargs = '';
    Function? callbackFn;

    final buffer = StringBuffer();
    bool first = true;
    final args = [arg1, arg2, arg3, arg4, arg5, arg6, arg7, arg8, arg9, arg10, arg11];

    for (var arg in args) {
      if (arg != null) {
        if (arg is Function) {
          callbackFn = arg;
        } else {
           if (!first) {
            buffer.write('|');
          }
          buffer.write(arg.toString().replaceAll('|', ''));
          first = false;
        }
      }
    }

    sargs = buffer.toString();
    String requestId = _getRequestId(type, sargs);

    // Commands are POST-only; the session token is an HTTP header and never
    // appears in a URL, browser history, proxy log, or referrer.
    // Throttling was a GET-only diagnostic feature and is intentionally ignored.
    String result = await HttpUtil.postStringToUrl(
      '${SectorumApp.SERVER_URL}server/Command',
      type + '___TWALT___' + sargs,
      sessionGuid: guid,
      requestId: requestId,
    );

    if (result != ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
      _clearRequestId(type, sargs);
    }

    if (callbackFn != null) {
      if (result == ProtocolCodes.SESSION_EXPIRED) {
        bool connectionFlipped = false;
        if (!app.connectionUp) {
          connectionFlipped = true;
        }
        app.connectionUp = true;

        if (connectionFlipped) {
          app.notifier.rebuildAll();
        }

        app.sendLogOutMessage();
      } else if (result == ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE) {
        bool connectionFlipped = false;
        if (app.connectionUp) {
          connectionFlipped = true;
        }
        app.connectionUp = false;

        bool skipFlushbarMessage = false;
        skipFlushbarMessage = type == 'checkexturn' || type == 'getplayermessages' || type == 'getchatmessages' || type == 'getgalaxylogmessages';

        app.log('UNABLE TO COMPLETE TRANSACTION. SERVER MAY BE DOWN (' + type + ').');
        if (!skipFlushbarMessage) {
          app.showFlushbarMessage('UNABLE TO COMPLETE TRANSACTION. SERVER MAY BE DOWN.');
        }

        if (connectionFlipped) {
          app.notifier.rebuildAll();
        }
      } else {
        bool connectionFlipped = false;
        if (!app.connectionUp) {
          connectionFlipped = true;
        }
        app.connectionUp = true;

        if (connectionFlipped) {
          app.notifier.rebuildAll();
        }

        callbackFn(result);
      }
    }

    return result;
  }

  static Future<String> startCheckout(String planKey) async {
    return await runCommand('startcheckout', planKey);
  }

  static Future<String> billingPortal() async {
    return await runCommand('billingportal');
  }

  static Future<String> getUserBillingStatus() async {
    return await runCommand('getuserbillingstatus');
  }

  static Future<String> getPrivateGalaxyStatus() async {
    return await runCommand('getprivategalaxystatus');
  }

  static Future<String> createPrivateGalaxy(String name, String password, String preset) async {
    return await runCommand('createprivategalaxy', name, password, preset);
  }

  static Future<String> uploadLogo(List<int> bytes, String filename) async {
    String guid = SectorumApp.instance.user.sessionGUID;

    var request = http.MultipartRequest('POST', Uri.parse('${SectorumApp.SERVER_URL}api/logos/upload'));
    request.headers['X-Sectorum-Session'] = guid;
    request.files.add(http.MultipartFile.fromBytes('file', bytes, filename: filename));

    var response = await request.send();
    return await response.stream.bytesToString();
  }
}
