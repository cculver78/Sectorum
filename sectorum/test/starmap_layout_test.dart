import 'dart:ui';

import 'package:flutter_test/flutter_test.dart';
import 'package:sectorum/widgets/display/starmap_display_widget.dart';

void main() {
  test('starmap notes begin below the sector card', () {
    const Rect sectorRect = Rect.fromLTWH(100, 200, 120, 120);

    Rect notesRect = starmapNoteRect(sectorRect);

    expect(notesRect.top, sectorRect.bottom);
    expect(notesRect.left, lessThan(sectorRect.left));
    expect(notesRect.width, greaterThan(sectorRect.width));
  });
}
