import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/settings.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class SafeOverlayContent extends StatelessWidget {
  final Widget? child;
  final String source;
  final VoidCallback? onClose;

  const SafeOverlayContent({
    super.key,
    required this.child,
    required this.source,
    this.onClose,
  });

  @override
  Widget build(BuildContext context) {
    if (child == null) {
      return SafeOverlayErrorPanel(
        source: source,
        error: 'No display content was available.',
        onClose: onClose,
      );
    }

    return child!;
  }
}

class SafeOverlayErrorPanel extends StatelessWidget {
  final String source;
  final Object? error;
  final StackTrace? stackTrace;
  final VoidCallback? onClose;

  const SafeOverlayErrorPanel({
    super.key,
    this.source = 'display',
    this.error,
    this.stackTrace,
    this.onClose,
  });

  factory SafeOverlayErrorPanel.fromFlutterError(FlutterErrorDetails details) {
    final app = SectorumApp.instance;
    app.log('DISPLAY ERROR: ${details.exceptionAsString()}\n${details.stack ?? ''}');

    return SafeOverlayErrorPanel(
      source: details.context?.toString() ?? 'display',
      error: details.exceptionAsString(),
      stackTrace: details.stack,
      onClose: app.closePopups,
    );
  }

  @override
  Widget build(BuildContext context) {
    final app = SectorumApp.instance;
    final width = app.stageContentWidth > 0 ? app.stageContentWidth * .45 : 520.0;
    final panelWidth = width < 320 ? 320.0 : width;
    final height = app.stageContentHeight > 0 ? app.stageContentHeight * .34 : 280.0;
    final detail = error == null ? '' : error.toString();
    final showStackTrace = Settings.debugMode && stackTrace != null;

    return Container(
      width: panelWidth,
      constraints: BoxConstraints(
        minWidth: 320,
        maxWidth: panelWidth,
        minHeight: 220,
      ),
      padding: EdgeInsets.all(app.standardPadding > 0 ? app.standardPadding * 2 : 18),
      decoration: BoxDecoration(
        color: Colors.black,
        border: Border.all(color: Colors.redAccent, width: 2),
      ),
      child: SizedBox(
        height: height,
        child: Column(
          mainAxisAlignment: MainAxisAlignment.center,
          crossAxisAlignment: CrossAxisAlignment.center,
          children: [
            Text('DISPLAY ERROR', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_LARGE.copyWith(color: Colors.redAccent)),
            SizedBox(height: app.standardPadding > 0 ? app.standardPadding * 2 : 16),
            Text(
              'Something went wrong while opening this panel. You can close it and continue playing.',
              textAlign: TextAlign.center,
              style: TextStyles.DISPLAY_TEXT_MEDIUM,
            ),
            if (detail.isNotEmpty) ...[
              SizedBox(height: app.standardPadding > 0 ? app.standardPadding * 2 : 16),
              Text(
                'If reporting this, include the message below:',
                textAlign: TextAlign.center,
                style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.white70),
              ),
              SizedBox(height: app.standardPadding > 0 ? app.standardPadding : 8),
              Flexible(
                child: SingleChildScrollView(
                  child: Text(
                    detail,
                    textAlign: TextAlign.left,
                    style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.orangeAccent),
                  ),
                ),
              ),
            ] else
              Expanded(child: SizedBox()),
            if (showStackTrace) ...[
              SizedBox(height: app.standardPadding > 0 ? app.standardPadding : 8),
              Flexible(
                child: SingleChildScrollView(
                  child: Text(
                    '$source:\n$stackTrace',
                    textAlign: TextAlign.left,
                    style: TextStyles.DISPLAY_TEXT_SMALL.copyWith(color: Colors.white38),
                  ),
                ),
              ),
            ],
            AppButtonWidget(
              'CLOSE',
              width: app.narrowButtonWidth > 0 ? app.narrowButtonWidth : 120,
              height: app.narrowButtonHeight > 0 ? app.narrowButtonHeight : 48,
              clickFn: () {
                if (onClose != null) {
                  onClose!();
                } else {
                  app.closePopups();
                }
              },
            ),
          ],
        ),
      ),
    );
  }
}
