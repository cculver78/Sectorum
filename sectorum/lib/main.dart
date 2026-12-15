import 'package:flutter/material.dart';
import 'package:sectorum/constants.dart';
import 'package:sectorum/screens/home_screen.dart';
import 'package:sectorum/sectorum_app.dart';
import 'package:sectorum/widgets/safe_overlay_content.dart';

import 'package:sectorum/settings.dart';

void main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await Settings.load();
  ErrorWidget.builder = (FlutterErrorDetails details) => SafeOverlayErrorPanel.fromFlutterError(details);
  runApp(const MyApp());
}

class MyApp extends StatelessWidget {
  const MyApp({super.key});

  // This widget is the root of your application.
  @override
  Widget build(BuildContext context) {
    // initialize the app singleton
    SectorumApp.instance;

    return MaterialApp(
      title: 'SECTORUM',
      theme: ThemeData(
        // This is the theme of your application.
        //
        // Try running your application with "flutter run". You'll see the
        // application has a blue toolbar. Then, without quitting the app, try
        // changing the primarySwatch below to Colors.green and then invoke
        // "hot reload" (press "r" in the console where you ran "flutter run",
        // or simply save your changes to "hot reload" in a Flutter IDE).
        // Notice that the counter didn't reset back to zero; the application
        // is not restarted.
        primarySwatch: Colors.blue,
        fontFamily: Constants.GAME_FONT,
        scrollbarTheme: const ScrollbarThemeData().copyWith(
          thumbColor: MaterialStateProperty.all(Colors.white70),
          trackColor: MaterialStateProperty.all(Colors.white38),
          thickness: MaterialStateProperty.all(20),
        ),
      ),
      home: const HomeScreen(),
    );
  }
}
