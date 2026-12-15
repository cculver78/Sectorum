import 'package:flutter/material.dart';
import 'package:sectorum/sectorum_app.dart';

class CorporationLogoWidget extends StatelessWidget {
  final int galaxyID;
  final int corporationID;
  final bool hasCustomLogo;
  final int customLogoRevision;
  final double size;
  final Widget? fallback;

  CorporationLogoWidget({
    required this.galaxyID,
    required this.corporationID,
    required this.hasCustomLogo,
    this.customLogoRevision = 0,
    this.size = 64.0,
    this.fallback,
  });

  @override
  Widget build(BuildContext context) {
    if (!hasCustomLogo || corporationID <= 0) {
      return fallback ?? SizedBox.shrink();
    }

    return Container(
      width: size,
      height: size,
      child: Image.network(
        '${SectorumApp.SERVER_URL}api/logos/galaxies/$galaxyID/corporations/$corporationID/logo?rev=$customLogoRevision',
        fit: BoxFit.contain,
        errorBuilder: (context, error, stackTrace) {
          debugPrint('Corporation logo load failed for galaxy $galaxyID, corporation $corporationID: $error');
          return fallback ?? SizedBox.shrink();
        },
      ),
    );
  }
}
