import 'dart:convert';
import 'dart:typed_data';

import 'package:file_picker/file_picker.dart';
import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:flutter/material.dart';
import 'package:sectorum/galaxy_manager.dart';
import 'package:sectorum/models/logo_status.dart';
import 'package:sectorum/protocol_codes.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/server.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/widgets/app_button_widget.dart';
import 'package:sectorum/utils/web_image_picker.dart'
    if (dart.library.html) 'package:sectorum/utils/web_image_picker_web.dart'
    as web_picker;

class CustomLogoManagementWidget extends StatefulWidget {
  @override
  _CustomLogoManagementWidgetState createState() => _CustomLogoManagementWidgetState();
}

class _CustomLogoManagementWidgetState extends State<CustomLogoManagementWidget> {
  SectorumApp app = SectorumApp.instance;
  LogoStatus? status;
  bool loading = true;
  bool uploading = false;

  @override
  void initState() {
    super.initState();
    _loadStatus();
  }

  void _loadStatus() {
    setState(() {
      loading = true;
    });
    app.galaxyManager.getAccountLogoStatus((result) {
      if (result != ProtocolCodes.FAILURE && result != ProtocolCodes.SESSION_EXPIRED) {
        try {
          setState(() {
            status = LogoStatus.fromJson(jsonDecode(result));
            loading = false;
          });
        } catch (e) {
          setState(() {
            loading = false;
          });
        }
      } else {
        setState(() {
          loading = false;
        });
      }
    });
  }

  void _pickAndUpload() async {
    Uint8List? fileBytes;
    String? fileName;

    if (kIsWeb) {
      // Use native dart:html file picker on web — the file_picker plugin's
      // MethodChannel does not work on web (MissingPluginException).
      try {
        final picked = await web_picker.pickImageWeb();
        if (picked != null) {
          fileBytes = picked['bytes'] as Uint8List;
          fileName = picked['name'] as String;
        }
      } catch (e) {
        app.showFlushbarMessage('Unable to open file picker. Please try again.');
        return;
      }
    } else {
      // Non-web platforms use the file_picker plugin.
      try {
        FilePickerResult? result = await FilePicker.pickFiles(
          type: FileType.image,
          withData: true,
        );
        if (result != null && result.files.single.bytes != null) {
          fileBytes = result.files.single.bytes!;
          fileName = result.files.single.name;
        }
      } catch (e) {
        app.showFlushbarMessage('Unable to open file picker. Please try again.');
        return;
      }
    }

    if (fileBytes != null && fileName != null) {
      if (fileBytes.length > 2 * 1024 * 1024) {
        app.showFlushbarMessage('File is too large. Maximum size is 2MB.');
        return;
      }

      setState(() {
        uploading = true;
      });

      String res = await Server.uploadLogo(fileBytes, fileName);
      if (res.toLowerCase().contains('"success":true')) {
        _loadStatus();
      } else {
        app.showFlushbarMessage('Upload failed: $res');
      }

      setState(() {
        uploading = false;
      });
    }
  }

