import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/models/port.dart';
import 'package:sectorum/models/ship.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/app_button_widget.dart';

class PortStatusBar extends StatelessWidget {
  final Port port;
  final bool isAtPort;
  final bool isOwner;
  final bool showGeneralDetails;
  final Ship? dockedShip;
  final VoidCallback onInfoTap;

  const PortStatusBar({
    super.key,
    required this.port,
    required this.isAtPort,
    required this.isOwner,
    required this.showGeneralDetails,
    required this.dockedShip,
    required this.onInfoTap,
  });

  List<String> _summaryItems() {
    List<String> items = [];
    double pendingUpgradeDays = port.pendingUpgrades + port.pendingFuelUpgrades + port.pendingOrganicsUpgrades + port.pendingEquipmentUpgrades;

    if (port.portBuildDaysRemaining > 0) {
      items.add('UNDER CONSTRUCTION: ' + port.portBuildDaysRemaining.toString() + ' DAYS REM');
    }

    if (pendingUpgradeDays > 0 && showGeneralDetails) {
      items.add('UPGRADING: ' + pendingUpgradeDays.ceil().toString() + ' DAYS REM');
    }

    if (isAtPort && port.portType == Constants.PORT_TYPE_STANDARD) {
      items.add('TRADE GUARANTEED');
      items.add('ROBBABLE: ' + _formatCredits(port.robbableCredits));
    }

    if (isAtPort && port.portType != Constants.PORT_TYPE_STANDARD && port.portType != Constants.PORT_TYPE_STARDOCK) {
      items.add('PORT CREDITS: ' + _formatCredits(port.creditsOnPort));
    }

    if (isOwner) {
      items.add('OWNER PROFIT: ' + _formatCredits(port.ownerProfitCredits));
      items.add('PRODUCTIVITY: ' + port.productivityPct.toString() + '%');
    }

    if (dockedShip != null && showGeneralDetails) {
      items.add('DOCKED: ' + dockedShip!.shipName.toUpperCase() + ' (' + dockedShip!.owningPlayerName.toUpperCase() + ')');
    }

    if (items.isEmpty) {
      items.add('PORT STATUS AVAILABLE');
    }

    return items;
  }

  String _formatCredits(int credits) {
    return '\$' + TextStyles.NUMBER_FORMATTER.format(credits);
  }

  @override
  Widget build(BuildContext context) {
    SectorumApp app = SectorumApp.instance;
    double padding = app.standardPadding > 0 ? app.standardPadding : 8;
    TextStyle statusStyle = app.portraitDisplay ? TextStyles.DISPLAY_TEXT_MEDIUM_SMALL : TextStyles.DISPLAY_TEXT_SMALL;
    double infoButtonWidth = app.narrowButtonWidth > 0 ? app.narrowButtonWidth * 1.25 : 140;
    double infoButtonHeight = app.narrowButtonHeight > 0 ? app.narrowButtonHeight : infoButtonWidth * .25;

    return Container(
      key: const ValueKey('port_status_bar'),
      width: double.infinity,
      constraints: BoxConstraints(minHeight: padding * 4),
      padding: EdgeInsets.symmetric(horizontal: padding, vertical: padding * .5),
      decoration: BoxDecoration(
        color: Colors.black54,
        border: Border.all(color: Colors.white24),
      ),
      child: Row(
        crossAxisAlignment: CrossAxisAlignment.center,
        children: [
          Expanded(
            child: LayoutBuilder(
              builder: (context, constraints) {
                double maxItemWidth = constraints.maxWidth * .9;

                return Wrap(
                  spacing: padding * 1.25,
                  runSpacing: padding * .25,
                  crossAxisAlignment: WrapCrossAlignment.center,
                  children: _summaryItems()
                      .map(
                        (item) => ConstrainedBox(
                          constraints: BoxConstraints(maxWidth: maxItemWidth),
                          child: Text(
                            item,
                            maxLines: 1,
                            overflow: TextOverflow.ellipsis,
                            style: statusStyle,
                          ),
                        ),
                      )
                      .toList(),
                );
              },
            ),
          ),
          SizedBox(width: padding),
          SizedBox(
            key: const ValueKey('port_info_button'),
            width: infoButtonWidth,
            height: infoButtonHeight,
            child: AppButtonWidget(
              'PORT INFO',
              width: infoButtonWidth,
              height: infoButtonHeight,
              clickFn: onInfoTap,
            ),
          ),
        ],
      ),
    );
  }
}

