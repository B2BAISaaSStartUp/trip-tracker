import 'package:material_ui/material_ui.dart';

import '../../core/auth/auth_api.dart';
import '../../core/auth/auth_user.dart';
import 'login_screen.dart';
import 'register_screen.dart';

/// What a signed-out user sees on the real API: the sign-in form, with a way to the sign-up form and back.
class AuthFlow extends StatefulWidget {
  const AuthFlow({super.key, required this.auth, required this.onSignedIn, required this.onUseDemo});

  final AuthApi auth;
  final void Function(AuthUser user) onSignedIn;
  final VoidCallback onUseDemo;

  @override
  State<AuthFlow> createState() => _AuthFlowState();
}

class _AuthFlowState extends State<AuthFlow> {
  bool _registering = false;

  @override
  Widget build(BuildContext context) {
    return _registering
        ? RegisterScreen(
            key: const ValueKey('register'),
            auth: widget.auth,
            onSignedIn: widget.onSignedIn,
            onHaveAccount: () => setState(() => _registering = false),
            onUseDemo: widget.onUseDemo,
          )
        : LoginScreen(
            key: const ValueKey('login'),
            auth: widget.auth,
            onSignedIn: widget.onSignedIn,
            onCreateAccount: () => setState(() => _registering = true),
            onUseDemo: widget.onUseDemo,
          );
  }
}
