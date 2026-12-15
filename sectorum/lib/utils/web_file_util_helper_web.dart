import 'dart:html' as html;

void saveToLocalStorage(String key, String value) {
  html.window.localStorage[key] = value;
}

String readFromLocalStorage(String key) {
  return html.window.localStorage[key] ?? '';
}

bool existsInLocalStorage(String key) {
  return html.window.localStorage.containsKey(key);
}

void removeFromLocalStorage(String key) {
  html.window.localStorage.remove(key);
}

List<String> getLocalStorageKeys() {
  return html.window.localStorage.keys.toList();
}
