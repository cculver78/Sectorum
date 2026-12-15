import 'dart:async';
import 'dart:typed_data';
import 'dart:html' as html;

/// Web-native image picker using dart:html. Bypasses the file_picker plugin
/// which has a MissingPluginException on web due to MethodChannel issues.
Future<Map<String, dynamic>?> pickImageWeb() async {
  final completer = Completer<Map<String, dynamic>?>();

  final input = html.InputElement()..type = 'file'..accept = 'image/*';

  // Listen for file selection
  input.onChange.listen((event) {
    final files = input.files;
    if (files != null && files.isNotEmpty) {
      final file = files[0];
      final reader = html.FileReader();
      reader.onLoadEnd.listen((event) {
        final result = reader.result;
        if (result is Uint8List) {
          completer.complete({'bytes': result, 'name': file.name});
        } else if (result is List<int>) {
          completer.complete({'bytes': Uint8List.fromList(result), 'name': file.name});
        } else {
          completer.complete(null);
        }
      });
      reader.onError.listen((_) {
        completer.complete(null);
      });
      reader.readAsArrayBuffer(file);
    } else {
      completer.complete(null);
    }
  });

  // Handle cancel (user closes dialog without selecting)
  // The input won't fire onChange if cancelled, so we detect via window focus
  bool selected = false;
  input.onChange.listen((_) => selected = true);

  html.window.addEventListener('focus', (event) {
    // Small delay to allow onChange to fire first if a file was selected
    Future.delayed(Duration(milliseconds: 300), () {
      if (!selected && !completer.isCompleted) {
        completer.complete(null);
      }
    });
  });

  input.click();

  return completer.future;
}
