import 'package:sectorum/utils/ifile_util.dart';
import 'web_file_util_helper.dart' if (dart.library.html) 'web_file_util_helper_web.dart' as helper;

class WebFileUtil extends IFileUtil {
  @override
  Future<String> getApplicationDocumentsDirectoryPath({bool addTrailingSlash = true}) async {
    return '';
  }

  @override
  Future<String> getFilePath(String fileName) async {
    return fileName;
  }

  @override
  Future<void> saveFile(String fileName, String content) async {
    helper.saveToLocalStorage(fileName, content);
  }

  @override
  Future<bool> doesFileExist(String fileName) async {
    return helper.existsInLocalStorage(fileName);
  }

  @override
  Future<void> deleteFile(String fileName) async {
    helper.removeFromLocalStorage(fileName);
  }

  @override
  Future<String> readFile(String fileName) async {
    return helper.readFromLocalStorage(fileName);
  }

  // reads a bundle file - file name must start with "assets/..."
  @override
  Future<String> readBundleFile(String fileName) async {
    return '';
  }

  // checks to see if a bundle file exists - the file name must start with "assets/..."
  @override
  Future<bool> bundleFileExists(String fileName) async {
    return false;
  }

  @override
  Future<List<String>> getAppDataFileNames() async {
    return helper.getLocalStorageKeys();
  }
}
