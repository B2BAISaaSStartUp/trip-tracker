import 'package:material_ui/material_ui.dart';

import '../../core/api/api_exception.dart';
import '../../core/auth/auth_api.dart';
import '../../core/auth/auth_user.dart';
import 'auth_layout.dart';
import 'auth_validators.dart';

/// Signs in with e-mail and password. On success the tokens are already saved and [onSignedIn] is called.
class LoginScreen extends StatefulWidget {
  const LoginScreen({
    super.key,
    required this.auth,
    required this.onSignedIn,
    required this.onCreateAccount,
    required this.onUseDemo,
  });

  final AuthApi auth;
  final void Function(AuthUser user) onSignedIn;
  final VoidCallback onCreateAccount;
  final VoidCallback onUseDemo;

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _form = GlobalKey<FormState>();
  final _email = TextEditingController();
  final _password = TextEditingController();

  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_busy || !_form.currentState!.validate()) {
      return;
    }

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      final user = await widget.auth.login(email: _email.text.trim(), password: _password.text);
      if (mounted) {
        widget.onSignedIn(user);
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    } on Exception {
      if (mounted) {
        setState(() => _error = 'Something went wrong. Try again.');
      }
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return AuthLayout(
      title: 'Welcome back',
      subtitle: 'Sign in to see your trips.',
      child: Form(
        key: _form,
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.stretch,
          children: [
            if (_error != null) ...[
              AuthErrorBanner(message: _error!),
              const SizedBox(height: 16),
            ],
            TextFormField(
              key: const ValueKey('login-email'),
              controller: _email,
              decoration: authInputDecoration('E-mail'),
              keyboardType: TextInputType.emailAddress,
              autofillHints: const [AutofillHints.email],
              textInputAction: TextInputAction.next,
              validator: AuthValidators.email,
            ),
            const SizedBox(height: 16),
            TextFormField(
              key: const ValueKey('login-password'),
              controller: _password,
              decoration: authInputDecoration('Password'),
              obscureText: true,
              autofillHints: const [AutofillHints.password],
              textInputAction: TextInputAction.done,
              onFieldSubmitted: (_) => _submit(),
              validator: AuthValidators.passwordRequired,
            ),
            const SizedBox(height: 24),
            AuthSubmitButton(label: 'Sign in', busy: _busy, onPressed: _submit),
            const SizedBox(height: 8),
            TextButton(onPressed: _busy ? null : widget.onCreateAccount, child: const Text('Create an account')),
            TextButton(onPressed: _busy ? null : widget.onUseDemo, child: const Text('Use demo data')),
          ],
        ),
      ),
    );
  }
}
