import 'package:flutter/material.dart';

class CloakDecloakPulse extends StatefulWidget {
  final Widget child;
  final bool enabled;

  const CloakDecloakPulse({Key? key, required this.child, this.enabled = true}) : super(key: key);

  @override
  _CloakDecloakPulseState createState() => _CloakDecloakPulseState();
}

class _CloakDecloakPulseState extends State<CloakDecloakPulse> with SingleTickerProviderStateMixin {
  late AnimationController _controller;
  late Animation<double> _animation;

  @override
  void initState() {
    super.initState();
    _controller = AnimationController(
      vsync: this,
      duration: const Duration(milliseconds: 300),
    );
    _animation = Tween<double>(begin: 0.1, end: 1.0).animate(
      CurvedAnimation(parent: _controller, curve: Curves.easeInOut),
    );
    if (widget.enabled) {
      _controller.repeat(reverse: true);
    }
  }

  @override
  void didUpdateWidget(covariant CloakDecloakPulse oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (widget.enabled != oldWidget.enabled) {
      if (widget.enabled) {
        _controller.repeat(reverse: true);
      } else {
        _controller.stop();
        _controller.value = 1.0;
      }
    }
  }

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  @override
  Widget build(BuildContext context) {
    if (!widget.enabled) {
      return widget.child;
    }
    return FadeTransition(
      opacity: _animation,
      child: widget.child,
    );
  }
}
