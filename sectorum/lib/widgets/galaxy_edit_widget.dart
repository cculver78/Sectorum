import 'dart:math' as math;

import 'package:flutter/material.dart';
import 'package:http/http.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/fun_encryption.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class GalaxyEditWidget extends StatefulWidget {
  @override
  State<GalaxyEditWidget> createState() => _GalaxyEditWidgetState();

  int galaxyID = 0;
  Function closeFn;

  GalaxyEditWidget(this.galaxyID, this.closeFn);
}

class _GalaxyEditWidgetState extends State<GalaxyEditWidget> with TickerProviderStateMixin {
  SectorumApp app = SectorumApp.instance;

  TabController? tabController;
  bool loading = true;
  String loadError = '';

  Galaxy galaxy = Galaxy();

  Map<String, TextEditingController> textFieldControllers = {};
  Map<String, FocusNode> focusNodes = {};
  Map<String, double> textFieldWidths = {};
  Map<String, String> textFieldTypes = {};
  Map<String, String> textFieldLabels = {};

  Map<String, List<String>> textFields = {};

  bool submitting = false;
  bool deleting = false;

  String selectedTab = 'root';

  bool _piratesDirty = false;
  bool _aliensDirty = false;
  bool _applyingPopulationDefaults = false;

  @override
  void initState() {
    super.initState();
    loadGalaxy();
  }

  Future<void> loadGalaxy() async {
    if (mounted) {
      setState(() {
        loading = true;
        loadError = '';
      });
    }

    try {
      Galaxy loadedGalaxy = await app.galaxyManager.reloadGalaxy(widget.galaxyID, true, '');
      if (!mounted) return;
      if (!loadedGalaxy.isValid) {
        setState(() {
          loading = false;
          loadError = 'Galaxy configuration could not be loaded.';
        });
        return;
      }

      clearFormState();
      galaxy = loadedGalaxy;

      String initialPassword = '';
      if (galaxy.password.isNotEmpty) {
        try {
          initialPassword = FunEncryption.doFunDecrypt(galaxy.password);
        } catch (_) {
          initialPassword = '';
        }
      }

      initTextField('root', 'galaxyName', 'Galaxy Name', galaxy.galaxyName, true, 'text');
      initTextField('root', 'seed', 'Seed', galaxy.seed.toString(), true, 'integer');
      initTextField('root', 'bigBangComplete', 'Big Bang Complete', galaxy.bigBangComplete ? '1' : '0', false, 'readonly');
      initTextField('root', 'eliminationMode', 'Elimination Mode', galaxy.eliminationMode.toString(), false, 'integer');
      initTextField('root', 'private', 'Private Game', (galaxy.privateGame || initialPassword.isNotEmpty) ? '1' : '0', false, 'bit');
      initTextField('root', 'resetpassword', 'Reset Password', '0', false, 'bit');
      initTextField('root', 'password', 'Password', initialPassword, true, 'password');
      initTextField('root', 'description', 'Description', galaxy.description, true, 'text');
      initTextField('root', 'version', 'API Version', galaxy.version, false, 'text');
      initTextField('root', 'readyForJoin', 'Ready For Join', galaxy.readyForJoin ? '1' : '0', false, 'bit');
      initTextField('root', 'locked', 'Locked', galaxy.locked ? '1' : '0', false, 'bit');
      initTextField('root', 'closed', 'Closed', galaxy.closed ? '1' : '0', false, 'bit');
      initTextField('root', 'gameOver', 'Game Over', galaxy.gameOver ? '1' : '0', false, 'bit');

      for (String propType in galaxy.propertyTypes.keys) {
        List<String> propTypeNames = galaxy.propertyTypes[propType]!.split(',');
        propTypeNames.sort();

        for (String ptn in propTypeNames) {
          if (ptn == 'numberOfPlanets') {
            continue;
          }

          String displayName = StringUtil.formatVariableNameForDisplay(ptn);
          if (ptn == 'planetsPerGalaxyPct') {
            displayName = '% Planets Per Galaxy';
          } else if (displayName.startsWith('Item ')) {
            displayName = displayName.replaceAll('Item ', '');
          }

          String type = 'text';

          if (!galaxy.properties.containsKey(ptn)) {
            continue;
          }

          String val = galaxy.properties[ptn]!;

          double? doubleVal = double.tryParse(val);

          if (doubleVal != null) {
            if (val.contains('.')) {
              type = 'integer'; // we need to rename the prop to "number" instead of integer
            } else {
              type = 'integer';
            }
          }

          initTextField(propType, ptn, displayName, galaxy.properties[ptn]!, false, type);
        }
      }

      tabController = TabController(
        initialIndex: 0,
        animationDuration: Duration.zero,
        length: galaxy.propertyTypes.length + 1,
        vsync: this,
      );
      selectedTab = 'root';

      _piratesDirty = false;
      _aliensDirty = false;

      if (textFieldControllers.containsKey('piratesPer100Sectors')) {
        textFieldControllers['piratesPer100Sectors']!.addListener(() {
          if (!_applyingPopulationDefaults) {
            _piratesDirty = true;
          }
          if (mounted) setState(() {});
        });
      }
      if (textFieldControllers.containsKey('roamingAliensPer100Sectors')) {
        textFieldControllers['roamingAliensPer100Sectors']!.addListener(() {
          if (!_applyingPopulationDefaults) {
            _aliensDirty = true;
          }
          if (mounted) setState(() {});
        });
      }
      if (textFieldControllers.containsKey('numberOfSectors')) {
        textFieldControllers['numberOfSectors']!.addListener(() {
          if (mounted) setState(() {});
        });
      }
      if (textFieldControllers.containsKey('pvpEnabled')) {
        textFieldControllers['pvpEnabled']!.addListener(_onSecurityOrThreatChanged);
      }
      if (textFieldControllers.containsKey('pveThreatLevel')) {
        textFieldControllers['pveThreatLevel']!.addListener(_onSecurityOrThreatChanged);
      }

      setState(() {
        loading = false;
      });
    } catch (error, stackTrace) {
      if (!mounted) return;
      app.log('GALAXY CONFIGURATION LOAD ERROR: $error\n$stackTrace');
      setState(() {
        loading = false;
        loadError = 'Galaxy configuration could not be loaded. Please try again.';
      });
    }
  }

