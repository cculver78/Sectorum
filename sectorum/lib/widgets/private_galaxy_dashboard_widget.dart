import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';

class PrivateGalaxyDashboardWidget extends StatefulWidget {
  final Map<String, dynamic> statusData;
  final Function onRefresh;

  PrivateGalaxyDashboardWidget({required this.statusData, required this.onRefresh});

  @override
  _PrivateGalaxyDashboardWidgetState createState() => _PrivateGalaxyDashboardWidgetState();
}

class _PrivateGalaxyDashboardWidgetState extends State<PrivateGalaxyDashboardWidget> {
  SectorumApp app = SectorumApp.instance;
  bool confirmingDelete = false;
  bool deleting = false;
  bool changingPassword = false;
  bool editingPassword = false;
  final TextEditingController passwordController = TextEditingController();
  final TextEditingController passwordConfirmationController = TextEditingController();

  @override
  void dispose() {
    passwordController.dispose();
    passwordConfirmationController.dispose();
    super.dispose();
  }

  void _confirmDelete() {
    confirmingDelete = true;
    setState(() {});
  }

  void _beginPasswordChange() {
    passwordController.clear();
    passwordConfirmationController.clear();
    editingPassword = true;
    setState(() {});
  }

  void _cancelPasswordChange() {
    passwordController.clear();
    passwordConfirmationController.clear();
    editingPassword = false;
    setState(() {});
  }

  void _submitPasswordChange() {
    String password = passwordController.text.trim();
    if (password.isEmpty) {
      app.showFlushbarMessage('PASSWORD IS REQUIRED.');
      return;
    }
    if (password != passwordConfirmationController.text.trim()) {
      app.showFlushbarMessage('PASSWORDS DO NOT MATCH.');
      return;
    }

    _changePassword(password);
  }

  Future<void> _changePassword(String password) async {
    changingPassword = true;
    setState(() {});
    app.showBanner('CHANGING PASSWORD...');

    try {
      String result = await app.galaxyManager.updatePrivateGalaxyPassword(widget.statusData['galaxyID'], password);
      app.clearBanner();
      changingPassword = false;

      if (!mounted) {
        return;
      }

      if (result == ProtocolCodes.SUCCESS) {
        passwordController.clear();
        passwordConfirmationController.clear();
        editingPassword = false;
      }
      setState(() {});
      app.showFlushbarMessage(result == ProtocolCodes.SUCCESS ? 'GALAXY PASSWORD CHANGED.' : 'UNABLE TO CHANGE PASSWORD. PLEASE TRY AGAIN.');
    } catch (e) {
      app.clearBanner();
      changingPassword = false;
      if (mounted) setState(() {});
      app.showFlushbarMessage('PASSWORD CHANGE FAILED. PLEASE TRY AGAIN.');
    }
  }

  Future<void> _deleteGalaxy() async {
    int galaxyID = widget.statusData['galaxyID'];

    deleting = true;
    confirmingDelete = false;
    setState(() {});
    app.showBanner('DELETING GALAXY...');

    try {
      await app.galaxyManager.deleteGalaxy(galaxyID, (result) {
        app.clearBanner();

        if (result == ProtocolCodes.SUCCESS) {
          app.user.galaxies.remove(galaxyID);
          deleting = false;
          widget.onRefresh();
          app.closeDialog();
        } else {
          deleting = false;
          setState(() {});
          app.showFlushbarMessage('UNABLE TO DELETE GALAXY. PLEASE TRY AGAIN.');
        }
      });
    } catch (e) {
      app.clearBanner();
      deleting = false;
      if (mounted) setState(() {});
      app.showFlushbarMessage('DELETE FAILED. PLEASE TRY AGAIN.');
    }
  }

