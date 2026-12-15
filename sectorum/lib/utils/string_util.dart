import 'package:intl/intl.dart';

class StringUtil {
  static final NumberFormat _quantityFormat = NumberFormat.decimalPattern('en_US');

  static String formatQuantity(num value) => _quantityFormat.format(value);

  static bool getBoolValue(String? str, {bool defaultValue = false}) {
    if (str == null || str.trim().isEmpty) {
      return defaultValue;
    } else {
      str = str.toLowerCase().substring(0, 1);

      return str == '1' || str == 't' || str == 'y';
    }
  }

  static String removeSpecialCharacters(String str, {String badChars = '`~!@#\$%^&*()-=_+[]\\{}|;\':",./<>?\n\t”’', bool removeSpaces = true}) {
    if (removeSpaces) {
      badChars += ' ';
    }

    for (int i = 0; i < badChars.length; i++) {
      String replaceChar = badChars[i];

      str = str.replaceAll(replaceChar, '');
    }

    return str;
  }

  static String removeNonNumericCharacters(String str) {
    return str.replaceAll(RegExp(r'[^0-9.\-]'), '');
  }

  static String getTokenizedStringValue(String key, String str, {String itemSeparator = '|', String valueSeparator = '=', bool ignoreKeyCase = true}) {
    String value = '';

    List<String> sarr = str.split(itemSeparator);

    for (String s in sarr) {
      if (s.length >= 3 && s.contains(valueSeparator) && s.toLowerCase().startsWith(key.toLowerCase() + valueSeparator)) {
        List<String> varr = s.split(valueSeparator);

        if (varr.length == 2) {
          return varr[1];
        }
      }
    }

    return value;
  }

  static int getTokenizedIntValue(String key, String str, {String itemSeparator = '|', String valueSeparator = '=', bool ignoreKeyCase = true, int defaultValue = 0}) {
    String value = getTokenizedStringValue(key, str, itemSeparator: itemSeparator, valueSeparator: valueSeparator, ignoreKeyCase: ignoreKeyCase);

    if (value == '') {
      return defaultValue;
    }

    return int.tryParse(value) ?? defaultValue;
  }

  static bool getTokenizedBoolValue(String key, String str, {String itemSeparator = '|', String valueSeparator = '=', bool ignoreKeyCase = true}) {
    String value = getTokenizedStringValue(key, str, itemSeparator: itemSeparator, valueSeparator: valueSeparator, ignoreKeyCase: ignoreKeyCase);

    if (value == '') {
      return false;
    } else {
      value = value.toLowerCase().substring(0, 1);
    }

    return value == '1' || value == 't' || value == 'y';
  }

  static String strongUnescape(String str) {
    if (!str.contains('S__')) {
      return str;
    }
    return str.replaceAllMapped(RegExp(r'S__(\d+)__E'), (match) {
      final codeStr = match.group(1);
      if (codeStr != null) {
        final code = int.tryParse(codeStr);
        if (code != null) {
          return String.fromCharCode(code);
        }
      }
      return match.group(0) ?? '';
    });
  }

  // this function turns a variable name such as turnsToDisembark to Turns To Disembark
  static String formatVariableNameForDisplay(String varName, [bool removeFirstWord = false]) {
    StringBuffer sb = StringBuffer();

    for (int i = 0; i < varName.length; i++) {
      String c = varName[i];

      if (i == 0 || c != c.toLowerCase()) {
        if (i > 0) {
          sb.write(' ');
        }
        sb.write(c.toUpperCase());
      } else {
        sb.write(c);
      }
    }
    
    String str = sb.toString();

    if (removeFirstWord) {
      List<String> sarr = str.split(' ');
      sarr.removeAt(0);

      str = sarr.join(' ');
    }

    return str;
  }

  static String capitalizeFirstCharacter(String str) {
    if (str.isEmpty) return str;
    return str[0].toUpperCase() + str.substring(1);
  }
}
