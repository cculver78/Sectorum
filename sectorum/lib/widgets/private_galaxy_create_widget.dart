import 'dart:async';
import 'dart:convert';
import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class PrivateGalaxyCreateWidget extends StatefulWidget {
  final Function onSuccess;
  final Function onCancel;

  PrivateGalaxyCreateWidget({required this.onSuccess, required this.onCancel});

  @override
  _PrivateGalaxyCreateWidgetState createState() => _PrivateGalaxyCreateWidgetState();
}

class _PrivateGalaxyCreateWidgetState extends State<PrivateGalaxyCreateWidget> {
  SectorumApp app = SectorumApp.instance;
  TextEditingController nameController = TextEditingController();
  TextEditingController passwordController = TextEditingController();

  String selectedPreset = 'Casual Friends';
  List<String> presets = ['Casual Friends', 'PvE Friendly', 'Classic PvP'];

  bool isGenerating = false;
  String generateStatusMessage = '';
  Timer? pollTimer;
  int pollTicks = 0;

  @override
  void dispose() {
    pollTimer?.cancel();
    nameController.dispose();
    passwordController.dispose();
    super.dispose();
  }

  void startGeneration() async {
    String name = nameController.text.trim();
    if (name.isEmpty) {
      app.showSimpleMessageDialog('ERROR', 'GALAXY NAME IS REQUIRED.');
      return;
    }

    setState(() {
      isGenerating = true;
      generateStatusMessage = 'INITIALIZING GALAXY...';
      pollTicks = 0;
    });

    String result = await app.galaxyManager.createPrivateGalaxy(name, passwordController.text, selectedPreset);
    if (result == ProtocolCodes.SUCCESS) {
      pollStatus();
    } else {
      setState(() {
        isGenerating = false;
        generateStatusMessage = '';
      });
      app.showSimpleMessageDialog('ERROR', 'FAILED TO INITIALIZE GALAXY: $result');
    }
  }

  void pollStatus() {
    const int maxPollTicks = 150; // 5 minutes at 2-second intervals
    pollTimer = Timer.periodic(Duration(seconds: 2), (timer) async {
      pollTicks++;

      if (pollTicks >= maxPollTicks) {
        timer.cancel();
        if (mounted) {
          setState(() {
            generateStatusMessage = 'GENERATION TIMED OUT. CHECK BACK LATER OR CONTACT SUPPORT.';
          });
        }
        return;
      }

      String statusJson = await app.galaxyManager.getPrivateGalaxyStatus();
      if (statusJson == '"NONE"' || statusJson == 'NONE') {
        return; // wait
      }

      try {
        var map = jsonDecode(statusJson);
        String status = map['privateHostedStatus'] ?? '';

        if (status == 'active') {
          timer.cancel();
          widget.onSuccess();
        } else if (status == 'build_failed') {
          timer.cancel();
          setState(() {
            isGenerating = false;
            generateStatusMessage = '';
          });
          app.showSimpleMessageDialog('BUILD FAILED', 'THERE WAS AN ERROR GENERATING YOUR GALAXY. PLEASE CONTACT SUPPORT.');
        } else {
          // Still building
          setState(() {
            if (status != 'building' && status.isNotEmpty) {
              generateStatusMessage = status.toUpperCase();
            } else if (pollTicks > 90) { // 3 minutes
              generateStatusMessage = 'GENERATING GALAXY...\n\nGALAXY GENERATION IS STILL RUNNING. YOU CAN LEAVE THIS SCREEN AND COME BACK LATER.';
            } else {
              generateStatusMessage = 'GENERATING GALAXY... PLEASE WAIT.';
            }
          });
        }
      } catch (e) {
        print('Error parsing galaxy status during generation poll: $e');
      }
    });
  }

  String _getPresetDescription(String preset) {
    switch (preset) {
      case 'Casual Friends': return '500 Sectors, 200 Ports, 1,000 Turns/day, standard PvE threats, no PvP.';
      case 'PvE Friendly': return '1,000 Sectors, 400 Ports, 2,000 Turns/day, extreme PvE threats, no PvP.';
      case 'Classic PvP': return '1,000 Sectors, 400 Ports, 2,000 Turns/day, PvP enabled, PvE threats off.';
      default: return 'Preset controls PvE/PvP, sector count, port count, and turns/day.';
    }
  }

