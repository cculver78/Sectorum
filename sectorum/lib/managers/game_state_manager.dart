import 'package:flutter/material.dart';
import 'package:sectorum/sectorum_game.dart';

/// Manages UI state, display modes, and action flags.
class GameStateManager {
  final SectorumGame game;

  GameStateManager(this.game);

  // Display state
  String display = 'sector';
  String displaySubMode = '';
  Map<String, dynamic> displayArgs = {};
  int activeMfd = 1;
  String activeMenu = 'main';
  String activeOperationsTab = 'SHIPS';

  // MFD state
  String mfd1 = 'nav';
  String mfd2 = 'ops';
  String mfd3 = 'status';
  int mfd3Page = 1;
  bool mfdImageMode = false;

  // Action flags
  bool actionInProgress = false;
  bool dockingAttemptInProgress = false;
  bool disembarkingAttemptInProgress = false;
  bool landingAttemptInProgress = false;
  bool launchAttemptInProgress = false;
  bool gameOver = false;

  // Notifications
  bool newSubspaceMail = false;
  bool newSubspaceRadioMessage = false;
  bool operationsDataOutOfDate = true;

  // Custom overlays
  Widget? customWidgetOverlay;
  bool showingCustomWidgetOverlay = false;
  Widget? customWidgetOverlay2;
  bool showingCustomWidgetOverlay2 = false;

  // Messaging state
  bool inboxMode = true;
  bool globalRadioMode = true;
  int currentPMPlayerID = -1;
  String currentPMPlayerName = '';

  /// Clears all action flags.
  void clearAllActions() {
    actionInProgress = false;
    dockingAttemptInProgress = false;
    disembarkingAttemptInProgress = false;
    landingAttemptInProgress = false;
    launchAttemptInProgress = false;
  }
}