  Widget _dashboardButton(String text, {required bool disabled, required VoidCallback clickFn, String disabledMessage = ''}) {
    double width = app.standardButtonWidth;
    double height = app.standardButtonHeight;
    String buttonTexture = height / width > .75 ? 'buttontexturesquare.png' : 'buttontexturelandscape.png';

    return MouseRegion(
      cursor: disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
      child: GestureDetector(
        behavior: HitTestBehavior.opaque,
        onTap: () {
          if (disabled) {
            if (disabledMessage.isNotEmpty) {
              app.showFlushbarMessage(disabledMessage);
            }
            return;
          }
          clickFn();
        },
        child: Container(
          width: width,
          height: height,
          decoration: BoxDecoration(
            color: disabled ? Constants.BUTTON_COLOR_DISABLED : Constants.BUTTON_COLOR,
            border: Border.all(width: 1.5, color: Colors.white),
            borderRadius: BorderRadius.circular(5),
          ),
          child: Stack(
            fit: StackFit.expand,
            children: [
              Image.asset('assets/images/$buttonTexture', fit: BoxFit.fill),
              Center(
                child: Container(
                  width: width - 4,
                  height: height - 4,
                  decoration: BoxDecoration(border: Border.all(width: 1.0, color: Colors.black)),
                ),
              ),
              Center(
                child: Text(
                  text,
                  textAlign: TextAlign.center,
                  style: TextStyle(
                    fontFamily: Constants.GAME_FONT,
                    color: disabled ? Colors.white60 : Colors.white,
                    fontSize: 12 * app.fontSizeRatio,
                    shadows: Decorations.TEXT_SHADOW,
                  ),
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    String status = widget.statusData['privateHostedStatus'] ?? 'unknown';
    String galaxyName = widget.statusData['galaxyName'] ?? 'Unknown Galaxy';
    bool locked = widget.statusData['lockedForBilling'] ?? false;
    bool disabled = status == 'building' || deleting || changingPassword;

    String displayStatus = status.toUpperCase();
    Color statusColor = Colors.greenAccent;
    if (status == 'building') {
      displayStatus = 'GENERATING (BIG BANG)';
      statusColor = Colors.orangeAccent;
    } else if (status == 'build_failed') {
      displayStatus = 'BUILD FAILED';
      statusColor = Colors.redAccent;
    } else if (locked) {
      displayStatus = 'LOCKED (BILLING)';
      statusColor = Colors.redAccent;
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
              'YOUR PRIVATE GALAXY',
              style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 24, color: Colors.greenAccent),
            ),
          ),
          SizedBox(height: app.standardPadding * 2),
          Text(
            'NAME: $galaxyName',
            style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 16, color: Colors.white),
          ),
          SizedBox(height: app.standardPadding),
          Row(
            children: [
              Text(
                'STATUS: ',
                style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 16, color: Colors.white),
              ),
              Text(
                displayStatus,
                style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 16, color: statusColor, fontWeight: FontWeight.bold),
              ),
            ],
          ),
          SizedBox(height: app.standardPadding * 3),
          if (confirmingDelete) ...[
            Center(
              child: Text(
                'DELETE THIS GALAXY?',
                style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 16, color: Colors.yellowAccent, fontWeight: FontWeight.bold),
              ),
            ),
            SizedBox(height: app.standardPadding),
          ],
          if (editingPassword) ...[
            Text(
              'NEW PASSWORD:',
              style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 14, color: Colors.white70),
            ),
            SizedBox(height: 5),
            TextField(
              controller: passwordController,
              obscureText: true,
              maxLength: 40,
              style: TextStyle(fontFamily: 'Verdana', color: Colors.black),
              decoration: InputDecoration(
                filled: true,
                fillColor: Colors.white,
                border: OutlineInputBorder(),
                isDense: true,
                counterText: '',
              ),
            ),
            SizedBox(height: app.standardPadding),
            Text(
              'CONFIRM PASSWORD:',
              style: TextStyle(fontFamily: Constants.GAME_FONT, fontSize: 14, color: Colors.white70),
            ),
            SizedBox(height: 5),
            TextField(
              controller: passwordConfirmationController,
              obscureText: true,
              maxLength: 40,
              style: TextStyle(fontFamily: 'Verdana', color: Colors.black),
              decoration: InputDecoration(
                filled: true,
                fillColor: Colors.white,
                border: OutlineInputBorder(),
                isDense: true,
                counterText: '',
              ),
            ),
            SizedBox(height: app.standardPadding * 2),
          ],
          SizedBox(
            width: double.infinity,
            child: Wrap(
              alignment: WrapAlignment.center,
              runAlignment: WrapAlignment.center,
              spacing: app.standardPadding,
              runSpacing: app.standardPadding,
              children: confirmingDelete
                  ? [
                      _dashboardButton(
                        'YES',
                        disabled: deleting,
                        clickFn: _deleteGalaxy,
                      ),
                      _dashboardButton(
                        'NO',
                        disabled: deleting,
                        clickFn: () {
                          confirmingDelete = false;
                          setState(() {});
                        },
                      ),
                    ]
                  : editingPassword
                      ? [
                          _dashboardButton(
                            changingPassword ? 'CHANGING...' : 'SAVE PASSWORD',
                            disabled: changingPassword,
                            clickFn: _submitPasswordChange,
                          ),
                          _dashboardButton(
                            'CANCEL',
                            disabled: changingPassword,
                            clickFn: _cancelPasswordChange,
                          ),
                        ]
                      : [
                      _dashboardButton(
                        changingPassword ? 'CHANGING...' : 'CHANGE PASSWORD',
                        disabled: deleting || changingPassword,
                        clickFn: _beginPasswordChange,
                        disabledMessage: 'PLEASE WAIT FOR THE CURRENT ACTION TO FINISH.',
                      ),
                          _dashboardButton(
                            deleting ? 'DELETING...' : 'DELETE',
                            disabled: disabled,
                            clickFn: _confirmDelete,
                          ),
                          _dashboardButton(
                            'CLOSE',
                            disabled: deleting || changingPassword,
                            clickFn: () {
                              app.closeDialog();
                            },
                          ),
                        ],
            ),
          )
        ],
      ),
    );
  }
}
