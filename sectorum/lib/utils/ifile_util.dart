abstract class IFileUtil {
  Future<String> getApplicationDocumentsDirectoryPath({bool addTrailingSlash = true});

  Future<String> getFilePath(String fileName);

  Future<void> saveFile(String fileName, String content);

  Future<bool> doesFileExist(String fileName);

  Future<void> deleteFile(String fileName);

  Future<String> readFile(String fileName);

  Future<List<String>> getAppDataFileNames();

  // reads a bundle file - file name must start with "assets/..."
  Future<String> readBundleFile(String fileName);

  // checks to see if a bundle file exists - the file name must start with "assets/..."
  Future<bool> bundleFileExists(String fileName);
}