  void _onSecurityOrThreatChanged() {
    if (_applyingPopulationDefaults) return;

    String pvpStr = textFieldControllers['pvpEnabled']?.text ?? '1';
    String threatStr = textFieldControllers['pveThreatLevel']?.text ?? '1';

    int pvp = int.tryParse(pvpStr) ?? 1;
    int threat = int.tryParse(threatStr) ?? 1;

    double defaultPirates = 4.0;
    double defaultAliens = 20.0;

    if (pvp == 0) {
      if (threat >= 2) {
        defaultPirates = 9.0;
        defaultAliens = 12.0;
      } else {
        defaultPirates = 6.0;
        defaultAliens = 8.0;
      }
    }

    _applyingPopulationDefaults = true;
    if (!_piratesDirty && textFieldControllers.containsKey('piratesPer100Sectors')) {
      textFieldControllers['piratesPer100Sectors']!.text = defaultPirates.toString();
    }
    if (!_aliensDirty && textFieldControllers.containsKey('roamingAliensPer100Sectors')) {
      textFieldControllers['roamingAliensPer100Sectors']!.text = defaultAliens.toString();
    }
    _applyingPopulationDefaults = false;
  }

  void clearFormState() {
    tabController?.dispose();
    tabController = null;
    for (TextEditingController controller in textFieldControllers.values) {
      controller.dispose();
    }
    for (FocusNode focusNode in focusNodes.values) {
      focusNode.dispose();
    }
    textFieldControllers.clear();
    focusNodes.clear();
    textFieldWidths.clear();
    textFieldTypes.clear();
    textFieldLabels.clear();
    textFields.clear();
  }

