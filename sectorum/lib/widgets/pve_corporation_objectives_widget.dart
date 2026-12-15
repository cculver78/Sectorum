import 'package:flutter/material.dart';
import 'package:sectorum/models/pve_corporation_objective.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class PveCorporationObjectivesWidget extends StatefulWidget {
  const PveCorporationObjectivesWidget({super.key});

  @override
  State<PveCorporationObjectivesWidget> createState() => _PveCorporationObjectivesWidgetState();
}

class _PveCorporationObjectivesWidgetState extends State<PveCorporationObjectivesWidget> {
  final app = SectorumApp.instance;
  List<PveCorporationObjective> objectives = [];
  bool loading = true;

  @override
  void initState() {
    super.initState();
    load();
  }

  Future<void> load() async {
    final game = app.game;
    final data = await app.galaxyManager.getPveCorporationObjectives(
      game.activeGalaxyID,
      game.player.currentShipID,
    );
    if (!mounted) return;
    setState(() {
      objectives = data ?? [];
      loading = false;
    });
  }

  Future<void> claim(int objectiveID) async {
    final game = app.game;
    app.showBanner('CLAIMING REWARD...');
    try {
      final result = await app.galaxyManager.claimPveCorporationObjective(
        game.activeGalaxyID,
        game.player.currentShipID,
        objectiveID,
      );
      if (result == ProtocolCodes.SUCCESS) {
        app.showFlushbarMessage('REWARD CLAIMED SUCCESSFULLY!');
        await load();
      } else {
        app.showFlushbarMessage('FAILED TO CLAIM REWARD. ENSURE YOU CONTRIBUTED AND HAVE NOT ALREADY CLAIMED.');
      }
    } finally {
      app.clearBanner();
    }
  }

  double _contributionPct(int contributed, int required) {
    if (required <= 0) return 0;
    return contributed / required;
  }

  Widget objectiveCard(PveCorporationObjective objective) {
    final game = app.game;
    final progress = '${objective.currentAmount}/${objective.requiredAmount}';

    final myContrib = objective.contributions.firstWhere(
      (c) => c.playerID == game.player.playerID,
      orElse: () => PveCorporationContribution(),
    );

    final double myPct = _contributionPct(myContrib.contributionAmount, objective.requiredAmount);
    final int myCreditsShare = (myPct * objective.rewardCredits).floor();
    final int myXpShare = (myPct * objective.rewardXP).floor();

    final isCompleted = objective.state == 'Completed';
    final canClaim = isCompleted && myContrib.contributionAmount > 0 && !myContrib.rewardClaimed;

    return Card(
      color: Colors.black54,
      child: Padding(
        padding: const EdgeInsets.all(12),
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text(objective.objectiveTitle.toUpperCase(), style: const TextStyle(color: Colors.white, fontWeight: FontWeight.bold)),
          const SizedBox(height: 6),
          Text(objective.objectiveDescription, style: const TextStyle(color: Colors.white70)),
          const SizedBox(height: 6),
          Text('TOTAL REWARD: ${objective.rewardCredits} CREDITS / ${objective.rewardXP} XP', style: const TextStyle(color: Colors.amber)),
          Text('CORP PROGRESS: $progress', style: const TextStyle(color: Colors.lightBlueAccent, fontWeight: FontWeight.bold)),
          const SizedBox(height: 8),
          
          const Text('CONTRIBUTIONS:', style: TextStyle(color: Colors.white70, fontSize: 12, fontWeight: FontWeight.bold)),
          const SizedBox(height: 4),
          if (objective.contributions.isEmpty)
            const Text('No contributions yet.', style: TextStyle(color: Colors.white38, fontSize: 12)),
          ...objective.contributions.map((c) => Padding(
            padding: const EdgeInsets.only(left: 8.0, bottom: 2.0),
            child: Row(
              mainAxisAlignment: MainAxisAlignment.spaceBetween,
              children: [
                Text('${c.playerName}: ${c.contributionAmount}', style: const TextStyle(color: Colors.white54, fontSize: 12)),
                if (c.rewardClaimed)
                  const Text('CLAIMED', style: TextStyle(color: Colors.green, fontSize: 12, fontWeight: FontWeight.bold))
                else
                  const Text('UNCLAIMED', style: TextStyle(color: Colors.orange, fontSize: 12)),
              ],
            ),
          )),
          const Divider(color: Colors.white24),

          Text('YOUR CONTRIBUTION: ${myContrib.contributionAmount} (${(myPct * 100).toStringAsFixed(1)}%)', style: const TextStyle(color: Colors.white)),
          if (myContrib.contributionAmount > 0)
            Text('YOUR ESTIMATED SHARE: $myCreditsShare CREDITS / $myXpShare XP', style: const TextStyle(color: Colors.amberAccent)),
          const SizedBox(height: 8),
          if (canClaim)
            AppButtonWidget('CLAIM REWARD', clickFn: () => claim(objective.objectiveID))
          else if (isCompleted && myContrib.rewardClaimed)
            const Text('YOU HAVE CLAIMED YOUR SHARE OF THIS OBJECTIVE.', style: TextStyle(color: Colors.green, fontWeight: FontWeight.bold))
          else if (isCompleted && myContrib.contributionAmount <= 0)
            const Text('COMPLETED. (NO CONTRIBUTION - NO REWARD)', style: TextStyle(color: Colors.redAccent, fontWeight: FontWeight.bold))
          else
            const Text('OBJECTIVE ACTIVE - IN PROGRESS', style: TextStyle(color: Colors.lightBlueAccent)),
        ]),
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    if (loading) return const Center(child: CircularProgressIndicator());
    return Container(
      color: Colors.black,
      padding: const EdgeInsets.all(12),
      child: Column(children: [
        const Text('CORPORATION PVE OBJECTIVES', style: TextStyle(color: Colors.white, fontSize: 20, fontWeight: FontWeight.bold)),
        const SizedBox(height: 8),
        Expanded(child: ListView(children: [
          if (objectives.isEmpty) const Text('No corporation objectives active.', style: TextStyle(color: Colors.white70)),
          ...objectives.map((objective) => objectiveCard(objective)),
        ])),
      ]),
    );
  }
}
