import 'dart:convert';

import 'package:sectorum/resources_data.dart';
import 'package:flame/components.dart';
import 'package:flutter/material.dart';
import 'package:sectorum/utils/file_util.dart';

class ResourceManager {
  static Map<String, Sprite> spriteMap = {};
  static Map<String, List<Sprite>> spriteSheetMap = {};
  static Map<String, String> soundMap = {};

  static bool resourcesLoaded = false;

  static Future loadResources(bool loadCutscenes, Function? callbackFn) async {
    if (spriteMap.isNotEmpty && spriteSheetMap.isNotEmpty) {
      // we've already loaded the resources
      resourcesLoaded = true;

      if (callbackFn != null) {
        callbackFn();
      }

      return;
    }

    spriteMap.clear();
    spriteSheetMap.clear();

    // load from json
    String resourceFileJSON = ResourcesData.data.trim();

    if (resourceFileJSON.isNotEmpty) {
      Map<String, dynamic> fileMap = jsonDecode(resourceFileJSON);

      List<dynamic> spriteObjArr = fileMap['sprites'];

      for (String str in spriteObjArr) {
        String key = '';
        String value = '';

        if (str.contains('=')) {
          // sprite1=sprite1.png
          key = str.split('=')[0];
          value = str.split('=')[1];
        } else {
          // sprite1
          key = str;
          value = str + '.png';
        }

        if (key.contains('#')) {
          List<String> valueArr = value.split(',');
          String imgValue = valueArr[0];
          int minIdx = int.parse(valueArr[1]);
          int maxIdx = int.parse(valueArr[2]);

          for (int idx = minIdx; idx <= maxIdx; idx++) {
            spriteMap[key.replaceAll('#', idx.toString())] = await Sprite.load(imgValue.replaceAll('#', idx.toString()));
          }
        } else {
          //if (key.contains('cutscene') && !loadCutscenes) {
          //  continue;
          // }

          spriteMap[key] = await Sprite.load(value);
        }
      }

      List<dynamic> spriteSheetObjArr = fileMap['spriteSheets'];

      for (String str in spriteSheetObjArr) {
        String key = '';
        String value = '';

        if (str.contains('=')) {
          key = str.split('=')[0];
          value = str.split('=')[1];
        } else {
          key = str;
          value = str;
        }

        List<String> valueArr = value.split(',');

        if (value.contains('#')) {
          int minIdx = int.parse(valueArr[1]);
          int maxIdx = int.parse(valueArr[2]);

          List<Sprite> spriteArr = [];
          for (int idx = minIdx; idx <= maxIdx; idx++) {
            spriteArr.add(await Sprite.load(valueArr[0].replaceAll('#', idx.toString())));
          }
          spriteSheetMap[key] = spriteArr;
        } else {
          spriteSheetMap[key] = await createSpritesFromSpriteSheet(valueArr[0], int.parse(valueArr[1]), int.parse(valueArr[2]), int.parse(valueArr[3]), int.parse(valueArr[4]));
        }
      }

      List<dynamic> soundsArr = fileMap['sounds'];

      for (String soundStr in soundsArr) {
        List<String> soundStrArr = soundStr.split('=');
        soundMap[soundStrArr[0]] = soundStrArr[1];
        //  KesselRunApp.instance.soundManager.loadSoundIntoCache(soundStrArr[1]);
      }
    }

    /////////////////////////////////
    //// DO ANY MANUAL LOADING HERE
    /////////////////////////////////

    resourcesLoaded = true;

    if (callbackFn != null) {
      callbackFn();
    }
  }

  static Future<List<Sprite>> createSpritesFromSpriteSheet(String imageName, int width, int height, int columns, int rows) async {
    List<Sprite> sprites = [];

    double sw = width / columns;
    double sh = height / rows;

    for (int r = 0; r < rows; r++) {
      for (int c = 0; c < columns; c++) {
        sprites.add(await Sprite.load(imageName, srcPosition: Vector2(c * sw, r * sh), srcSize: Vector2(sw, sh)));
      }
    }

    return sprites;
  }

  static Sprite getSprite(String sprite) {
    if (spriteMap.containsKey(sprite)) {
      return spriteMap[sprite]!;
    } else {
      //  AppFoundation.log('RESOURCE MANAGER - MISSING SPRITE: ' + sprite.toLowerCase());
      return spriteMap['redx']!;
    }
  }

  static List<Sprite> getSpriteSheet(String spriteSheet) {
    if (spriteSheetMap.containsKey(spriteSheet)) {
      return spriteSheetMap[spriteSheet]!;
    } else {
      //AppFoundation.log('RESOURCE MANAGER - MISSING SPRITESHEET: ' + spriteSheet.toLowerCase());
      return [spriteMap['redx']!];
    }
  }

  static String getSoundFileFromKey(String soundKey) {
    if (soundMap.containsKey(soundKey)) {
      return soundMap[soundKey]!;
    } else {
      // AppFoundation.log('RESOURCE MANAGER - MISSING SOUND FILE: ' + soundKey);
      return '';
    }
  }
}
