import 'dart:convert';

import 'package:http/http.dart' as http;
import 'package:sectorum/constants.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/sectorum_app.dart';

class HttpUtil {
  static Future<String> getTextFromUrl(String uri, {String source = 'FLUTTER'}) async {
    try {
      if (source == 'FLUTTER') {
        source = 'TW v${Constants.APP_VERSION} P(FLT)';
      }

      bool onlyLogIfValuesFound = false;

      if (uri.contains('getplayermessages') || uri.contains('getchatmessages') || uri.contains('getgalaxylogmessages')) {
        onlyLogIfValuesFound = true;
      }

      if (Settings.logHttp && (!onlyLogIfValuesFound || Settings.forceLogEverything)) {
        SectorumApp.instance.log(uri);
      }

      var url = Uri.parse(uri);

      http.Response response = await http.get(
        url,
        headers: {'Content-Type': 'text/json', 'App-Source': source},
      ).timeout(const Duration(seconds: 30));

      if (response.statusCode != 200) {
        if (Settings.logHttp) {
          SectorumApp.instance.log('RESPONSE STATUS CODE: ${response.statusCode}');
          SectorumApp.instance.log(response.body);
        }

        SectorumApp.instance.game.clearAllActions();

        return ProtocolCodes.FAILURE;
      } else {
        String result = cleanResponse(response.body);

        if (Settings.logHttp) {
          if (onlyLogIfValuesFound) {
            if (result.length > 2) {
              SectorumApp.instance.log(uri);
              SectorumApp.instance.log(result);
            } else if (Settings.forceLogEverything) {
              SectorumApp.instance.log(result);
            }
          } else {
            SectorumApp.instance.log(result);
          }
        }

        return result;
      }
    } catch (ex) {
      //    AppFoundation.log('Error loading text from URL (' + uri + '). ' + ex.toString() + ' ' + stack.toString());
      SectorumApp.instance.game.clearAllActions();

      return ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE;
    }
  }

  static Future<String> postStringToUrl(
    String uri,
    String data, {
    String source = 'FLUTTER',
    String sessionGuid = '',
    String requestId = '',
  }) async {
    try {
      if (source == 'FLUTTER') {
        source = 'TW v${Constants.APP_VERSION} P(FLT)';
      }

      if (Settings.logHttp) {
        SectorumApp.instance.log(uri);
        SectorumApp.instance.log(data);
      }

      var url = Uri.parse(uri);

      final headers = <String, String>{
        'Content-Type': 'text/json',
        'App-Source': source,
      };
      if (sessionGuid.isNotEmpty) {
        headers['X-Sectorum-Session'] = sessionGuid;
      }
      if (requestId.isNotEmpty) {
        headers['X-Sectorum-Request-Id'] = requestId;
      }

      var response = await http
          .post(
            url,
            headers: headers,
            body: data,
          )
          .timeout(const Duration(seconds: 30));

      if (response.statusCode != 200) {
        if (Settings.logHttp) {
          SectorumApp.instance.log('RESPONSE STATUS CODE: ${response.statusCode}');
          SectorumApp.instance.log(response.body);
        }

        SectorumApp.instance.game.clearAllActions();

        return ProtocolCodes.FAILURE;
      } else {
        String result = cleanResponse(response.body);

        if (Settings.logHttp) {
          SectorumApp.instance.log(result);
        }

        return result;
      }
    } catch (ex) {
      SectorumApp.instance.game.clearAllActions();

      //     AppFoundation.log('Error posting data to URL (' + uri + '). ' + ex.toString() + ' ' + stack.toString());
      return ProtocolCodes.INTERNET_CONNECTION_UNAVAILABLE;
    }
  }

  static String cleanResponse(String str) {
    try {
      dynamic decoded = jsonDecode(str);

      if (decoded is String) {
        return decoded;
      }
    } catch (_) {
      // Plain-text protocol responses are not JSON encoded.
    }

    return str;
  }
}
