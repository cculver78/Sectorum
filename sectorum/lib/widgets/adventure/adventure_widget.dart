import 'dart:math';

import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/alien_class.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class AdventureWidget extends StatefulWidget {
  String adventureType = '';

  AdventureWidget(this.adventureType);

  @override
  State<AdventureWidget> createState() => _AdventureWidgetState();
}

class _AdventureWidgetState extends State<AdventureWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  String adventureContext = 'start';
  String rewardType = '';
  String rewardData = '';
  String artifactImageName = '';
  String crewImageName = '';
  String circuitImageName = '';
  String shipGoodsImageName = '';
  String tradeGoodImageName = '';

  String getTitle([bool forceStart = false]) {
    if (adventureContext == 'start' || forceStart) {
      List<String> titles =
          ('abandonedship=Abandoned Ship|derelictship=Derelict Ship|abandonedport=Abandoned Port|derelictport=Derelict Port|derelictresearchstation=Derelict Research Station|derelictspacestation=Derelict Space Station|alienartifact=Alien Artifact|stasispod=Stasis Pod|blackhole=Black Hole|blackcloud=Black Cloud|nebula=Nebula|navhaz=Nav Haz (' +
                  game.currentSector.navHaz.toString() +
                  '%)')
              .split('|');

      return titles.where((t) => t.startsWith(widget.adventureType)).toList()[0].split('=')[1];
    } else {
      String title = 'Exploration Results!';

      return title;
    }
  }

  List<Widget> getButtons() {
    List<Widget> buttons = [];

    if (adventureContext == 'start') {
      buttons.add(AppButtonWidget(
        'ACCEPT',
        width: app.wideButtonWidth,
        height: app.wideButtonHeight,
        disabled: game.player.turnsLeft < 50,
        disabledClickMsg: 'YOU DO NOT HAVE ENOUGH TURNS',
        clickFn: () {
          buttonClicked('ACCEPT');
        },
      ));

      buttons.add(
        SizedBox(width: app.standardPadding),
      );
    }

    buttons.add(
      AppButtonWidget(
        'CLOSE',
        width: app.wideButtonWidth,
        height: app.wideButtonHeight,
        clickFn: () {
          app.closeDialog();
        },
      ),
    );

    return buttons;
  }

  String getContent() {
    String str = '';

    if (adventureContext == 'start') {
      if (widget.adventureType == 'blackhole') {
        str = 'You have found a black hole! Who knows what secrets of the universe you might find by exploring closer!';
      } else if (widget.adventureType == 'stasispod') {
        str = 'You find what appears to be a still functioning stasis pod floating in space. Who might be floating out here? And for how long?';
      } else if (widget.adventureType == 'nebula') {
        str = 'A mysterious nebula stretches before you, its swirling colors hiding untold mysteries. What cosmic tales are woven within its gaseous veil?';
      } else if (widget.adventureType == 'blackcloud') {
        str = 'You encounter a dense, enigmatic black cloud, shrouding unknown phenomena. What could be concealed in its dark embrace?';
      } else if (widget.adventureType == 'abandonedship') {
        str = 'Drifting silently in the void, an abandoned ship beckons. Its hull may hold lost secrets or forgotten dangers.';
      } else if (widget.adventureType == 'derelictship') {
        str = 'A derelict ship floats eerily in space. Its ghostly corridors whisper stories of the past. Dare you board and unveil its history?';
      } else if (widget.adventureType == 'abandonedport') {
        str = 'An abandoned port looms in the silence of space. Once a bustling hub, what stories of commerce and conflict does it silently keep?';
      } else if (widget.adventureType == 'derelictport') {
        str = 'You discover a derelict port, its structures battered by time and space. What tales of lost civilizations and ancient travelers might it reveal?';
      } else if (widget.adventureType == 'derelictresearchstation') {
        str = 'A forsaken research station orbits a distant star. Its abandoned labs could hold groundbreaking scientific discoveries or untold dangers.';
      } else if (widget.adventureType == 'derelictspacestation') {
        str = 'The remains of a derelict space station float before you. Its silent halls may offer valuable resources or hidden perils.';
      } else if (widget.adventureType == 'alienartifact') {
        str = 'You stumble upon an enigmatic alien artifact, pulsating with unknown energy. Its origins and purpose are shrouded in mystery. Could it be a key to advanced knowledge or a gateway to unforeseen perils?';
      } else if (widget.adventureType == 'navhaz') {
        str = 'You come across a vast debris field containing the scattered remains of once great interstellar vessels, or perhaps the final resting place of a once prosperous planet that has been destroyed by unknown forces. Did a great battle happen here?';
      }

      str += '\n\nExploring this ' + getTitle() + ' will take 50 turns and grant 100XP. Do you wish to continue?';
    } else {
      if (rewardType == 'warptoanewlocation') {
        str = 'Your ship has been warped to a random sector!';
      } else if (rewardType == 'credits') {
        str = 'You searched the ' + getTitle(true) + ' and found \$' + rewardData + ' credits!';
      } else if (rewardType == 'crew') {
        // REWARD DATA = crewRoleKey + Constants.TW_SEPARATOR + inv.inventoryID.ToString() + Constants.TW_SEPARATOR + inv.itemDetails;
        // itemDetails = crewName + "|" + crewDescription + "|" + crewRace
        String itemDetails = rewardData.split(Constants.TW_SEPARATOR)[2];
        String crewName = itemDetails.split('|')[0];
        String crewDescription = rewardData.split('|')[1];
        String crewRace = rewardData.split('|')[2];
        crewRace = crewRace[0].toUpperCase() + crewRace.substring(1);
        String crewRole = rewardData.split(Constants.TW_SEPARATOR)[0];
        crewRole = StringUtil.formatVariableNameForDisplay(crewRole.substring(4));
        str = 'The stasis pod hisses open, revealing the silhouette of your newest crew member.\n\nWelcome aboard, $crewName, a distinguished $crewRace who will serve as your $crewRole.\n\n$crewDescription';
      } else if (rewardType == 'artifact') {
        // REWARD DATA = itemKey + Constants.TW_SEPARATOR + inv.inventoryID.ToString() + Constants.TW_SEPARATOR + inv.itemDetails;
        // itemDetails = name + "|" + description + "|" + power + "|" + powerDescription;
        String itemDetails = rewardData.split(Constants.TW_SEPARATOR)[2];

        String artifactName = itemDetails.split('|')[0];
        String artifactDescription = itemDetails.split('|')[1];
        String artifactPower = itemDetails.split('|')[2];
        String artifactPowerDescription = itemDetails.split('|')[3].replaceAll('_', ' ');
        str = 'With careful hands, you unearth:\n$artifactName\n\n$artifactDescription\n\n$artifactPower\n\n$artifactPowerDescription';
      } else if (rewardType == 'tradegood') {
        String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
        String itemName = '';
        if (itemKey.startsWith('tradegood')) {
          Map<String, String> itemsMap = {};
          if (game.alienClasses.containsKey(itemKey.replaceAll('tradegood', '').toLowerCase())) {
            AlienClass alienClass = game.alienClasses[itemKey.replaceAll('tradegood', '').toLowerCase()]!;
            itemName = alienClass.artifactName + ' (' + alienClass.alienClassName + ')';
            itemsMap[itemKey] = itemName;
          }
        }
        str = 'Exploring the ' + getTitle(true) + ', you stumbled upon:\n' + itemName + '!';
      } else if (rewardType == 'circuit') {
        String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
        int inventoryID = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
        Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);
        String itemName = inv.mixedCaseFormattedName;
        str = 'Exploring the ' + getTitle(true) + ', you stumbled upon:\n' + itemName + '!';
      } else if (rewardType == 'shipgoods') {
        String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
        int quantity = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
        str = 'Exploring the ' + getTitle(true) + ', you stumbled upon:\n' + quantity.toString() + ' ' + itemKey + '!';
      } else if (rewardType == 'nothing') {
        List<String> messages = ['You looked high and low, but nada, zilch, zip!', 'You searched far and wide, but all you got was a big fat zero!', 'You dug deep and hard, but found nothing but dust and disappointment!', 'You hunted everywhere, but the only thing you caught was frustration!'];
        Random random = Random();
        int index = random.nextInt(messages.length);
        str = messages[index];
      } else if (rewardType == 'stolen') {
        String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
        int quantity = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
        str = 'While you were out exploring, your ship was ransacked by pirates lying in wait!\n\nThey stole: ' + quantity.toString() + ' ' + (itemKey.startsWith('item') ? StringUtil.formatVariableNameForDisplay(itemKey).replaceAll('Item ', '') + '(s)' : itemKey) + '!';
      }
    }

    return str;
  }

  Future buttonClicked(String btn) async {
    if (btn == 'ACCEPT') {
      game.actionInProgress = true;

      Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
        app.galaxyManager.goOnAdventure(game.activeGalaxyID, game.player.currentShipID, game.currentSectorNumber, widget.adventureType == 'navhaz', (result) async {
          game.actionInProgress = false;

          if (result != '0') {
            game.player.turnsLeft -= 50;
            game.player.experience += 100;

            if (widget.adventureType == 'navhaz') {
              game.navHazExplored.add(game.currentSectorNumber);
            }

            adventureContext = 'secondfloor';

            rewardType = result.split(Constants.TW_SEPARATOR)[0];

            int idx = result.indexOf(Constants.TW_SEPARATOR);
            rewardData = result.substring(idx + Constants.TW_SEPARATOR.length);

            game.currentSector.adventureType = ''; // clear current adventure from sector

            if (rewardType == 'warptoanewlocation') {
              int newSectorNumber = int.parse(rewardData);

              game.player.lastSectorNumber = game.player.currentSectorNumber;
              game.player.currentSectorNumber = newSectorNumber;
              game.player.currentShip.lastSectorNumber = game.player.currentShip.currentSectorNumber;
              game.player.currentShip.currentSectorNumber = newSectorNumber;

              game.currentSector = await app.galaxyManager.getSector(game.activeGalaxyID, newSectorNumber);
              game.currentSectorShips = await app.galaxyManager.getShipsInSector(game.activeGalaxyID, newSectorNumber, true, true, true);

              game.doSectorVisitedDataUpdate(game.currentSector);

              game.display = 'sector';
              game.displaySubMode = '';
              game.displayArgs.clear();
            } else if (rewardType == 'asdfasdfsadf') {
            } else if (rewardType == 'credits') {
              game.player.currentShip.credits += int.parse(rewardData);
            } else if (rewardType == 'crew') {
              // REWARD DATA = crewRoleKey + Constants.TW_SEPARATOR + inv.inventoryID.ToString() + Constants.TW_SEPARATOR + inv.itemDetails;
              // itemDetails = crewName + "|" + crewDescription + "|" + crewRace
              String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
              int inventoryID = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
              String itemDetails = rewardData.split(Constants.TW_SEPARATOR)[2];
              // extract race from item details
              crewImageName = itemDetails.split('|')[2];
              Inventory inv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID);
              inv.count = 1;
              inv.itemDetails = itemDetails;
              inv.inventoryID = inventoryID;
              game.player.currentShip.inventory.add(inv);
            } else if (rewardType == 'artifact') {
              // REWARD DATA = itemKey + Constants.TW_SEPARATOR + inv.inventoryID.ToString() + Constants.TW_SEPARATOR + inv.itemDetails;
              // itemDetails = name + "|" + description + "|" + power + "|" + powerDescription;
              String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
              artifactImageName = itemKey;
              int inventoryID = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
              String itemDetails = rewardData.split(Constants.TW_SEPARATOR)[2];
              Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);
              if (inv.isValid) {
                inv.count += 1;
              } else {
                inv = game.player.currentShip.getInventoryItem(itemKey);
                if (inv.isValid) {
                  inv.count += 1;
                } else {
                  inv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID);
                  inv.count = 1;
                  inv.itemDetails = itemDetails;
                  inv.inventoryID = inventoryID;
                  game.player.currentShip.inventory.add(inv);
                }
              }
            } else if (rewardType == 'tradegood') {
              // Reward Data = selectedTradeGood + Constants.TW_SEPARATOR + inv.inventoryID.ToString();
              String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
              tradeGoodImageName = itemKey;
              int inventoryID = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
              Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);
              if (inv.isValid) {
                inv.count += 1;
              } else {
                inv = game.player.currentShip.getInventoryItem(itemKey);
                if (inv.isValid) {
                  inv.count += 1;
                } else {
                  inv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID);
                  inv.count = 1;
                  inv.inventoryID = inventoryID;
                  game.player.currentShip.inventory.add(inv);
                }
              }
            } else if (rewardType == 'circuit') {
              // Reward Data = selectedTradeGood + Constants.TW_SEPARATOR + inv.inventoryID.ToString();
              String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
              circuitImageName = itemKey;
              int inventoryID = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
              Inventory inv = game.player.currentShip.getInventoryItemByID(inventoryID);
              if (inv.isValid) {
                inv.count += 1;
              } else {
                inv = Inventory.createInventoryItem(itemKey, game.activeGalaxyID, game.player.currentShipID, 0, 0, game.activePlayerID);
                inv.count = 1;
                inv.inventoryID = inventoryID;
                game.player.currentShip.inventory.add(inv);
              }
            } else if (rewardType == 'shipgoods') {
              String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
              int quantity = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
              // itemkey will be shields fighters, holds, fuel organics equipment
              // ASSIGN TO SHIP HERE **********************************************************************************************************************************
              if (itemKey == 'shields') {
                shipGoodsImageName = 'shield';
                game.player.currentShip.shields += quantity;
              } else if (itemKey == 'fighters') {
                shipGoodsImageName = 'fighter';
                game.player.currentShip.fighters += quantity;
              } else if (itemKey == 'holds') {
                shipGoodsImageName = 'hold';
                game.player.currentShip.totalHolds += quantity;
              } else if (itemKey == 'fuel') {
                shipGoodsImageName = 'fuel';
                game.player.currentShip.fuelHolds += quantity;
              } else if (itemKey == 'organics') {
                shipGoodsImageName = 'organics';
                game.player.currentShip.organicsHolds += quantity;
              } else if (itemKey == 'equipment') {
                shipGoodsImageName = 'equipment';
                game.player.currentShip.equipmentHolds += quantity;
              }
            } else if (rewardType == 'stolen') {
              String itemKey = rewardData.split(Constants.TW_SEPARATOR)[0];
              int quantity = int.parse(rewardData.split(Constants.TW_SEPARATOR)[1]);
              if (itemKey == 'shields') {
                game.player.currentShip.shields -= quantity;
              } else if (itemKey == 'fighters') {
                game.player.currentShip.fighters -= quantity;
              } else if (itemKey == 'holds') {
                game.player.currentShip.totalHolds -= quantity;
              } else if (itemKey == 'fuel') {
                game.player.currentShip.fuelHolds -= quantity;
              } else if (itemKey == 'organics') {
                game.player.currentShip.organicsHolds -= quantity;
              } else if (itemKey == 'equipment') {
                game.player.currentShip.equipmentHolds -= quantity;
              } else if (itemKey.startsWith('item')) {
                Inventory inv = game.player.currentShip.getInventoryItem(itemKey);
                inv.count -= quantity;

                if (inv.count == 0) {
                  game.player.currentShip.removeInventory(inv.inventoryID);
                }
              }
            } else if (rewardType == 'nothing') {
              // do nothing
            }
          } else {
            app.showFlushbarMessage('UNABLE TO EXPLORE ' + getTitle().toUpperCase() + '.');
          }

          setState(() {});
          app.clearBanner();
        });
      });

      app.showBanner('EXPLORING ' + getTitle().toUpperCase() + '...');
    }
  }

  @override
  Widget build(BuildContext context) {
    bool isAdventureCompleted = getTitle() == "Exploration Results!";

    bool isRewardArtifact = rewardType == 'artifact';
    bool isRewardCrew = rewardType == 'crew';
    bool isRewardCredits = rewardType == 'credits';
    bool isRewardTradeGood = rewardType == 'tradegood';
    bool isRewardCircuit = rewardType == 'circuit';
    bool isRewardShipGoods = rewardType == 'shipgoods';

    String imagePath;

    if (isAdventureCompleted && isRewardArtifact) {
      String formattedArtifactImageName = artifactImageName.replaceAll(' ', '').toLowerCase();
      imagePath = 'assets/images/artifacts/' + formattedArtifactImageName + '.png';
    } else if (isAdventureCompleted && isRewardCrew) {
      String formattedCrewImageName = crewImageName.replaceAll(' ', '').toLowerCase();
      imagePath = 'assets/images/aliens/' + formattedCrewImageName + '_portrait.png';
    } else if (isAdventureCompleted && isRewardCredits) {
      imagePath = 'assets/images/credit.png';
    } else if (isAdventureCompleted && isRewardTradeGood) {
      String formattedTradeGoodImageName = tradeGoodImageName.replaceAll('tradegood', '').toLowerCase();
      imagePath = 'assets/images/aliens/' + formattedTradeGoodImageName + '_tradegood.png';
    } else if (isAdventureCompleted && isRewardCircuit) {
      String formattedCircuitImageName = circuitImageName.replaceAll('item', '').toLowerCase();
      imagePath = 'assets/images/' + formattedCircuitImageName + '.png';
    } else if (isAdventureCompleted && isRewardShipGoods) {
      imagePath = 'assets/images/' + shipGoodsImageName + '.png';
    } else {
      imagePath = 'assets/images/adventures/' + widget.adventureType + '.png';
    }

    return Container(
      width: app.stageContentWidth * .8,
      height: app.stageContentHeight * .9,
      padding: EdgeInsets.fromLTRB(app.standardPadding * 4, app.standardPadding * 6, app.standardPadding * 4, app.standardPadding * 6),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text(getTitle(), style: TextStyles.DISPLAY_TEXT_LARGE),
            ],
          ),
          SizedBox(height: app.portraitDisplay ? app.standardPadding * 5 : app.standardPadding),
          Container(
            width: app.portraitDisplay ? app.stageContentWidth * .2 : app.stageContentWidth * .125,
            height: app.portraitDisplay ? app.stageContentWidth * .2 : app.stageContentWidth * .125,
            decoration: BoxDecoration(
              border: Border.all(width: 1.0, color: Colors.white54),
            ),
            child: Image.asset(imagePath, fit: BoxFit.fill),
          ),
          SizedBox(height: app.portraitDisplay ? app.standardPadding * 5 : app.standardPadding),
          Expanded(
            child: Container(
              width: app.stageContentWidth * .6,
              alignment: Alignment.topCenter,
              child: SingleChildScrollView(
                child: Text(getContent(), textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : (getContent().length > 100 ? TextStyles.DISPLAY_TEXT_MEDIUM : TextStyles.DISPLAY_TEXT_LARGE)),
              ),
            ),
          ),
          SizedBox(height: app.standardPadding),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: getButtons(),
          ),
        ],
      ),
    );
  }
}
