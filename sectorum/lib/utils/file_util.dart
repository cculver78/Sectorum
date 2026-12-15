import 'package:path_provider/path_provider.dart';
import 'dart:io';
import 'package:flutter/services.dart' show rootBundle;
import 'package:sectorum/utils/ifile_util.dart';

class FileUtil extends IFileUtil {
  static String applicationDocumentsDirectoryPath = '';

  @override
  Future<String> getApplicationDocumentsDirectoryPath({bool addTrailingSlash = true}) async {
    if (applicationDocumentsDirectoryPath.isEmpty) {
      Directory appDocumentsDirectory = await getApplicationDocumentsDirectory();
      applicationDocumentsDirectoryPath = appDocumentsDirectory.path;
    }

    return applicationDocumentsDirectoryPath + (addTrailingSlash ? '/' : '');
  }

  @override
  Future<String> getFilePath(String fileName) async {
    if (applicationDocumentsDirectoryPath.isEmpty) {
      Directory appDocumentsDirectory = await getApplicationDocumentsDirectory();
      applicationDocumentsDirectoryPath = appDocumentsDirectory.path;
    }

    return '$applicationDocumentsDirectoryPath/$fileName';
  }

  @override
  Future<void> saveFile(String fileName, String content) async {
    File file = File(await getFilePath(fileName));
    file.writeAsString(content);
  }

  @override
  Future<bool> doesFileExist(String fileName) async {
    File file = File(await getFilePath(fileName));

    return file.existsSync();
  }

  @override
  Future<void> deleteFile(String fileName) async {
    File file = File(await getFilePath(fileName));

    bool exists = file.existsSync();

    if (exists) {
      await file.delete();
    }
  }

  @override
  Future<String> readFile(String fileName) async {
    File file = File(await getFilePath(fileName));

    bool exists = file.existsSync();

    if (exists) {
      String fileContent = await file.readAsString();

      return fileContent;
    } else {
      return '';
    }
  }

  // reads a bundle file - file name must start with "assets/..."
  @override
  Future<String> readBundleFile(String fileName) async {
    return await rootBundle.loadString(fileName);
  }

  // checks to see if a bundle file exists - the file name must start with "assets/..."
  @override
  Future<bool> bundleFileExists(String fileName) async {
    return await File(fileName).exists();
  }

  @override
  Future<List<String>> getAppDataFileNames() async {
    List<String> fileNames = [];

    Directory appDocumentsDirectory = await getApplicationDocumentsDirectory();

    List<FileSystemEntity> files = appDocumentsDirectory.listSync(followLinks: false);

    for (FileSystemEntity fse in files) {
      if (fse.path.contains('sectorum_') && fse.path.endsWith('.json')) {
        int lastFileSeparatorIndex = -1;

        if (fse.path.contains('/')) {
          lastFileSeparatorIndex = fse.path.lastIndexOf('/');
        } else if (fse.path.contains('\\')) {
          lastFileSeparatorIndex = fse.path.lastIndexOf('\\');
        }

        fileNames.add(fse.path.substring(lastFileSeparatorIndex + 1));
      }
    }

    return fileNames;
  }
}
