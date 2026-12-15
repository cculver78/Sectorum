import 'dart:ui';

class CanvasUtil {
  static Rect getResizedRect(Rect rect, double pct, [bool keepCenterPoint = true]) {
    Rect newRect = rect;

    double centerX = rect.left + (rect.width * .5);
    double centerY = rect.top + (rect.height * .5);

    double newWidth = rect.width * pct;
    double newHeight = rect.height * pct;

    if (keepCenterPoint) {
      newRect = Rect.fromLTWH(centerX - (newWidth * .5), centerY - (newHeight * .5), newWidth, newHeight);
    }

    return newRect;
  }
}
