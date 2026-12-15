import 'dart:convert';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/utils/file_util.dart';
import 'package:sectorum/utils/string_util.dart';

class JsonUtil {
  static Future<Map<String, dynamic>> readBundleFile(String file) async {
    String json = await SectorumApp.instance.getFileUtil().readBundleFile(file);

    if (json.isNotEmpty) {
      return jsonDecode(json);
    }

    return {};
  }

  static Future<List<String>> readBundleFileStringList(String file, String listKey) async {
    Map<String, dynamic> jsonMap = await JsonUtil.readBundleFile(file);

    dynamic list = jsonMap[listKey];
    if (list is List) {
      return list.map((d) => d.toString()).toList();
    }

    return [];
  }

  static Future<Map<String, dynamic>> readBundleFileJsonMap(String file, String mapKey) async {
    Map<String, dynamic> jsonMap = await JsonUtil.readBundleFile(file);

    dynamic value = jsonMap[mapKey];
    if (value is Map<String, dynamic>) {
      return value;
    }
    return {};
  }

  static Future<List<Map<String, dynamic>>> readBundleFileDynamicMapList(String file, String listKey) async {
    Map<String, dynamic> jsonMap = await JsonUtil.readBundleFile(file);

    dynamic list = jsonMap[listKey];
    if (list is List) {
      List<Map<String, dynamic>> mapList = [];
      for (dynamic d in list) {
        if (d is Map<String, dynamic>) {
          mapList.add(d);
        }
      }
      return mapList;
    }

    return [];
  }

  static bool getBoolValue(String key, Map<String, dynamic> map, [bool defaultValue = false]) {
    if (map.containsKey(key)) {
      dynamic value = map[key];

      if (value is bool) {
        return value;
      } else {
        String str = getStringValue(key, map);

        if (str == '') {
          return defaultValue;
        } else {
          str = str.toLowerCase().substring(0, 1);

          return str == '1' || str == 't' || str == 'y';
        }
      }
    } else {
      return defaultValue;
    }
  }

  static String getStringValue(String key, Map<String, dynamic> map, [String defaultValue = '']) {
    final value = map[key];
    String str = value != null ? value.toString() : defaultValue;

    return StringUtil.strongUnescape(str);
  }

  static List<String> getStringListValue(String key, Map<String, dynamic> map, {String delimiter = '|', bool removeEmptyValues = true}) {
    List<String> values = [];

    dynamic d = map.containsKey(key) ? map[key] : null;

    if (d is String) {
      String str = getStringValue(key, map);

      if (str.isNotEmpty) {
        values = str.split(delimiter);

        if (removeEmptyValues) {
          values.removeWhere((s) => s.isEmpty);
        }
      }
    } else if (d is List<dynamic>) {
      for (var dval in d) {
        if (dval != null) {
          values.add(StringUtil.strongUnescape(dval.toString()));
        }
      }
    }

    return values;
  }

  static int getIntValue(String key, Map<String, dynamic> map, [int defaultValue = 0]) {
    if (map[key] != null) {
      dynamic value = map[key];

      if (value is num) {
        return value.toInt();
      } else if (value is String) {
        return int.tryParse(value) ?? defaultValue;
      } else {
        return defaultValue;
      }
    } else {
      return defaultValue;
    }
  }

  static double getDoubleValue(String key, Map<String, dynamic> map, [double defaultValue = 0]) {
    if (map[key] != null) {
      dynamic value = map[key];

      if (value is num) {
        return value.toDouble();
      } else if (value is String) {
        return double.tryParse(value) ?? defaultValue;
      } else {
        return defaultValue;
      }
    } else {
      return defaultValue;
    }
  }

  static DateTime getDateTimeValue(String key, Map<String, dynamic> map, [DateTime? defaultValue]) {
    String str = getStringValue(key, map);

    if (str.isNotEmpty) {
      DateTime? dt = DateTime.tryParse(str);

      if (dt != null) {
        return dt;
      } else {
        if (defaultValue != null) {
          return defaultValue;
        } else {
          return DateTime.fromMillisecondsSinceEpoch(0);
        }
      }
    } else {
      if (defaultValue != null) {
        return defaultValue;
      } else {
        return DateTime.fromMillisecondsSinceEpoch(0);
      }
    }
  }

  static List<int> getIntListValue(String key, Map<String, dynamic> map, {String delimiter = '|'}) {
    List<int> values = [];

    String str = getStringValue(key, map);

    if (str.isNotEmpty) {
      List<String> strarr = str.split(delimiter);

      for (String strval in strarr) {
        if (strval.isNotEmpty) {
          int? val = int.tryParse(strval);
          if (val != null) {
            values.add(val);
          }
        }
      }
    }

    return values;
  }
}
