import 'package:flutter/material.dart';
import 'package:flutter_launcher_icons/web/web_icon_generator.dart';
import 'package:intl/intl.dart';
import 'package:sectorum/banner_data.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/galaxy_manager.dart';
import 'package:sectorum/models/galaxy.dart';
import 'package:sectorum/models/inventory.dart';
import 'package:sectorum/models/planet.dart';
import 'package:sectorum/models/player.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/sector.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/utils/string_util.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/widgets/casino/procyon_casino_widget.dart';
import 'package:sectorum/widgets/casino/blork_flork_scimitars.dart';
import 'package:sectorum/widgets/casino/zetrona_wheel.dart';
import 'package:sectorum/widgets/casino/korvas_vault.dart';
import 'package:sectorum/widgets/casino/drift_racer.dart';
import 'package:sectorum/widgets/casino/zygons_gambit.dart';
import 'dart:math';

class CasinoDisplayWidget extends StatefulWidget {
  @override
  State<CasinoDisplayWidget> createState() => _CasinoDisplayWidgetState();
}

class _CasinoDisplayWidgetState extends State<CasinoDisplayWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      firstLoad = false;
    }
  }

  Widget getCasinoGameTile(String name, String key,
      [bool disabled = false, String disabledMsg = '']) {
    return MouseRegion(
      cursor: disabled ? SystemMouseCursors.basic : SystemMouseCursors.click,
      child: GestureDetector(
        onTap: () {
          if (game.actionInProgress) {
            return;
          }

          if (disabled) {
            app.showFlushbarMessage(disabledMsg);
            return;
          }

          game.activeCasinoGame = key;

          app.notifier.rebuildGameScreen();
        },
        child: Container(
          width: double.infinity,
          height: double.infinity,
          child: Opacity(
            opacity: disabled ? .6 : 1.0,
            child: Column(
              mainAxisAlignment: MainAxisAlignment.start,
              crossAxisAlignment: CrossAxisAlignment.center,
              children: [
                SizedBox(
                  width: app.displayHeight * .18,
                  height: app.displayHeight * .18,
                  child: Image.asset('assets/images/casino/' + key + '.png',
                      fit: BoxFit.fill),
                ),
                Text(name,
                    textAlign: TextAlign.center,
                    style: TextStyles.DISPLAY_TEXT_SMALL),
              ],
            ),
          ),
        ),
      ),
    );
  }

  Widget getCasinoMainContentWidget() {
    if (game.activeCasinoGame == 'procyon') {
      return ProcyonCasinoWidget();
    } else if (game.activeCasinoGame == 'blorkflorkscimitars') {
      return BlorkFlorkScimitarsWidget();
    } else if (game.activeCasinoGame == 'zetronawheel') {
      return ZetronaWheelWidget();
    } else if (game.activeCasinoGame == 'korvasvault') {
      return KorvasVaultWidget();
    } else if (game.activeCasinoGame == 'driftracer') {
      return DriftRacerWidget();
    } else if (game.activeCasinoGame == 'zygonsgambit') {
      return ZygonsGambitWidget();
    } else {
      return GridView.count(
        crossAxisCount: 4,
        mainAxisSpacing: app.standardPadding,
        crossAxisSpacing: app.standardPadding,
        childAspectRatio: 1.25,
        physics: NeverScrollableScrollPhysics(),
        padding: EdgeInsets.symmetric(
            horizontal: app.standardPadding * 4, vertical: app.standardPadding),
        children: [
          getCasinoGameTile('Procyon', 'procyon', !app.user.isAdmin,
              'Unavailable while server-authoritative play is implemented.'),
          getCasinoGameTile('Blork Flork Scimitars', 'blorkflorkscimitars',
              true, 'Coming soon!'),
          getCasinoGameTile(
              'Zetrona Wheel', 'zetronawheel', true, 'Coming soon!'),
          getCasinoGameTile("Korva's Vault", 'korvasvault', true,
              'Unavailable while server-authoritative play is implemented.'),
          getCasinoGameTile('Drift Racer', 'driftracer', true,
              'Unavailable while server-authoritative play is implemented.'),
          getCasinoGameTile("Zygon's Gambit", 'zygonsgambit', true,
              'Unavailable while server-authoritative play is implemented.'),
        ],
      );
    }
  }

  String getCasinoGameName(String key) {
    if (key == 'procyon') {
      return 'Procyon';
    } else if (key == 'blorkflorkscimitars') {
      return 'Blork Flork Scimitars';
    } else if (key == 'zetronawheel') {
      return 'Zetrona Wheel';
    } else if (key == 'korvasvault') {
      return "Korva's Vault";
    } else if (key == 'driftracer') {
      return 'Drift Racer';
    } else if (key == 'zygonsgambit') {
      return "Zygon's Gambit";
    } else {
      return '';
    }
  }

  void createCasinoLoan(int loanAmountRequested) async {
    game.actionInProgress = true;
    int casinoInterestRate = game.galaxy.getIntProperty('casinoInterestRate');

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.takeLoan(game.activeGalaxyID, loanAmountRequested,
          (result) {
        double interestRateDecimal = 0;
        double interestAmount = 0;
        int loanAmountRequestedWithInterest = 0;
        game.actionInProgress = false;

        // Check the result and return the appropriate widget
        if (result == '1') {
          if (casinoInterestRate > 0) {
            // Add day 0 interest
            interestRateDecimal = casinoInterestRate / 100.0;

            if (game.player.isEvil) {
              interestRateDecimal *= .5;
            }

            interestAmount = loanAmountRequested *
                (interestRateDecimal * (game.player.isEvil ? 1.5 : 3));
            loanAmountRequestedWithInterest =
                loanAmountRequested + interestAmount.round();
          } else {
            loanAmountRequestedWithInterest = loanAmountRequested;
          }

          game.player.outstandingLoanBalance += loanAmountRequestedWithInterest;
          game.player.lifetimeLoansTaken += 1;
          game.player.currentShip.credits += loanAmountRequested;
          String msg =
              'Spend it wisely, because remember, every penny comes with a friend - interest! And trust us, this friend grows faster than a family at a reunion. One day, we might gently remind you of our little arrangement. Let\'s just say, it\'s an offer you can\'t refuse.\n\nPay back on time, and we\'ll stay the best of friends. Capisce?';
          app.showSimpleDialog('RESULTS!', msg, ['OK'], (_) {},
              type: 'mediumLandscapeDialog');
        } else {
          app.showFlushbarMessage('UNABLE TO TAKE LOAN');
        }

        app.clearBanner();
      });
    });

    app.showBanner('Please wait while Bruno files the papers with the Boss...');
  }

  void paybackLoan(int paybackAmount) async {
    game.actionInProgress = true;

    Future.delayed(Duration(milliseconds: Settings.bannerDelay), () {
      app.galaxyManager.repayLoan(game.activeGalaxyID, paybackAmount, (result) {
        game.actionInProgress = false;

        // Check the result and return the appropriate widget
        if (result == '1') {
          String msgFullPayback =
              'Ah, look at you, paying back the whole shebang! Color us impressed. You know, in our line of work, trust is like gold, and you just struck a big vein. Remember, our door is always open for someone as reliable as you. You ever need anything, you know where to find us.';
          String msgPartPayback =
              'Alright, so you\'re chipping away at the debt. That\'s a start. But remember, like a good espresso, our interest never sleeps. We appreciate the gesture, but let\'s not make partial payments a habit, okay? Keep it up, and soon you\'ll be out of the woods. And hey, let\'s try to settle the full tab next time, capisce? We run a business here, not a charity.';
          String msg = game.player.outstandingLoanBalance == paybackAmount
              ? msgFullPayback
              : msgPartPayback;
          if (game.player.hasSeenEvent('repomanloaner_active') &&
              game.player.outstandingLoanBalance == paybackAmount) {
            msg =
                "Congratulations! You have paid off Lenny Loomis' 50,000 credit debt! The ship is now officially yours to keep, free and clear.";
          }
          game.player.outstandingLoanBalance -= paybackAmount;
          game.player.currentShip.credits -= paybackAmount;
          app.showSimpleDialog('RESULTS!', msg, ['OK'], (_) {});
        } else {
          app.showFlushbarMessage('UNABLE TO REPAY LOAN');
        }

        app.clearBanner();
      });
    });

    app.showBanner('Please wait while Bruno files the papers with the Boss...');
  }

  @override
  Widget build(BuildContext context) {
    return Container(
      width: app.displayWidth,
      height: app.displayHeight,
      padding: EdgeInsets.all(app.displayWidth * .005),
      decoration: BoxDecoration(
        image: DecorationImage(
            image: AssetImage('assets/images/casino/casinobackground.png'),
            fit: BoxFit.fitWidth),
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              if (game.activeCasinoGame.isEmpty)
                Expanded(
                  flex: 2,
                  child: Text(
                      'CREDITS: \$' +
                          game.player.currentShip.credits.toString(),
                      textAlign: TextAlign.left,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              if (game.activeCasinoGame.isNotEmpty &&
                  game.currentCasinoWager > 0 &&
                  game.casinoGameStarted)
                Expanded(
                  flex: 2,
                  child: Text(
                      'PLAYER WAGER: \$' +
                          game.currentCasinoWager.toString() +
                          ' (\$' +
                          game.player.currentShip.credits.toString() +
                          ')',
                      textAlign: TextAlign.left,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              Expanded(
                flex: 3,
                child: Text(
                    game.activeCasinoGame.isNotEmpty
                        ? getCasinoGameName(game.activeCasinoGame).toUpperCase()
                        : 'THE HARD LUCK CASINO',
                    textAlign: TextAlign.center,
                    style: TextStyles.STAGE_HEADER),
              ),
              if (game.activeCasinoGame.isNotEmpty &&
                  game.currentCasinoWager > 0 &&
                  game.casinoGameStarted)
                Expanded(
                  flex: 2,
                  child: Text(
                      'HOUSE WAGER: \$' + game.currentCasinoWager.toString(),
                      textAlign: TextAlign.right,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              if (game.activeCasinoGame.isEmpty)
                Expanded(
                  flex: 2,
                  child: Text(
                      'LOANS: \$' +
                          game.player.outstandingLoanBalance.toString() +
                          (game.player.outstandingLoanBalance > 0
                              ? ' (' +
                                  game.player.loanDaysOutstanding.toString() +
                                  'D' +
                                  (game.player.loanDaysOutstanding >= 3
                                      ? '!'
                                      : '') +
                                  ')'
                              : ''),
                      textAlign: TextAlign.right,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
            ],
          ),
          SizedBox(height: app.standardPadding),
          Container(
            width: app.displayWidth * .95,
            height: app.display2Height * .8,
            alignment: Alignment.topCenter,
            child: Center(
              child: Container(
                width: app.displayWidth * .95,
                height: app.display2Height * .8,
                color: game.activeCasinoGame.isEmpty
                    ? Colors.black54
                    : Colors.transparent,
                child: getCasinoMainContentWidget(),
              ),
            ),
          ),
          SizedBox(height: app.standardPadding),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                //'CREDITS: \$' + game.player.currentShip.credits.toString(),
                'CREDITS AND LOANS',
                width: app.displayWidth * .25,
                height: app.displayWidth * .175 * .25,
                clickFn: () {
                  app.showSimpleDialog(
                      'CREDITS: \$' +
                          game.player.currentShip.credits.toString() +
                          ' / LOANS: \$' +
                          game.player.outstandingLoanBalance.toString(),
                      'Need more money? Why not try the bank? Or even better, how about a \'friendly\' house loan?\n\nInterest rate: Fuggedaboutit',
                      ['BANK', 'TAKE LOAN', 'REPAY LOAN', 'CLOSE'], (btn) {
                    if (btn == 'BANK') {
                      if (game.activeCasinoGame.isNotEmpty &&
                          game.casinoGameStarted &&
                          !game.casinoGameFinished) {
                        app.showSimpleDialog(
                            'WARNING!',
                            'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?',
                            ['YES', 'NO'], (btn) {
                          if (btn == 'YES') {
                            game.leaveCasino();
                            game.display = 'port';
                            game.displaySubMode = 'bank';
                            app.notifier.rebuildGameScreen();
                          }
                        });
                      } else {
                        game.leaveCasino();
                        game.display = 'port';
                        game.displaySubMode = 'bank';
                        app.notifier.rebuildGameScreen();
                      }
                    } else if (btn == 'TAKE LOAN') {
                      int maxOutstandingDaysAllowed =
                          (game.galaxy.getIntProperty('casinoLoanMaxDays') *
                              (game.player.isEvil ? 2 : 1));

                      if (game.player.loanDaysOutstanding >
                          maxOutstandingDaysAllowed) {
                        app.showSimpleDialog(
                            'WARNING',
                            'We refuse. Your last loan is in default beyond ' +
                                maxOutstandingDaysAllowed.toString() +
                                ' days. We aren\'t a charity. Get your affairs in order or else.',
                            ['OK'],
                            (_) {});
                        return;
                      }

                      int maxLoan = game.player.getMaxLoanForPlayer();

                      if (maxLoan <= 0) {
                        app.showSimpleMessageDialog('WARNING',
                            'We\'ve given you as much as we can give you. It\'s time for you to pay us back. We have a friend who will be visiting you soon.');
                        return;
                      }

                      app.showCalculatorEntryDialog(
                          'ENTER AMOUNT (MAX: ' +
                              maxLoan.toInt().toString() +
                              '):',
                          '',
                          true,
                          maxLoan.toInt().toString().length,
                          maxLoan.floor(), (btn, value) {
                        if (btn.toLowerCase() == 'done') {
                          int loanAmountRequested =
                              value.isNotEmpty ? int.parse(value) : 0;

                          // Check if the requested loan amount is greater than 0 and within the player's credit limit, for now, CHANGE LATER
                          if (loanAmountRequested > 0 &&
                              loanAmountRequested <= maxLoan) {
                            double casinoInterestRate = game.galaxy
                                .getDoubleProperty('casinoInterestRate');
                            if (game.player.isEvil) {
                              casinoInterestRate = casinoInterestRate * .5;
                            }

                            app.showSimpleDialog(
                                'CONFIRM',
                                'You will be in debt to the casino!\n\n' +
                                    (casinoInterestRate *
                                            (game.player.isEvil ? 1.5 : 3))
                                        .toStringAsFixed(1) +
                                    '% immediately. ' +
                                    casinoInterestRate.toStringAsFixed(1) +
                                    '% every day thereafter.\n\nAre you absolutely sure?',
                                ['YES', 'NO'], (btn) {
                              if (btn == 'YES') {
                                createCasinoLoan(loanAmountRequested);
                              }
                            });
                          }
                        }
                      });
                    } else if (btn == 'REPAY LOAN') {
                      int maxToShowOnSlider = min(
                          game.player.outstandingLoanBalance,
                          game.player.currentShip.credits);
                      // This will set maxToShowOnSlider to whichever is lower: the outstanding loan balance or the cash on hand.

                      if (game.player.outstandingLoanBalance == 0) {
                        app.showSimpleDialog(
                            'CONFIRM',
                            'You currently have no outstanding loans.',
                            ['CLOSE'],
                            (btn) {});
                      } else {
                        app.showCalculatorEntryDialog(
                            'LOANS: \$' +
                                game.player.outstandingLoanBalance.toString() +
                                '\nAMOUNT TO PAY BACK (MAX: ' +
                                maxToShowOnSlider.toInt().toString() +
                                '):',
                            '',
                            true,
                            maxToShowOnSlider.toInt().toString().length,
                            maxToShowOnSlider.floor(), (btn, value) {
                          if (btn.toLowerCase() == 'done') {
                            int paybackAmount =
                                value.isNotEmpty ? int.parse(value) : 0;
                            String msg = 'You will be paying back \$' +
                                paybackAmount.toString() +
                                ' to the casino.';
                            if (paybackAmount <
                                game.player.outstandingLoanBalance) {
                              msg +=
                                  '\n\nBe aware, the total amount you owe is \$' +
                                      game.player.outstandingLoanBalance
                                          .toString() +
                                      '.';
                            }
                            if (paybackAmount > 0 &&
                                paybackAmount <= maxToShowOnSlider) {
                              app.showSimpleDialog(
                                  'CONFIRM', msg, ['YES', 'NO'], (btn) {
                                if (btn == 'YES') {
                                  paybackLoan(paybackAmount);
                                }
                              });
                            }
                          }
                        });
                      }
                    }
                  });
                },
              ),
              SizedBox(width: app.standardPadding),
              if (game.activeCasinoGame.isNotEmpty)
                AppButtonWidget(
                  'QUIT ' +
                      getCasinoGameName(game.activeCasinoGame).toUpperCase(),
                  width: app.displayWidth * .2,
                  height: app.displayWidth * .175 * .25,
                  clickFn: () {
                    if (game.casinoGameStarted && !game.casinoGameFinished) {
                      app.showSimpleDialog(
                          'WARNING!',
                          'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?',
                          ['YES', 'NO'], (btn) {
                        if (btn == 'YES') {
                          game.clearCasinoGame();
                          app.notifier.rebuildAll();
                        }
                      });
                    } else {
                      game.clearCasinoGame();
                      app.notifier.rebuildAll();
                    }
                  },
                  textAlign: TextAlign.center,
                ),
              if (game.activeCasinoGame.isNotEmpty)
                SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'EXIT CASINO',
                width: app.displayWidth * .2,
                height: app.displayWidth * .175 * .25,
                clickFn: () {
                  if (game.activeCasinoGame.isNotEmpty &&
                      game.casinoGameStarted &&
                      !game.casinoGameFinished) {
                    app.showSimpleDialog(
                        'WARNING!',
                        'GAME IN PROGRESS! IF YOU HAVE ANY ACTIVE BETS YOU WILL LOSE YOUR MONEY. CONTINUE?',
                        ['YES', 'NO'], (btn) {
                      if (btn == 'YES') {
                        game.leaveCasino();
                        app.notifier.rebuildGameScreen();
                      }
                    });
                  } else {
                    game.leaveCasino();
                    app.notifier.rebuildGameScreen();
                  }
                },
              ),
            ],
          ),
          SizedBox(height: app.standardPadding),
        ],
      ),
    );
  }
}
