import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/sectorum_game.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class TransactItemWithCountWidget extends StatefulWidget {
  String title = '';
  double width = 0;
  double height = 0;
  int sliderMin = 0;
  int sliderMax = 0;
  String transactMode = '';
  String img = '';
  int itemPrice = 0;
  Function(String, int)? transactCallbackFn;

  TransactItemWithCountWidget({
    this.title = '',
    this.width = 0,
    this.height = 0,
    this.sliderMin = 0,
    this.sliderMax = 0,
    this.transactMode = '',
    this.img = '',
    this.itemPrice = 0,
    this.transactCallbackFn,
  });

  @override
  State<TransactItemWithCountWidget> createState() => _TransactItemWithCountWidgetState();
}

class _TransactItemWithCountWidgetState extends State<TransactItemWithCountWidget> {
  SectorumApp app = SectorumApp.instance;
  SectorumGame game = SectorumApp.instance.game;

  int transactCount = 1;

  @override
  Widget build(BuildContext context) {
    double padding = widget.width * .05;

    return Container(
      width: widget.width,
      height: widget.height - 10,
      padding: EdgeInsets.all(app.portraitDisplay ? padding * 2 : padding),
      decoration: BoxDecoration(
        image: DecorationImage(image: AssetImage('assets/images/infoframelarge.png'), fit: BoxFit.fill),
      ),
      child: Column(
        mainAxisAlignment: MainAxisAlignment.start,
        children: [
          Row(
            mainAxisAlignment: widget.img.isNotEmpty ? MainAxisAlignment.spaceBetween : MainAxisAlignment.center,
            children: [
              if (widget.img.isNotEmpty)
                SizedBox(
                  width: app.portraitDisplay ? app.screenWidth * .1 : app.screenHeight * .075,
                  height: app.portraitDisplay ? app.screenWidth * .1 : app.screenHeight * .075,
                  child: Image.asset(widget.img, fit: BoxFit.fill),
                ),
              Text(widget.title.split('\n')[0], textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_LARGE),
              if (widget.img.isNotEmpty)
                SizedBox(
                  width: app.portraitDisplay ? app.screenWidth * .1 : app.screenHeight * .075,
                  height: app.portraitDisplay ? app.screenWidth * .1 : app.screenHeight * .075,
                  child: Image.asset(widget.img, fit: BoxFit.fill),
                ),
            ],
          ),
          if (widget.title.split('\n').length > 1) Text(widget.title.split('\n')[1], textAlign: TextAlign.center, style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
          if (app.portraitDisplay) SizedBox(height: app.standardPadding * 2),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              if (app.landscapeDisplay)
                Container(
                  width: widget.width * .075,
                  height: widget.width * .1,
                  alignment: Alignment.centerLeft,
                ),
              Container(
                width: widget.width * .1,
                height: widget.width * .1,
                alignment: Alignment.centerRight,
                child: MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      setState(() {
                        transactCount = 0;
                      });
                    },
                    child: Container(
                      width: app.portraitDisplay ? widget.width * .05 : widget.width * .035,
                      height: app.portraitDisplay ? widget.width * .05 : widget.width * .035,
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: Colors.purple,
                        border: Border.all(width: 1.0, color: Colors.white),
                        borderRadius: BorderRadius.circular(2),
                      ),
                      child: Icon(
                        Icons.refresh,
                        color: Colors.white,
                        size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                      ),
                    ),
                  ),
                ),
              ),
              Container(
                width: widget.width * .12,
                height: widget.width * .1,
                alignment: Alignment.center,
                child: GestureDetector(
                  onTap: () {
                    setState(() {
                      transactCount = widget.sliderMax;
                    });
                  },
                  child: Text('MAX', style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_MEDIUM),
                ),
              ),
              Container(
                width: widget.width * .5,
                height: widget.width * .1,
                child: Slider(
                  min: 0.0,
                  max: widget.sliderMax * 1.0,
                  activeColor: Colors.purple,
                  inactiveColor: Colors.purple.shade100,
                  thumbColor: Colors.pink,
                  divisions: widget.sliderMax > 100 ? 100 : widget.sliderMax,
                  value: transactCount * 1.0,
                  onChanged: (value) {
                    setState(() {
                      transactCount = value.floor();
                    });
                  },
                ),
              ),
              Container(
                width: widget.width * .1,
                height: widget.width * .1,
                alignment: Alignment.centerLeft,
                child: Text(transactCount.toString(), style: app.portraitDisplay ? TextStyles.DISPLAY_TEXT_LARGE : TextStyles.DISPLAY_TEXT_MEDIUM),
              ),
              Container(
                width: widget.width * .1,
                height: widget.width * .1,
                alignment: Alignment.centerLeft,
                child: MouseRegion(
                  cursor: SystemMouseCursors.click,
                  child: GestureDetector(
                    onTap: () {
                      app.showCalculatorEntryDialog('ENTER AMOUNT (MAX: ' + widget.sliderMax.toString() + '):', '', true, widget.sliderMax.toString().length, widget.sliderMax, (btn, value) {
                        if (btn.toLowerCase() == 'done') {
                          transactCount = int.parse(value);
                          setState(() {});
                        }
                      });
                    },
                    child: Container(
                      width: app.portraitDisplay ? widget.width * .05 : widget.width * .035,
                      height: app.portraitDisplay ? widget.width * .05 : widget.width * .035,
                      alignment: Alignment.center,
                      decoration: BoxDecoration(
                        color: Colors.purple,
                        border: Border.all(width: 1.0, color: Colors.white),
                        borderRadius: BorderRadius.circular(2),
                      ),
                      child: Icon(
                        Icons.numbers,
                        color: Colors.white,
                        size: (app.portraitDisplay ? TextStyles.SMALL_FONT_SIZE : 24) * app.fontSizeRatio,
                      ),
                    ),
                  ),
                ),
              ),
            ],
          ),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text('PRICE:', style: ((transactCount * widget.itemPrice > game.player.currentShip.credits) && widget.transactMode == 'BUY') ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red) : TextStyles.DISPLAY_TEXT_MEDIUM),
            ],
          ),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              Text('\$' + (transactCount * widget.itemPrice).toString(), style: ((transactCount * widget.itemPrice > game.player.currentShip.credits) && widget.transactMode == 'BUY') ? TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(color: Colors.red) : TextStyles.DISPLAY_TEXT_MEDIUM),
            ],
          ),
          Expanded(child: SizedBox()),
          Row(
            mainAxisAlignment: MainAxisAlignment.center,
            children: [
              AppButtonWidget(
                widget.transactMode.toUpperCase(),
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                disabled: transactCount == 0,
                clickFn: () {
                  game.customWidgetOverlay = null;
                  game.showingCustomWidgetOverlay = false;

                  app.notifier.rebuildGameScreen();

                  if (widget.transactCallbackFn != null) {
                    widget.transactCallbackFn!(widget.transactMode.toUpperCase(), transactCount);
                  }
                },
              ),
              SizedBox(width: app.standardPadding),
              AppButtonWidget(
                'CANCEL',
                width: app.standardButtonWidth,
                height: app.standardButtonHeight,
                clickFn: () {
                  game.customWidgetOverlay = null;
                  game.showingCustomWidgetOverlay = false;

                  app.notifier.rebuildGameScreen();
                },
              ),
            ],
          ),
        ],
      ),
    );
  }
}