class PortMetricsPanel extends StatelessWidget {
  final Port port;
  final bool isAtPort;
  final bool isOwner;
  final bool showGeneralDetails;
  final Ship? dockedShip;

  const PortMetricsPanel({
    super.key,
    required this.port,
    required this.isAtPort,
    required this.isOwner,
    required this.showGeneralDetails,
    required this.dockedShip,
  });

  String _formatCredits(int credits) {
    return '\$' + TextStyles.NUMBER_FORMATTER.format(credits);
  }

  List<_PortInfoSectionData> _getSections() {
    List<_PortInfoSectionData> sections = [];
    double pendingUpgradeDays = port.pendingUpgrades + port.pendingFuelUpgrades + port.pendingOrganicsUpgrades + port.pendingEquipmentUpgrades;

    List<_PortInfoValue> status = [];
    if (port.portBuildDaysRemaining > 0) {
      status.add(_PortInfoValue('UNDER CONSTRUCTION', port.portBuildDaysRemaining.toString() + ' DAYS REM'));
    } else if (pendingUpgradeDays > 0 && showGeneralDetails) {
      status.add(_PortInfoValue('UPGRADE STATUS', pendingUpgradeDays.ceil().toString() + ' DAYS REMAINING'));
    } else {
      status.add(_PortInfoValue('UPGRADE STATUS', 'OPERATIONAL'));
    }
    sections.add(_PortInfoSectionData('STATUS', status));

    List<_PortInfoValue> economy = [];
    if (isAtPort && port.portType == Constants.PORT_TYPE_STANDARD) {
      economy.add(_PortInfoValue('TRADE LIQUIDITY', 'GUARANTEED'));
      economy.add(_PortInfoValue('ROBBABLE', _formatCredits(port.robbableCredits)));
    } else if (isAtPort && port.portType != Constants.PORT_TYPE_STARDOCK) {
      economy.add(_PortInfoValue('PORT CREDITS', _formatCredits(port.creditsOnPort)));
    }
    if (economy.isNotEmpty) {
      sections.add(_PortInfoSectionData('ECONOMY', economy));
    }

    List<_PortInfoValue> ownership = [];
    if (port.owningPlayerName.isNotEmpty) {
      ownership.add(_PortInfoValue('OWNER', port.owningPlayerName.toUpperCase()));
    }
    if (isOwner) {
      ownership.add(_PortInfoValue('OWNER PROFIT', _formatCredits(port.ownerProfitCredits)));
      if (isAtPort) {
        ownership.add(_PortInfoValue('WITHDRAWAL', 'SHIP OPS → WITHDRAW PROFIT'));
      }
      ownership.add(_PortInfoValue('PRODUCTIVITY', port.productivityPct.toString() + '%'));
    }
    if (ownership.isNotEmpty) {
      sections.add(_PortInfoSectionData('OWNERSHIP', ownership));
    }

    if (port.portBuildDaysRemaining == 0 && port.portType != Constants.PORT_TYPE_STARDOCK && showGeneralDetails) {
      sections.add(
        _PortInfoSectionData(
          'SECURITY AND DEFENSE',
          [
            _PortInfoValue('SECURITY LEVEL', port.portSecurityLevel.toString()),
            _PortInfoValue('DEFENSE LEVEL', port.portDefenseLevel.toString()),
          ],
        ),
      );
    }

    if (dockedShip != null && showGeneralDetails) {
      sections.add(
        _PortInfoSectionData(
          'DOCKED SHIP',
          [
            _PortInfoValue('SHIP', dockedShip!.shipName.toUpperCase()),
            _PortInfoValue('OWNER', dockedShip!.owningPlayerName.toUpperCase()),
          ],
        ),
      );
    }

    return sections;
  }

