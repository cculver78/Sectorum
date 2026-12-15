import 'dart:typed_data';

/// Stub for non-web platforms. Returns null so the caller falls back to file_picker.
Future<Map<String, dynamic>?> pickImageWeb() async {
  return null;
}
