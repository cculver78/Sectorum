import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class OriginStorySelectionDialog extends StatefulWidget {
  final Function(String) onSelect;

  OriginStorySelectionDialog(this.onSelect);

  @override
  _OriginStorySelectionDialogState createState() => _OriginStorySelectionDialogState();
}

class _OriginStorySelectionDialogState extends State<OriginStorySelectionDialog> {
  SectorumApp app = SectorumApp.instance;
  String selectedStory = 'standard';

  Widget _buildCard({
    required String key,
    required String title,
    required String shipName,
    required String imagePath,
    required int holds,
    required int maxFighters,
    required double odds,
    required String creditsText,
    required String specialText,
    required Color accentColor,
  }) {
    bool isSelected = selectedStory == key;

    return GestureDetector(
      onTap: () {
        setState(() {
          selectedStory = key;
        });
      },
      child: AnimatedContainer(
        duration: Duration(milliseconds: 200),
        width: app.portraitDisplay ? app.stageContentWidth * 0.7 : app.stageContentWidth * 0.23,
        margin: EdgeInsets.all(app.standardPadding),
        padding: EdgeInsets.all(app.standardPadding * 2),
        decoration: BoxDecoration(
          color: isSelected ? accentColor.withOpacity(0.15) : Colors.white.withOpacity(0.04),
          border: Border.all(
            color: isSelected ? accentColor : Colors.white24,
            width: isSelected ? 2.5 : 1.5,
          ),
          borderRadius: BorderRadius.circular(10),
          boxShadow: isSelected
              ? [BoxShadow(color: accentColor.withOpacity(0.3), blurRadius: 10, spreadRadius: 1)]
              : [],
        ),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            Text(
              title,
              style: TextStyle(
                fontFamily: Constants.GAME_FONT,
                fontSize: 16 * app.fontSizeRatio,
                color: isSelected ? accentColor : Colors.white,
                fontWeight: FontWeight.bold,
              ),
            ),
            SizedBox(height: app.standardPadding),
            Container(
              height: app.portraitDisplay ? 80 : 100,
              child: Image.asset(imagePath, fit: BoxFit.contain),
            ),
            SizedBox(height: app.standardPadding),
            Text(
              shipName,
              style: TextStyle(
                fontFamily: Constants.GAME_FONT,
                fontSize: 12 * app.fontSizeRatio,
                color: Colors.white70,
              ),
            ),
            Divider(color: Colors.white24, height: app.standardPadding * 3),
            _buildStatRow("HOLDS:", holds.toString()),
            _buildStatRow("MAX FIGHTERS:", maxFighters.toString()),
            _buildStatRow("COMBAT ODDS:", "${odds}x"),
            _buildStatRow("STARTING CREDITS:", creditsText),
            Divider(color: Colors.white24, height: app.standardPadding * 3),
            Text(
              specialText,
              textAlign: TextAlign.center,
              style: TextStyle(
                fontFamily: Constants.GAME_FONT,
                fontSize: 10 * app.fontSizeRatio,
                color: isSelected ? Colors.white : Colors.white54,
                fontStyle: FontStyle.italic,
              ),
            ),
          ],
        ),
      ),
    );
  }

  Widget _buildStatRow(String label, String value) {
    return Padding(
      padding: EdgeInsets.symmetric(vertical: app.standardPadding / 2),
      child: Row(
        mainAxisAlignment: MainAxisAlignment.spaceBetween,
        children: [
          Text(
            label,
            style: TextStyle(
              fontFamily: Constants.GAME_FONT,
              fontSize: 10 * app.fontSizeRatio,
              color: Colors.white54,
            ),
          ),
          Text(
            value,
            style: TextStyle(
              fontFamily: Constants.GAME_FONT,
              fontSize: 10 * app.fontSizeRatio,
              color: Colors.white,
            ),
          ),
        ],
      ),
    );
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      width: app.stageContentWidth * 0.85,
      height: app.stageContentHeight * 0.9,
      padding: EdgeInsets.all(app.standardPadding * 3),
      decoration: BoxDecoration(
        color: Colors.black.withOpacity(0.9),
        border: Border.all(color: Colors.white30, width: 2),
        borderRadius: BorderRadius.circular(15),
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Text(
            "CHOOSE YOUR ORIGIN STORY",
            style: TextStyle(
              fontFamily: Constants.GAME_FONT,
              fontSize: 22 * app.fontSizeRatio,
              color: Colors.orange,
              fontWeight: FontWeight.bold,
              shadows: Decorations.TEXT_SHADOW,
            ),
            textAlign: TextAlign.center,
          ),
          SizedBox(height: app.standardPadding),
          Text(
            "Lenny Loomis from the Repo Depot offers you a kickstart in exchange for early debt. Do you accept?",
            style: TextStyle(
              fontFamily: Constants.GAME_FONT,
              fontSize: 11 * app.fontSizeRatio,
              color: Colors.white70,
            ),
            textAlign: TextAlign.center,
          ),
          SizedBox(height: app.standardPadding * 2),
          Expanded(
            child: app.portraitDisplay
                ? SingleChildScrollView(
                    child: Column(
                      children: _buildCardsList(),
                    ),
                  )
                : Row(
                    mainAxisAlignment: MainAxisAlignment.spaceEvenly,
                    crossAxisAlignment: CrossAxisAlignment.stretch,
                    children: _buildCardsList(),
                  ),
          ),
          SizedBox(height: app.standardPadding * 2),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                "SELECT & LAUNCH",
                width: app.wideButtonWidth,
                height: app.wideButtonHeight,
                clickFn: () {
                  app.closeDialog();
                  widget.onSelect(selectedStory);
                },
              ),
            ],
          ),
        ],
      ),
    );
  }

  List<Widget> _buildCardsList() {
    return [
      _buildCard(
        key: 'standard',
        title: 'STANDARD START',
        shipName: 'Galactic Marauder',
        imagePath: 'assets/images/ships/galacticmarauder.png',
        holds: 30,
        maxFighters: 3000,
        odds: 1.0,
        creditsText: '10,000',
        specialText: 'Classic start. Clean record with 0 debt. Perfect for a safe, traditional rise to power.',
        accentColor: Colors.cyan,
      ),
      _buildCard(
        key: 'smuggler',
        title: 'THE SMUGGLER',
        shipName: 'Galactic Freighter',
        imagePath: 'assets/images/ships/galacticfreighter.png',
        holds: 250,
        maxFighters: 300,
        odds: 0.5,
        creditsText: '10,000 (50k Debt)',
        specialText: 'Massive trading cargo ship. Starts with 10,000 credits and 50,000 debt to Lenny. Repay in 3 days or it gets repossessed!',
        accentColor: Colors.amber,
      ),
      _buildCard(
        key: 'merc',
        title: 'THE MERCENARY',
        shipName: 'Nebula Sprinter',
        imagePath: 'assets/images/ships/nebulasprinter.png',
        holds: 80,
        maxFighters: 7500,
        odds: 1.4,
        creditsText: '10,000 (50k Debt, 100 Fighters)',
        specialText: 'Heavy combat capabilities, fast engines, 100 fighters, 10,000 credits, and 50,000 debt to Lenny. 3-day repo timer!',
        accentColor: Colors.redAccent,
      ),
    ];
  }
}
