import 'package:flutter/material.dart';
import 'package:sectorum/models/pve_contract.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class PveContractBoardWidget extends StatefulWidget {
  const PveContractBoardWidget({super.key});

  @override
  State<PveContractBoardWidget> createState() => _PveContractBoardWidgetState();
}

class _PveContractBoardWidgetState extends State<PveContractBoardWidget> {
  final app = SectorumApp.instance;
  List<PveContract> available = [];
  List<PveContract> active = [];
  bool loading = true;

  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    final game = app.game;
    final data = await app.galaxyManager.getPveContracts(
      game.activeGalaxyID,
      game.player.currentShipID,
      game.player.currentShip.currentPortID,
    );
    if (!mounted) return;
    setState(() {
      available = data?['available'] ?? [];
      active = data?['active'] ?? [];
      loading = false;
    });
  }

  Future<void> perform(Future<String> action, String successMessage, {PveContract? contract}) async {
    final result = await action;
    if (result == ProtocolCodes.SUCCESS) {
      app.showFlushbarMessage(successMessage);
      await load();
    } else {
      final issuingPortMessage = contract == null || contract.issuingPortName.isEmpty
          ? 'THE ISSUING PORT'
          : '${contract.issuingPortName.toUpperCase()}'
              '${contract.issuingSectorNumber > 0 ? ' IN SECTOR #${contract.issuingSectorNumber}' : ''}';
      String message;
      if (result == ProtocolCodes.RETURN_TO_ISSUING_PORT) {
        message = 'RETURN TO $issuingPortMessage TO CLAIM OR MANAGE THIS CONTRACT.';
      } else if (result == 'LIMIT_REACHED') {
        message = 'YOU MAY HOLD UP TO 5 ACTIVE CONTRACTS.';
      } else if (result == 'DUPLICATE_OBJECTIVE') {
        message = 'YOU ALREADY HAVE AN ACTIVE CONTRACT FOR THIS OBJECTIVE.';
      } else {
        message = 'CONTRACT ACTION FAILED.';
      }
      app.showFlushbarMessage(message);
    }
  }

  Widget contractCard(PveContract contract, bool offered) {
    final objective = contract.objectives.isEmpty ? null : contract.objectives.first;
    final progress = objective == null ? '' : '${objective.currentAmount}/${objective.requiredAmount}';
    final target = objective == null || objective.targetName.isEmpty
        ? ''
        : 'TARGET: ${objective.targetName.toUpperCase()}'
            '${objective.targetSectorNumber > 0 ? '  LAST REPORTED: SECTOR #${objective.targetSectorNumber}' : ''}';
    final issuingPort = contract.issuingPortName.isEmpty
        ? ''
        : 'ISSUED BY: ${contract.issuingPortName.toUpperCase()}'
            '${contract.issuingSectorNumber > 0 ? '  SECTOR #${contract.issuingSectorNumber}' : ''}';
    final game = app.game;
    return Card(
      color: Colors.black54,
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(contract.contractTitle.toUpperCase(), style: const TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
          const SizedBox(height: 6),
          Text(contract.contractDescription, style: const TextStyle(color: Colors.white70)),
          if (issuingPort.isNotEmpty) Text(issuingPort, style: const TextStyle(color: Colors.lightBlueAccent, fontWeight: FontWeight.bold)),
          if (target.isNotEmpty) Text(target, style: const TextStyle(color: Colors.redAccent, fontWeight: FontWeight.bold)),
          Text('REWARD: ${contract.rewardCredits} CREDITS / ${contract.rewardXP} XP${progress.isEmpty ? '' : '  PROGRESS: $progress'}', style: const TextStyle(color: Colors.amber)),
          const SizedBox(height: 8),
          if (offered)
            AppButtonWidget('ACCEPT', width: 110, height: 40, clickFn: () => perform(
              app.galaxyManager.acceptPveContract(game.activeGalaxyID, game.player.currentShipID, contract.contractID),
              'CONTRACT ACCEPTED.',
              contract: contract,
            ))
          else if (contract.state == 'Completed')
            AppButtonWidget('CLAIM', width: 110, height: 40, clickFn: () => perform(
              app.galaxyManager.claimPveContract(game.activeGalaxyID, game.player.currentShipID, contract.contractID),
              'CONTRACT REWARD CLAIMED.',
              contract: contract,
            ))
          else
            AppButtonWidget('CANCEL', width: 110, height: 40, clickFn: () => perform(
              app.galaxyManager.cancelPveContract(game.activeGalaxyID, game.player.currentShipID, contract.contractID),
              'CONTRACT CANCELLED.',
              contract: contract,
            )),
        ]),
      ),
    );
  }

  Widget contractGrid(List<PveContract> contracts, bool offered) {
    return LayoutBuilder(builder: (context, constraints) {
      const spacing = 8.0;
      final columns = constraints.maxWidth >= 700 ? 2 : 1;
      final cardWidth = (constraints.maxWidth - spacing * (columns - 1)) / columns;

      return Wrap(
        spacing: spacing,
        runSpacing: spacing,
        children: contracts
            .map((contract) => SizedBox(width: cardWidth, child: contractCard(contract, offered)))
            .toList(),
      );
    });
  }

  @override
  Widget build(BuildContext context) {
    if (loading) return const Center(child: CircularProgressIndicator());
    return Container(
      color: Colors.black,
      padding: const EdgeInsets.all(12),
      child: Column(children: [
        Row(children: [
          const Expanded(
            child: Text(
              'PVE CONTRACT BOARD',
              textAlign: TextAlign.center,
              style: TextStyle(color: Colors.white, fontSize: 20, fontWeight: FontWeight.bold),
            ),
          ),
          IconButton(
            tooltip: 'Close contract board',
            onPressed: () => app.closeDialog(),
            icon: const Icon(Icons.close, color: Colors.white),
          ),
        ]),
        Expanded(child: ListView(children: [
          const Text('AVAILABLE', style: TextStyle(color: Colors.lightBlueAccent)),
          if (available.isEmpty) const Text('No contracts available.', style: TextStyle(color: Colors.white70)),
          if (available.isNotEmpty) contractGrid(available, true),
          const SizedBox(height: 8),
          const Text('ACTIVE', style: TextStyle(color: Colors.lightBlueAccent)),
          if (active.isEmpty) const Text('No active contracts.', style: TextStyle(color: Colors.white70)),
          if (active.isNotEmpty) contractGrid(active, false),
        ])),
      ]),
    );
  }
}