  @override
  Widget build(BuildContext context) {
    if (isGenerating) {
      return Container(
        width: 500,
        padding: EdgeInsets.all(app.standardPadding * 2),
        decoration: BoxDecoration(
          color: Colors.black87,
          border: Border.all(color: Colors.white24, width: 2),
          borderRadius: BorderRadius.circular(10),
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text(
              'BIG BANG IN PROGRESS',
              style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 24, color: Colors.greenAccent),
            ),
            SizedBox(height: app.standardPadding * 3),
            CircularProgressIndicator(color: Colors.greenAccent),
            SizedBox(height: app.standardPadding * 3),
            Text(
              generateStatusMessage,
              textAlign: TextAlign.center,
              style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 16, color: Colors.white),
            ),
            if (pollTicks > 90) ...[
              SizedBox(height: app.standardPadding * 3),
              AppButtonWidget('CLOSE', clickFn: widget.onCancel, width: 200)
            ]
          ],
        ),
      );
    }

    return Container(
      width: 500,
      padding: EdgeInsets.all(app.standardPadding * 2),
      decoration: BoxDecoration(
        color: Colors.black87,
        border: Border.all(color: Colors.white24, width: 2),
        borderRadius: BorderRadius.circular(10),
      ),
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Center(
            child: Text(
              'CREATE PRIVATE GALAXY',
              style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 24, color: Colors.greenAccent),
            ),
          ),
          SizedBox(height: app.standardPadding * 2),
          Text('GALAXY NAME:', style: TextStyle(fontFamily: Constants.GAME_FONT, color: Colors.white70)),
          SizedBox(height: 5),
          TextField(
            controller: nameController,
            style: TextStyle(fontFamily: 'Verdana', color: Colors.black),
            decoration: InputDecoration(
              filled: true,
              fillColor: Colors.white,
              border: OutlineInputBorder(),
              isDense: true,
            ),
          ),
          SizedBox(height: app.standardPadding * 2),
          Text('PASSWORD (OPTIONAL):', style: TextStyle(fontFamily: Constants.GAME_FONT, color: Colors.white70)),
          SizedBox(height: 5),
          TextField(
            controller: passwordController,
            style: TextStyle(fontFamily: 'Verdana', color: Colors.black),
            decoration: InputDecoration(
              filled: true,
              fillColor: Colors.white,
              border: OutlineInputBorder(),
              isDense: true,
            ),
          ),
          SizedBox(height: app.standardPadding * 2),
          Text('PRESET:', style: TextStyle(fontFamily: Constants.GAME_FONT, color: Colors.white70)),
          SizedBox(height: 5),
          Container(
            width: double.infinity,
            padding: EdgeInsets.symmetric(horizontal: 10),
            decoration: BoxDecoration(color: Colors.white, borderRadius: BorderRadius.circular(4)),
            child: DropdownButtonHideUnderline(
              child: DropdownButton<String>(
                value: selectedPreset,
                isExpanded: true,
                dropdownColor: Colors.grey[800],
                style: TextStyle(fontFamily: 'Verdana', color: Colors.black, fontSize: 16),
                selectedItemBuilder: (BuildContext context) {
                  return presets.map<Widget>((String item) {
                    return Container(
                      alignment: Alignment.centerLeft,
                      child: Text(item, style: TextStyle(color: Colors.black)),
                    );
                  }).toList();
                },
                items: presets.map((String value) {
                  return DropdownMenuItem<String>(
                    value: value,
                    child: Text(value, style: TextStyle(color: value == selectedPreset ? Colors.white : Colors.white70)),
                  );
                }).toList(),
                onChanged: (val) {
                  if (val != null) setState(() { selectedPreset = val; });
                },
              ),
            ),
          ),
          SizedBox(height: 10),
          Text(
            _getPresetDescription(selectedPreset),
            style: TextStyle(fontFamily: 'Verdana', fontSize: 12, color: Colors.grey),
          ),
          SizedBox(height: app.standardPadding * 3),
          Row(
            mainAxisAlignment: MainAxisAlignment.spaceEvenly,
            children: [
              AppButtonWidget('CANCEL', clickFn: widget.onCancel, width: 200),
              AppButtonWidget('CREATE', clickFn: startGeneration, width: 200),
            ],
          )
        ],
      ),
    );
  }
}