  void _deleteLogo() async {
    String? confirm = await showDialog<String>(
      context: context,
      builder: (context) {
        TextEditingController ctrl = TextEditingController();
        return AlertDialog(
          title: Text('DELETE CUSTOM LOGO', style: TextStyles.TEXT_LARGE),
          backgroundColor: Colors.black87,
          content: Column(
            mainAxisSize: MainAxisSize.min,
            children: [
              Text('This will permanently delete your approved logo across all galaxies and corporations.', style: TextStyles.TEXT_MEDIUM),
              SizedBox(height: app.standardPadding),
              Text('Type "DELETE MY LOGO" to confirm:', style: TextStyles.TEXT_MEDIUM_ACCENT),
              SizedBox(height: app.standardPadding),
              Material(
                color: Colors.transparent,
                child: TextField(
                  controller: ctrl,
                  style: TextStyles.TEXT_MEDIUM,
                  decoration: InputDecoration(
                    border: OutlineInputBorder(borderSide: BorderSide(color: Colors.white24)),
                    enabledBorder: OutlineInputBorder(borderSide: BorderSide(color: Colors.white24)),
                    focusedBorder: OutlineInputBorder(borderSide: BorderSide(color: Colors.white70)),
                  ),
                ),
              ),
              SizedBox(height: app.standardPadding * 2),
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  AppButtonWidget(
                    'CANCEL',
                    width: app.standardButtonWidth,
                    height: app.standardButtonHeight,
                    clickFn: () => Navigator.of(context).pop(null),
                  ),
                  SizedBox(width: app.standardPadding),
                  AppButtonWidget(
                    'DELETE',
                    width: app.standardButtonWidth,
                    height: app.standardButtonHeight,
                    forceBgColor: Colors.red.withOpacity(0.3),
                    clickFn: () => Navigator.of(context).pop(ctrl.text),
                  ),
                ],
              )
            ],
          ),
        );
      },
    );

    if (confirm != null && confirm.toUpperCase() == 'DELETE MY LOGO') {
      setState(() {
        loading = true;
      });
      app.galaxyManager.deleteAccountLogo((res) {
        if (res == ProtocolCodes.SUCCESS) {
          _loadStatus();
        } else {
          setState(() {
            loading = false;
          });
          app.showFlushbarMessage('Failed to delete logo.');
        }
      });
    } else if (confirm != null) {
      app.showFlushbarMessage('Confirmation text did not match.');
    }
  }

  @override
  Widget build(BuildContext context) {
    Widget content;

    if (loading) {
      content = Center(child: Text('LOADING...', style: TextStyles.TEXT_LARGE));
    } else if (status == null) {
      content = Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Text('Error loading logo status.', style: TextStyles.TEXT_MEDIUM.copyWith(color: Colors.red)),
            SizedBox(height: app.standardPadding * 2),
            AppButtonWidget('CLOSE', width: app.standardButtonWidth, height: app.standardButtonHeight, clickFn: () => Navigator.of(context).pop()),
          ],
      );
    } else {
      bool hasSub = status!.isSubscriptionActive;

      content = Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            if (!hasSub) ...[
              Text('A Private Hosting subscription is required to upload a Custom Corporation Logo.', style: TextStyles.TEXT_MEDIUM.copyWith(color: Colors.red)),
              SizedBox(height: app.standardPadding * 2),
            ],
            if (status!.fileStatus == 'Stored' && status!.moderationStatus == 'Approved') ...[
              Text('APPROVED LOGO', style: TextStyles.TEXT_MEDIUM.copyWith(color: Colors.green)),
              SizedBox(height: app.standardPadding),
              Container(
                width: 128,
                height: 128,
                decoration: BoxDecoration(border: Border.all(color: Colors.white24)),
                child: Image.network(
                  '${SectorumApp.SERVER_URL}api/logos/user/logo?v=${status!.revision}',
                  headers: {'X-Sectorum-Session': app.user.sessionGUID},
                  fit: BoxFit.contain,
                  errorBuilder: (ctx, err, stack) => Icon(Icons.broken_image, color: Colors.white54, size: 48),
                ),
              ),
            ] else if (status!.fileStatus == 'Stored' && status!.moderationStatus == 'Pending') ...[
              Text('LOGO PENDING MODERATION', style: TextStyles.TEXT_MEDIUM_ACCENT),
              SizedBox(height: app.standardPadding),
              Container(
                width: 128,
                height: 128,
                decoration: BoxDecoration(border: Border.all(color: Colors.white24)),
                child: Image.network(
                  '${SectorumApp.SERVER_URL}api/logos/user/logo?v=${status!.revision}',
                  headers: {'X-Sectorum-Session': app.user.sessionGUID},
                  fit: BoxFit.contain,
                  errorBuilder: (ctx, err, stack) => Icon(Icons.broken_image, color: Colors.white54, size: 48),
                ),
              ),
            ] else ...[
              Text('NO ACTIVE LOGO', style: TextStyles.TEXT_MEDIUM),
            ],
            
            if (status!.moderationStatus == 'Rejected') ...[
              SizedBox(height: app.standardPadding),
              Text('Your last upload was rejected.', style: TextStyles.TEXT_MEDIUM.copyWith(color: Colors.red)),
            ],

            SizedBox(height: app.standardPadding * 2),
            Text(
              'UPLOAD REQUIREMENTS',
              style: TextStyles.TEXT_MEDIUM_ACCENT,
              textAlign: TextAlign.center,
            ),
            SizedBox(height: app.standardPadding * .5),
            Text(
              'PNG, JPG, or WebP · Max 2 MB · Max 4096 × 4096 px\nResized to 128 × 128 px square after upload',
              style: TextStyles.TEXT_SMALL.copyWith(color: Colors.white70),
              textAlign: TextAlign.center,
            ),

            SizedBox(height: app.standardPadding * 2),

            if (uploading)
              Text('UPLOADING...', style: TextStyles.TEXT_MEDIUM_ACCENT)
            else ...[
              Row(
                mainAxisAlignment: MainAxisAlignment.center,
                children: [
                  AppButtonWidget(
                    'UPLOAD NEW LOGO',
                    width: app.standardButtonWidth,
                    height: app.standardButtonHeight,
                    disabled: !hasSub,
                    clickFn: _pickAndUpload,
                  ),
                  if (status!.fileStatus != 'None' && status!.fileStatus != 'Deleted') ...[
                    SizedBox(width: app.standardPadding),
                    AppButtonWidget(
                      'DELETE LOGO',
                      width: app.standardButtonWidth,
                      height: app.standardButtonHeight,
                      forceBgColor: Colors.red.withOpacity(0.3),
                      clickFn: _deleteLogo,
                    ),
                  ],
                ],
              ),
            ],
            SizedBox(height: app.standardPadding * 2),
            AppButtonWidget('CLOSE', width: app.standardButtonWidth, height: app.standardButtonHeight, clickFn: () => Navigator.of(context).pop()),
          ],
      );
    }

    return Dialog(
      backgroundColor: Colors.black87,
      child: Padding(
        padding: EdgeInsets.all(app.standardPadding * 2),
        child: content,
      ),
    );
  }
}