  @override
  Widget build(BuildContext context) {
    SectorumApp app = SectorumApp.instance;
    double padding = app.standardPadding > 0 ? app.standardPadding : 8;
    TextStyle bodyStyle = app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL;
    List<_PortInfoSectionData> sections = _getSections();

    return Container(
      padding: EdgeInsets.all(padding),
      decoration: BoxDecoration(color: Colors.black12, border: Border.all(color: Colors.white24)),
      child: SingleChildScrollView(
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            Text('PORT METRICS', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_MEDIUM),
            SizedBox(height: padding),
            for (int i = 0; i < sections.length; i++) ...[
              if (i > 0) SizedBox(height: padding),
              _PortInfoSection(section: sections[i], bodyStyle: bodyStyle, padding: padding),
            ],
          ],
        ),
      ),
    );
  }
}

class PortInfoWidget extends StatelessWidget {
  final Port port;
  final bool isAtPort;
  final bool isOwner;
  final bool showGeneralDetails;
  final Ship? dockedShip;

  const PortInfoWidget({
    super.key,
    required this.port,
    required this.isAtPort,
    required this.isOwner,
    required this.showGeneralDetails,
    required this.dockedShip,
  });

  String _formatCredits(int credits) {
    return '\$' + TextStyles.NUMBER_FORMATTER.format(credits);
  }

  List<_PortInfoSectionData> _getSections() {
    List<_PortInfoSectionData> sections = [];
    double pendingUpgradeDays = port.pendingUpgrades + port.pendingFuelUpgrades + port.pendingOrganicsUpgrades + port.pendingEquipmentUpgrades;

    List<_PortInfoValue> status = [];
    if (port.portBuildDaysRemaining > 0) {
      status.add(_PortInfoValue('UNDER CONSTRUCTION', port.portBuildDaysRemaining.toString() + ' DAYS REM'));
    }
    if (pendingUpgradeDays > 0 && showGeneralDetails) {
      status.add(_PortInfoValue('PORT IS UPGRADING', pendingUpgradeDays.ceil().toString() + ' DAYS REM'));
    }
    if (status.isEmpty) {
      status.add(_PortInfoValue('STATUS', 'OPERATIONAL'));
    }
    sections.add(_PortInfoSectionData('STATUS', status));

    List<_PortInfoValue> economy = [];
    if (isAtPort && port.portType == Constants.PORT_TYPE_STANDARD) {
      economy.add(_PortInfoValue('TRADE LIQUIDITY', 'GUARANTEED'));
      economy.add(_PortInfoValue('ROBBABLE', _formatCredits(port.robbableCredits)));
    }
    if (isAtPort && port.portType != Constants.PORT_TYPE_STANDARD && port.portType != Constants.PORT_TYPE_STARDOCK) {
      economy.add(_PortInfoValue('PORT CREDITS', _formatCredits(port.creditsOnPort)));
    }
    if (economy.isNotEmpty) {
      sections.add(_PortInfoSectionData('ECONOMY', economy));
    }

    List<_PortInfoValue> ownership = [];
    if (port.owningPlayerName.isNotEmpty) {
      ownership.add(_PortInfoValue('OWNER', port.owningPlayerName.toUpperCase()));
    }
    if (isOwner) {
      ownership.add(_PortInfoValue('OWNER PROFIT', _formatCredits(port.ownerProfitCredits)));
      if (isAtPort) {
        ownership.add(_PortInfoValue('WITHDRAWAL', 'SHIP OPS → WITHDRAW PROFIT'));
      }
      ownership.add(_PortInfoValue('PRODUCTIVITY', port.productivityPct.toString() + '%'));
    }
    if (ownership.isNotEmpty) {
      sections.add(_PortInfoSectionData('OWNERSHIP', ownership));
    }

    if (port.portBuildDaysRemaining == 0 && port.portType != Constants.PORT_TYPE_STARDOCK && showGeneralDetails) {
      sections.add(
        _PortInfoSectionData(
          'DEFENSE',
          [
            _PortInfoValue('SECURITY LEVEL', port.portSecurityLevel.toString()),
            _PortInfoValue('DEFENSE LEVEL', port.portDefenseLevel.toString()),
          ],
        ),
      );
    }

    if (dockedShip != null && showGeneralDetails) {
      sections.add(
        _PortInfoSectionData(
          'DOCKED SHIP',
          [
            _PortInfoValue('SHIP', dockedShip!.shipName.toUpperCase()),
            _PortInfoValue('OWNER', dockedShip!.owningPlayerName.toUpperCase()),
          ],
        ),
      );
    }

    return sections;
  }