  @override
  void dispose() {
    clearFormState();
    super.dispose();
  }

  void initTextField(String tabName, String key, String name, String value, bool largeField, String type) {
    textFieldControllers[key] = TextEditingController(text: value);
    textFieldLabels[key] = name;
    focusNodes[key] = FocusNode();
    textFieldWidths[key] = largeField ? app.screenWidth * .125 : app.screenWidth * .075;
    textFieldTypes[key] = type;

    if (!textFields.containsKey(tabName)) {
      textFields[tabName] = [];
    }

    textFields[tabName]!.add(key);

    focusNodes[key]!.addListener(() {
      TextEditingController tec = textFieldControllers[key]!;
      if (type == 'integer') {
        tec.text = StringUtil.removeNonNumericCharacters(tec.text);
      } else if (type == 'bit') {
        if (tec.text != '0' && tec.text != '1') {
          tec.text = '0';
        }
      }
      tec.selection = TextSelection(baseOffset: 0, extentOffset: tec.value.text.length);
    });
  }

  void fixIntegerFields() {
    for (String key in textFieldControllers.keys) {
      TextEditingController tec = textFieldControllers[key]!;
      String fieldType = textFieldTypes[key]!;

      if (fieldType == 'integer') {
        tec.text = StringUtil.removeNonNumericCharacters(tec.text);

        if (tec.text.isEmpty) {
          tec.text = '0';
        }
      } else if (fieldType == 'bit') {
        tec.text = tec.text.replaceAll('.', '');
        if (tec.text != '0' && tec.text != '1') {
          tec.text = '0';
        }
      }
    }
  }

