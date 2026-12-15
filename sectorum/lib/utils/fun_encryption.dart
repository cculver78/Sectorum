// This class is meant to do non-critical encryption; do NOT use it for serious data
import 'dart:math';

class FunEncryption {
  static int getFunEncryptKey(String seed) {
    int key = 0;

    // note: we were going to get fancier  here with different odd/even values, but for now, we just want to leave it simple
    for (int i = 0; i < seed.length; i++) {
      if (i % 2 == 0) {
        key += 1;
      } else {
        key += i;
      }
    }

    return key;
  }

  static String doFunEncrypt(String data, String seed, [String specialsOverride = '']) {
    String encStr = '';

    int key = getFunEncryptKey(seed);

    Random rnd = Random();

    String specials = specialsOverride.isNotEmpty ? specialsOverride : '%';
    // '._%*!@^#|';

    String keyStr = key.toString();
    for (int i = keyStr.length - 1; i >= 0; i--) {
      encStr += keyStr[i];
    }

    // rnd char
    encStr += specials[rnd.nextInt(specials.length)];

    //CHAR1CHAR2CHARVALUE

    for (int i = 0; i < data.length; i++) {
      int c = data.codeUnitAt(i);

      c += key;

      String cStr = c.toString();

      if (i % 2 == 0) {
        // char count is c2 - c1
        int c2 = rnd.nextInt(5) + 5;
        int c1 = c2 - cStr.length;

        encStr += c1.toString() + c2.toString() + cStr;
      } else {
        // char count is c1 - c2
        int c1 = rnd.nextInt(5) + 5;
        int c2 = c1 - cStr.length;

        encStr += c1.toString() + c2.toString() + cStr;
      }

      // rnd char
      int rndc = rnd.nextInt(100);
      if (rndc < 40) {
        encStr += specials[rnd.nextInt(specials.length)];
      }
    }

    return encStr;
  }

  // encryption sample:
  // 6_58129644058109851032511563107577764917979867435405364_5740756236107535868577555_25106646268549760356197405750_5340251116311636111961226911163103%361145212135405364684053802511174116251268640%4650754047122_74111691155210747121648225117851033610696107.3610686406864%534035627540_35505340691215212247103_851203612275745811152108581089611158105961235811485122361279740.79649740685697404650%534047121631074711452107361058512258107_961066881521162511185109691108512246409764794097574640535046408512336121631073574851274711652103361155211158105%978958107631075810697407964.75405812263120691235210757406450794085114361039612147122758258107_741244710752114467352117.36115.851183611463107471225210769106974068648640466275404650.754036121%52105581178512047107754079647540795575613561755879407550464063115%471238511469122851116911885114361118510725120864068646440.35556440685053402512074107691158510358111851164711196116471095382691116312447107_9612168407564794097563540%6450354074122%69117%7412258103851147983741174711696121251226310758120961213581%521113611474114_2510763106%6840646479406454574086507940_74122251175212247103741144672%851175812196121251076312146817411136114521146910796106684075644640_8654%3540645057409612236120631073610385121471237412047107631214673521172511496114_3610752105361225210736106.6440_466464406840%755035409612147107.52114691075210536122.7410747106977969122741072511574121685586406864_6440.57555354575486545740865035409610369122.741223612074111691047412369122741077974851032512274103795597406864.6440575597506855975057545350%57547550.6854535057565354%464097503540%8512125107_631142510774105361227410725106537936122851075811552121.7956754035647540465675546854%865468406450574074103_6912252122%6912074111361046312325122.6310746747410358122.741037956644046649740%5756535046559750575475503554975035548650.685653543540975046406312169107_52114251078510547122631076910686795812285107_251157412179579740356497407957535479546454464075505740961034712274122581208511147104%74123251228510757747410336122_63103.57578640_686486404657975046559750_685453507954755057545350575697543540645079405212169107.63114581075210547122%7410747106.867969122741076911596121685897404664754079586454_68546454%46406450574096103361227412269120631114710496123%691227410746748510358122851036858974079649740_575875504655645035547550355453507954755057568654574052131

  static String doFunDecrypt(String data) {
    try {
      String decStr = '';

      String specials = '._%*!@^#|';

      int lowestKeyIdx = 999999;

      for (int i = 0; i < specials.length; i++) {
        String s = specials[i];

        int sidx = data.indexOf(s);

        if (sidx != -1 && sidx < lowestKeyIdx) {
          lowestKeyIdx = sidx;
        }
      }

      String reversedKey = data.substring(0, lowestKeyIdx);
      String keyStr = '';
      for (int i = reversedKey.length - 1; i >= 0; i--) {
        keyStr += reversedKey[i];
      }

      int key = int.parse(keyStr);

      data = data.substring(lowestKeyIdx + 1);

      for (int i = 0; i < specials.length; i++) {
        String s = specials[i];

        data = data.replaceAll(s, '');
      }

      // now we have data string with sequences c1c2ch

      int currPos = 0;
      bool c2bigger = true;

      do {
        int c1 = int.parse(data[currPos]);
        int c2 = int.parse(data[currPos + 1]);

        int len = c2bigger ? c2 - c1 : c1 - c2;

        String charCodeStr = data.substring(currPos + 2, currPos + 2 + len);

        int rawCode = int.parse(charCodeStr);
        int letterCode = rawCode - key;

        decStr += String.fromCharCode(letterCode);

        currPos = currPos + 2 + len;

        if (currPos >= data.length) {
          break;
        }

        c2bigger = !c2bigger;
      } while (currPos >= 0);

      return decStr;
    } catch (ex) {
      return data;
    }
  }
}
