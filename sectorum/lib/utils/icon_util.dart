import 'package:flutter/material.dart';

class IconUtil {
  static const Map<String, IconData> _iconMap = {
    'swap_vert': Icons.swap_vert,
    'airline_stops': Icons.airline_stops,
    'remove_red_eye': Icons.remove_red_eye,
    'lock': Icons.lock,
    'zoom_out_map': Icons.zoom_out_map,
    'shield': Icons.shield,
  };

  static Icon getIconFromName(String name, double size, Color color) {
    if (name.startsWith('icon')) {
      name = name.substring(4);
    }

    IconData ico = _iconMap[name] ?? Icons.cancel;

    return Icon(ico, size: size, color: color);
  }
}