  @override
  Widget build(BuildContext context) {
    SectorumApp app = SectorumApp.instance;
    double padding = app.standardPadding > 0 ? app.standardPadding : 8;
    TextStyle bodyStyle = app.portraitDisplay ? TextStyles.DISPLAY_TEXT_SMALL : TextStyles.DISPLAY_TEXT_XSMALL;
    double closeButtonWidth = app.standardButtonWidth > 0 ? app.standardButtonWidth * .7 : 140;
    double closeButtonHeight = app.standardButtonHeight > 0 ? app.standardButtonHeight : closeButtonWidth * .25;

    return Container(
      key: const ValueKey('port_info_panel'),
      width: double.infinity,
      height: double.infinity,
      padding: EdgeInsets.fromLTRB(padding * 4, padding * 2, padding * 4, padding * 4),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text('PORT INFO', textAlign: TextAlign.center, style: TextStyles.DISPLAY_TEXT_LARGE),
          SizedBox(height: padding),
          Expanded(
            child: SingleChildScrollView(
              child: LayoutBuilder(
                builder: (context, constraints) {
                  bool useTwoColumns = !app.portraitDisplay && constraints.maxWidth >= 600;
                  double sectionWidth = useTwoColumns ? (constraints.maxWidth - padding) / 2 : constraints.maxWidth;

                  return Wrap(
                    spacing: padding,
                    runSpacing: padding,
                    children: _getSections()
                        .map(
                          (section) => SizedBox(
                            width: sectionWidth,
                            child: _PortInfoSection(section: section, bodyStyle: bodyStyle, padding: padding),
                          ),
                        )
                        .toList(),
                  );
                },
              ),
            ),
          ),
          SizedBox(height: padding),
          Center(
            child: AppButtonWidget(
              'CLOSE',
              width: closeButtonWidth,
              height: closeButtonHeight,
              clickFn: app.closeDialog,
            ),
          ),
        ],
      ),
    );
  }
}

class _PortInfoSectionData {
  final String title;
  final List<_PortInfoValue> values;

  const _PortInfoSectionData(this.title, this.values);
}

class _PortInfoValue {
  final String label;
  final String value;

  const _PortInfoValue(this.label, this.value);
}

class _PortInfoSection extends StatelessWidget {
  final _PortInfoSectionData section;
  final TextStyle bodyStyle;
  final double padding;

  const _PortInfoSection({
    required this.section,
    required this.bodyStyle,
    required this.padding,
  });

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: EdgeInsets.all(padding),
      decoration: BoxDecoration(
        color: Colors.black38,
        border: Border.all(color: Colors.white24),
      ),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text(section.title, style: TextStyles.DISPLAY_TEXT_MEDIUM.copyWith(fontWeight: FontWeight.bold)),
          SizedBox(height: padding * .5),
          for (int i = 0; i < section.values.length; i++) ...[
            if (i > 0) SizedBox(height: padding * .35),
            _PortInfoRow(value: section.values[i], bodyStyle: bodyStyle, padding: padding),
          ],
        ],
      ),
    );
  }
}

class _PortInfoRow extends StatelessWidget {
  final _PortInfoValue value;
  final TextStyle bodyStyle;
  final double padding;

  const _PortInfoRow({
    required this.value,
    required this.bodyStyle,
    required this.padding,
  });

  @override
  Widget build(BuildContext context) {
    return Row(
      crossAxisAlignment: CrossAxisAlignment.start,
      children: [
        Expanded(
          flex: 5,
          child: Text(value.label, maxLines: 2, overflow: TextOverflow.ellipsis, style: bodyStyle.copyWith(color: Colors.white70)),
        ),
        SizedBox(width: padding),
        Expanded(
          flex: 6,
          child: Text(value.value, maxLines: 2, overflow: TextOverflow.ellipsis, textAlign: TextAlign.right, style: bodyStyle),
        ),
      ],
    );
  }
}
