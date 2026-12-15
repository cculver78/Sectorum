import 'package:flutter/material.dart';

class BlorpFlashWidget extends StatefulWidget {
  final VoidCallback onComplete;

  const BlorpFlashWidget({Key? key, required this.onComplete}) : super(key: key);

  @override
  _BlorpFlashWidgetState createState() => _BlorpFlashWidgetState();
}

class _BlorpFlashWidgetState extends State<BlorpFlashWidget> with SingleTickerProviderStateMixin {
  late AnimationController _controller;
  late Animation<double> _animation;

  @override
  void initState() {
    super.initState();
    // A quick flash (100ms in, 400ms out)
    _controller = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 500),
    );
    _animation = Tween<double>(begin: 1.0, end: 0.0).animate(CurvedAnimation(
      parent: _controller,
      curve: Curves.easeOutCubic,
    ));

    _controller.addStatusListener((status) {
      if (status == AnimationStatus.completed) {
        widget.onComplete();
      }
    });

    _controller.forward();
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    return Positioned.fill(
      child: IgnorePointer(
        child: AnimatedBuilder(
          animation: _animation,
          builder: (context, child) {
            return Container(
              color: Colors.white.withOpacity(_animation.value),
            );
          },
        ),
      ),
    );
  }
}
