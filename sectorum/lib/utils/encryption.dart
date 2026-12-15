import 'dart:convert';

import 'package:crypto/crypto.dart';

class Encryption {
  static String hashString(String str, String seed) {
    List<int> bytes = utf8.encode(str + seed); // data being hashed

    Digest digest = sha1.convert(bytes);

    return digest.toString();
  }
}
