import 'package:flutter/material.dart';
import 'package:flutter/services.dart';

class TextFieldWidget extends StatefulWidget {
  String defaultText = '';
  String hintText = '';
  bool password = false;
  int maxLines = 1;
  int maxLength = 100;
  bool centerText = false;
  bool numbersOnly = false;
  TextInputAction enterKeyAction = TextInputAction.next;
  TextStyle? textStyle;
  Color? bgColor;
  Color? cursorColor;

  Function? stateResetFn;
  Function? stateRequestFocusFn;
  Function(String)? stateUpdateTextFn;
  TextEditingController? stateController;

  String text = '';
  Function(String)? onSubmitText = (_) {};

  TextFieldWidget({
    super.key,
    this.defaultText = '',
    this.hintText = '',
    this.password = false,
    this.maxLines = 1,
    this.maxLength = 100,
    this.enterKeyAction = TextInputAction.next,
    this.onSubmitText,
    this.centerText = false,
    this.numbersOnly = false,
    this.textStyle,
    this.bgColor,
    this.cursorColor,
  });

  void reset() {
    if (stateResetFn != null) {
      stateResetFn!();
    }
  }

  void requestFocus() {
    if (stateRequestFocusFn != null) {
      stateRequestFocusFn!();
    }
  }

  void updateText(String txt) {
    if (stateUpdateTextFn != null) {
      text = txt;
      stateUpdateTextFn!(txt);
    }
  }

  TextEditingController get controller => stateController!;

  @override
  State<TextFieldWidget> createState() => _TextFieldWidgetState();
}

class _TextFieldWidgetState extends State<TextFieldWidget> {
  TextEditingController textController = TextEditingController();
  FocusNode focusNode = FocusNode();

  Function? resetFnReg;

  bool firstLoad = true;

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();

    if (firstLoad) {
      textController.text = widget.defaultText;
      widget.text = widget.defaultText;

      textController.selection = TextSelection(baseOffset: 0, extentOffset: textController.text.length);

      firstLoad = false;

      widget.stateResetFn = resetFn;
      widget.stateRequestFocusFn = requestFocusFn;
      widget.stateUpdateTextFn = updateTextFn;
      widget.stateController = textController;
    }
  }

  void resetFn() {
    textController.text = '';
    widget.text = '';
    focusNode.requestFocus();
  }

  void requestFocusFn() {
    focusNode.requestFocus();
  }

  void updateTextFn(String txt) {
    textController.text = txt;
    widget.text = txt;
  }

  @override
  Widget build(BuildContext context) {
    return TextField(
      controller: textController,
      focusNode: focusNode,
      decoration: InputDecoration(
        hintText: widget.hintText,
        hintStyle: widget.textStyle ?? const TextStyle(color: Colors.grey, fontSize: 18, fontFamily: 'Verdana'),
        isDense: true,
        labelText: '',
        border: InputBorder.none,
        fillColor: widget.bgColor ?? Colors.white,
        counterText: '',
        floatingLabelBehavior: FloatingLabelBehavior.always,
        filled: true,
      ),
      style: widget.textStyle ?? const TextStyle(color: Colors.black, fontSize: 18, fontFamily: 'Verdana'),
      keyboardType: widget.maxLines > 1 ? TextInputType.multiline : TextInputType.text,
      obscureText: widget.password,
      autocorrect: false,
      autofocus: true,
      cursorColor: widget.cursorColor ?? Colors.black,
      textAlign: widget.centerText ? TextAlign.center : TextAlign.left,
      textAlignVertical: TextAlignVertical.top,
      maxLines: widget.maxLines,
      maxLength: widget.maxLength,
      textInputAction: widget.enterKeyAction,
      inputFormatters: widget.numbersOnly
          ? <TextInputFormatter>[
              FilteringTextInputFormatter.allow(RegExp('[0-9]')),
            ]
          : null,
      onChanged: (value) {
        widget.text = value;
      },
      onEditingComplete: () {
        widget.text = textController.text;
      },
      onSubmitted: (value) {
        widget.text = textController.text;

        if (widget.onSubmitText != null) {
          widget.onSubmitText!(textController.text);
        }
      },
    );
  }
}