  List<Widget> getTextFieldRows(int col, String tabName, double panelWidth) {
    List<Widget> widgets = [];

    if (!galaxy.isValid) {
      return [];
    }

    List<String> fields = textFields[tabName] ?? [];
    bool useTwoCols = fields.length > 20 && panelWidth >= 720;
    double rowWidth = useTwoCols ? (panelWidth - app.standardPadding) * .5 : panelWidth;
    double rowHeight = TextStyles.MEDIUM_FONT_SIZE * (selectedTab == 'root' ? 2 : 1.5);
    double labelWidth = rowWidth * .58;
    double fieldWidth = math.max(96, math.min(rowWidth * .38, 220));

    int min = 0;
    int max = fields.length;

    if (useTwoCols) {
      if (col == 1) {
        min = 0;
        max = (fields.length / 2.0).floor() + 1;
      } else {
        min = (fields.length / 2.0).floor() + 1;
        max = fields.length;
      }
    }

    if (col == 2 && !useTwoCols) {
      return [];
    }

    for (int i = min; i < max; i++) {
      String key = fields[i];
      TextEditingController tec = textFieldControllers[key]!;
      String label = textFieldLabels[key]!;
      if (key == 'piratesPer100Sectors' || key == 'roamingAliensPer100Sectors') {
        int numberOfSectors = int.tryParse(textFieldControllers['numberOfSectors']?.text ?? '1000') ?? 1000;
        double density = double.tryParse(tec.text) ?? 0.0;
        int target = (numberOfSectors / 100.0 * density).ceil();
        label = "$label (Target: $target)";
      }
      FocusNode focusNode = focusNodes[key]!;
      String fieldType = textFieldTypes[key]!;

      if (fieldType == 'spacer') {
        widgets.add(SizedBox(height: app.standardPadding * 3));
      } else if (fieldType == 'label') {
        widgets.add(
          Container(
            width: rowWidth,
            height: rowHeight,
            margin: EdgeInsets.fromLTRB(0, app.standardPadding, 0, 0),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                Container(
                  width: labelWidth,
                  height: rowHeight,
                  alignment: Alignment.centerLeft,
                  child: Text(
                    label,
                    textAlign: TextAlign.left,
                    style: TextStyles.DISPLAY_TEXT_MEDIUM,
                  ),
                ),
                Container(
                  width: fieldWidth,
                  height: rowHeight,
                  alignment: Alignment.centerLeft,
                  child: Text(
                    '',
                    textAlign: TextAlign.left,
                    style: TextStyles.DISPLAY_TEXT_MEDIUM,
                  ),
                ),
              ],
            ),
          ),
        );
      } else {
        int maxLength = 100;
        int maxLines = 1;
        int minLines = 1;

        if (key == 'description') {
          maxLength = 1000;
        }

        widgets.add(
          Container(
            width: rowWidth,
            height: rowHeight * maxLines,
            margin: EdgeInsets.fromLTRB(0, app.standardPadding, 0, 0),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                Container(
                  width: labelWidth,
                  height: rowHeight,
                  alignment: Alignment.centerLeft,
                  child: Text(
                    label + ':',
                    textAlign: TextAlign.left,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyles.DISPLAY_TEXT_MEDIUM,
                  ),
                ),
                Container(
                  width: fieldWidth,
                  height: rowHeight,
                  alignment: Alignment.centerLeft,
                  child: GestureDetector(
                    onTap: () {
                      if (fieldType == 'bit') {
                        if (tec.text == '1') {
                          tec.text = '0';
                        } else {
                          tec.text = '1';
                        }
                      }
                    },
                    child: SizedBox(
                      width: fieldWidth,
                      height: rowHeight,
                      child: TextField(
                        controller: tec,
                        focusNode: focusNode,
                        decoration: const InputDecoration(
                          hintText: '',
                          hintStyle: TextStyle(color: Colors.grey, fontSize: 18, fontFamily: 'Verdana'),
                          isDense: true,
                          labelText: '',
                          border: InputBorder.none,
                          fillColor: Colors.white,
                          counterText: '',
                          floatingLabelBehavior: FloatingLabelBehavior.always,
                          filled: true,
                        ),
                        style: TextStyle(color: submitting || deleting ? Colors.grey : Colors.black, fontSize: 18, fontFamily: 'Verdana'),
                        keyboardType: fieldType == 'text' || fieldType == 'password' ? TextInputType.text : TextInputType.number,
                        autocorrect: false,
                        autofocus: key == 'galaxyName',
                        cursorColor: Colors.black,
                        obscureText: fieldType == 'password',
                        textAlign: TextAlign.left,
                        textAlignVertical: TextAlignVertical.top,
                        maxLines: maxLines,
                        maxLength: fieldType == 'bit' ? 1 : maxLength,
                        enabled: !submitting && !deleting && fieldType != 'bit' && fieldType != 'readonly',
                        textInputAction: TextInputAction.next,
                        scrollPadding: EdgeInsets.all(0),
                        onTapOutside: (event) {
                          fixIntegerFields();
                        },
                      ),
                    ),
                  ),
                ),
              ],
            ),
          ),
        );
      }
    }

    return widgets;
  }

  List<Widget> getTabSelectors(double panelWidth, double tabHeight) {
    List<Widget> tabs = [];

    List<String> tabNames = [...galaxy.propertyTypes.keys];
    tabNames.insert(0, 'root');

    double tabWidth = math.max(112, math.min(190, (panelWidth - (app.standardPadding * 4)) / 5));

    for (String tabName in tabNames) {
      tabs.add(
        MouseRegion(
          cursor: selectedTab == tabName ? SystemMouseCursors.basic : SystemMouseCursors.click,
          child: GestureDetector(
            onTap: () {
              setState(() {
                selectedTab = tabName;
                tabController?.index = tabNames.indexOf(tabName);
              });
            },
            child: Container(
              width: tabWidth,
              height: math.max(34, tabHeight * .8),
              decoration: BoxDecoration(
                border: Border.all(width: 1.0, color: Colors.white),
                color: selectedTab == tabName ? Colors.blue : Colors.blue[200],
              ),
              margin: EdgeInsets.fromLTRB(0, 0, app.standardPadding, 5),
              alignment: Alignment.center,
              child: Text('#' + tabName.toUpperCase(), style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
            ),
          ),
        ),
      );
    }

    return tabs;
  }

  List<Widget> getTabViews(double panelWidth, double bodyHeight) {
    List<Widget> tabViews = [];

    List<String> tabNames = [...galaxy.propertyTypes.keys];
    tabNames.insert(0, 'root');

    for (String tabName in tabNames) {
      List<String> fields = textFields[tabName] ?? [];
      tabViews.add(SizedBox(
          width: panelWidth,
          height: bodyHeight,
          child: SingleChildScrollView(
            child: ConstrainedBox(
              constraints: BoxConstraints(minHeight: bodyHeight),
              child: SizedBox(
                width: panelWidth,
                child: Row(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: getTextFieldRows(1, tabName, panelWidth),
                    ),
                    if (fields.length > 20 && panelWidth >= 720) SizedBox(width: app.standardPadding),
                    Column(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: getTextFieldRows(2, tabName, panelWidth),
                    ),
                  ],
                ),
              ),
            ),
          ),
        ));
    }

    return tabViews;
  }

  Widget buildLoadState(double availableWidth, double availableHeight) {
    bool failed = loadError.isNotEmpty;
    return Container(
      width: availableWidth,
      height: availableHeight,
      color: Colors.transparent,
      padding: EdgeInsets.all(app.standardPadding * 4),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.center,
        children: [
          Text('GALAXY CONFIGURATION', style: TextStyles.DISPLAY_TITLE, textAlign: TextAlign.center),
          SizedBox(height: app.standardPadding * 4),
          if (!failed) ...[
            const CircularProgressIndicator(color: Colors.greenAccent),
            SizedBox(height: app.standardPadding * 3),
            Text('LOADING GALAXY CONFIGURATION', style: TextStyles.DISPLAY_TEXT_MEDIUM, textAlign: TextAlign.center),
          ] else ...[
            Text(loadError, style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.redAccent), textAlign: TextAlign.center),
            SizedBox(height: app.standardPadding * 3),
            Wrap(
              alignment: WrapAlignment.center,
              spacing: app.standardPadding,
              runSpacing: app.standardPadding,
              children: [
                AppButtonWidget('RETRY', width: app.standardButtonWidth, height: app.standardButtonHeight, clickFn: loadGalaxy),
                AppButtonWidget('CLOSE', width: app.standardButtonWidth, height: app.standardButtonHeight, clickFn: widget.closeFn),
              ],
            ),
          ],
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(
      builder: (context, constraints) {
        double availableWidth = constraints.maxWidth.isFinite && constraints.maxWidth > 0 ? constraints.maxWidth : app.screenWidth;
        double availableHeight = constraints.maxHeight.isFinite && constraints.maxHeight > 0 ? constraints.maxHeight : app.screenHeight;
        if (loading || loadError.isNotEmpty || !galaxy.isValid || tabController == null) {
          return buildLoadState(availableWidth, availableHeight);
        }
        double padding = app.standardPadding * 2;
        double panelWidth = math.max(320, availableWidth - (padding * 2));
        double panelHeight = math.max(360, availableHeight - (padding * 2));
        double headerHeight = TextStyles.DISPLAY_TITLE.fontSize! * 1.7;
        double footerHeight = math.max(92, math.min(panelHeight * .22, 150));
        double tabHeight = math.max(42, panelHeight * .08);
        double bodyHeight = panelHeight - headerHeight - footerHeight - tabHeight;
        double shortButtonWidth = math.max(112, math.min(170, panelWidth * .18));
        double longButtonWidth = math.max(132, math.min(190, panelWidth * .2));
        double buttonHeight = math.max(38, math.min(52, panelWidth * .045));

        return Container(
          width: availableWidth,
          height: availableHeight,
          color: Colors.transparent,
          padding: EdgeInsets.all(padding),
          child: SizedBox(
            width: panelWidth,
            height: panelHeight,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                Container(
                  width: panelWidth,
                  height: headerHeight,
                  alignment: Alignment.center,
                  child: Text(
                    galaxy.galaxyName.toUpperCase() + ' - GALAXY CONFIGURATION',
                    textAlign: TextAlign.center,
                    overflow: TextOverflow.ellipsis,
                    style: TextStyles.DISPLAY_TITLE,
                  ),
                ),
                Container(
                  width: panelWidth,
                  height: tabHeight,
                  child: SingleChildScrollView(
                    scrollDirection: Axis.horizontal,
                    child: Row(
                      mainAxisAlignment: MainAxisAlignment.start,
                      crossAxisAlignment: CrossAxisAlignment.end,
                      children: getTabSelectors(panelWidth, tabHeight),
                    ),
                  ),
                ),
                Container(
                  width: panelWidth,
                  height: bodyHeight,
                  color: Colors.black87,
                  child: TabBarView(
                    controller: tabController,
                    children: getTabViews(panelWidth, bodyHeight),
                  ),
                ),
                Container(
                  width: panelWidth,
                  height: footerHeight,
                  alignment: Alignment.center,
                  child: Wrap(
                    alignment: WrapAlignment.center,
                    runAlignment: WrapAlignment.center,
                    spacing: app.standardPadding,
                    runSpacing: app.standardPadding,
                    children: [
                      AppButtonWidget(
                        submitting ? 'SUBMITTING...' : 'SAVE',
                        width: shortButtonWidth,
                        height: buttonHeight,
                        disabled: submitting || deleting,
                        clickFn: () {
                          fixIntegerFields();

                      String data = 'galaxyID=' + galaxy.galaxyID.toString();

                      for (String key in textFieldControllers.keys) {
                        TextEditingController tec = textFieldControllers[key]!;
                        String type = textFieldTypes[key]!;

                        if (type == 'label' || type == 'spacer' || type == 'readonly') {
                          continue;
                        }

                        String text = tec.text;

                        if (type == 'text' || type == 'password') {
                          text = text.replaceAll('|', '');
                          text = text.replaceAll('¦', '');
                          text = text.replaceAll('=', '');
                          text = text.replaceAll('<', '');
                          text = text.replaceAll('>', '');
                          text = text.replaceAll('\'', '');
                          text = text.replaceAll('"', '');
                          text = text.replaceAll('&', '');
                          text = text.replaceAll('\n', '');
                          text = text.replaceAll(Constants.TW_SEPARATOR, '');
                        }

                        if (key == 'resetpassword' && textFieldControllers['password'] != null) {
                          if (textFieldControllers['password']!.text.trim().isEmpty) {
                            text = '1';
                          }
                        }

                        if (key == 'private' && textFieldControllers['password'] != null) {
                          if (textFieldControllers['password']!.text.trim().isEmpty) {
                            text = '0';
                          } else {
                            text = '1';
                          }
                        }

                        if (type == 'password') {
                          if (text.trim().isNotEmpty) {
                            text = FunEncryption.doFunEncrypt(text.trim(), galaxy.galaxyID.toString());
                          } else {
                            text = '';
                          }
                        }

                        if (data.isNotEmpty) {
                          data += '¦';
                        }

                        data += key + '=' + text.trim();
                      }

                      submitting = true;

                      setState(() {});

                      Future.delayed(Duration(milliseconds: 500), () {
                        app.galaxyManager.updateGalaxy(galaxy.galaxyID, data, (result) async {
                          submitting = false;

                          String versionSuffix = '_' + Constants.APP_VERSION.replaceAll('.', '_');
                          String galaxyFile = 'sectorum_gx' + galaxy.galaxyID.toString() + '_' + galaxy.dataVersion.toString() + versionSuffix + '.json';

                          await app.galaxyManager.reloadGalaxy(galaxy.galaxyID, true, galaxyFile);
                          await app.galaxyManager.getGalaxyNames(true);

                          widget.closeFn();

                          app.notifier.rebuildAll();
                        });
                      });
                        },
                      ),
                      AppButtonWidget(
                        'CLOSE',
                        width: shortButtonWidth,
                        height: buttonHeight,
                        disabled: submitting || deleting,
                        clickFn: () {
                          widget.closeFn();
                        },
                      ),
                      AppButtonWidget(
                        'CLEAR CACHE',
                        width: longButtonWidth,
                        height: buttonHeight,
                        disabled: submitting || deleting,
                        clickFn: () {
                          SectorumGame game = SectorumGame();
                          app.showSimpleDialog('CONFIRM', 'CLEAR GALAXY CACHE?', ['YES', 'NO'], (btn) async {
                            if (btn == 'YES') {
                              game.actionInProgress = true;

                          app.showBanner('CLEARING CACHE...'); // NOTE: showBanner schedules a rebuildAll in the queue

                          Future.delayed(Duration(milliseconds: 500), () {
                            app.galaxyManager.clearGalaxyCache(galaxy.galaxyID, (result) {
                              game.actionInProgress = false;
                              app.galaxyManager.getGalaxyNames(true);
                              app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                            });
                          });
                        }
                      }, topLeftImage: 'assets/images/warningicon.png', topRightImage: 'assets/images/warningicon.png');
                        },
                      ),
                      AppButtonWidget(
                        'RUN EXTURN',
                        width: longButtonWidth,
                        height: buttonHeight,
                        disabled: submitting || deleting,
                        clickFn: () {
                          SectorumGame game = SectorumGame();
                          app.showSimpleDialog('WARNING! IRREVERISBLE ACTION!', 'RUN EXTURN FOR THIS GALAXY?', ['YES', 'NO'], (btn) async {
                            if (btn == 'YES') {
                              game.actionInProgress = true;

                          app.showBanner('RUNNING EXTURN...'); // NOTE: showBanner schedules a rebuildAll in the queue

                          await app.galaxyManager.runExturn(galaxy.galaxyID, (result) async {
                            game.actionInProgress = false;
                            app.clearBanner(); // NOTE: clearBanner schedules a rebuildAll in the queue
                          });
                        }
                      }, topLeftImage: 'assets/images/warningicon.png', topRightImage: 'assets/images/warningicon.png');
                        },
                      ),
                      AppButtonWidget(
                        deleting ? 'DELETING...' : 'DELETE',
                        width: shortButtonWidth,
                        height: buttonHeight,
                        disabled: submitting || deleting,
                        clickFn: () {
                          app.showSimpleDialog('WARNING! IRREVERISBLE ACTION!', 'DELETE THIS GALAXY?', ['YES', 'NO'], (btn) async {
                            if (btn == 'YES') {
                              if (SectorumApp.SERVER_URL.contains('sectorum.net')) {
                                app.showSimpleDialog('WARNING! IRREVERISBLE ACTION! SECOND WARNING!', 'YOU ARE ABOUT TO DELETE A PRODUCTION GALAXY! CONTINUE?', ['YES', 'NO'], (btn2) async {
                                  if (btn2 == 'YES') {
                                    await app.galaxyManager.resetGalaxy(galaxy.galaxyID, () async {
                                      await app.galaxyManager.deleteGalaxy(galaxy.galaxyID, (result) {
                                        app.user.galaxies.remove(galaxy.galaxyID);
                                        widget.closeFn();
                                      });
                                    });
                                  }
                                });
                              } else {
                                await app.galaxyManager.resetGalaxy(galaxy.galaxyID, () async {
                                  await app.galaxyManager.deleteGalaxy(galaxy.galaxyID, (result) {
                                    app.user.galaxies.remove(galaxy.galaxyID);
                                    widget.closeFn();
                                  });
                                });
                              }
                            }
                          }, topLeftImage: 'assets/images/warningicon.png', topRightImage: 'assets/images/warningicon.png');
                        },
                      ),
                    ],
                  ),
                ),
              ],
            ),
          ),
        );
      },
    );
  }
}
