import 'package:flutter/material.dart';
import 'package:google_sign_in_web/web_only.dart' as google_web;

Widget buildGoogleSignInButton({required VoidCallback onPressed}) {
  // Google Identity Services owns the click handler on web. Authentication is
  // delivered through GoogleSignIn.onCurrentUserChanged.
  return google_web.renderButton();
}
