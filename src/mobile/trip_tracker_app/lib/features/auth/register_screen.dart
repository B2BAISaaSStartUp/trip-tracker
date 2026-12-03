import 'package:material_ui/material_ui.dart';

import '../../core/api/api_exception.dart';
import '../../core/auth/auth_api.dart';
import '../../core/auth/auth_user.dart';
import 'auth_layout.dart';
import 'auth_validators.dart';

/// Creates an account and signs it in. On success the tokens are already saved and [onSignedIn] is called.
class RegisterScreen extends StatefulWidget {
  const RegisterScreen({
    super.key,
    required this.auth,
    required this.onSignedIn,
    required this.onHaveAccount,
    required this.onUseDemo,
  });

  final AuthApi auth;
  final void Function(AuthUser user) onSignedIn;
  final VoidCallback onHaveAccount;
  final VoidCallback onUseDemo;

  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController();
  final _email = TextEditingController();
  final _password = TextEditingController();

  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _name.dispose();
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
      final user = await widget.auth.register(
        email: _email.text.trim(),
        password: _password.text,
        displayName: _name.text.trim(),
      );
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
      title: 'Create your account',
      subtitle: 'Plan trips and record routes.',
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
              key: const ValueKey('register-name'),
              controller: _name,
              decoration: authInputDecoration('Name'),
              textCapitalization: TextCapitalization.words,
              autofillHints: const [AutofillHints.name],
              textInputAction: TextInputAction.next,
              validator: AuthValidators.name,
            ),
            const SizedBox(height: 16),
            TextFormField(
              key: const ValueKey('register-email'),
              controller: _email,
              decoration: authInputDecoration('E-mail'),
              keyboardType: TextInputType.emailAddress,
              autofillHints: const [AutofillHints.email],
              textInputAction: TextInputAction.next,
              validator: AuthValidators.email,
            ),
            const SizedBox(height: 16),
            TextFormField(
              key: const ValueKey('register-password'),
              controller: _password,
              decoration: authInputDecoration('Password', helper: AuthValidators.passwordRule),
              obscureText: true,
              autofillHints: const [AutofillHints.newPassword],
              textInputAction: TextInputAction.done,
              onFieldSubmitted: (_) => _submit(),
              validator: AuthValidators.newPassword,
            ),
            const SizedBox(height: 24),
            AuthSubmitButton(label: 'Create account', busy: _busy, onPressed: _submit),
            const SizedBox(height: 8),
            TextButton(onPressed: _busy ? null : widget.onHaveAccount, child: const Text('I already have an account')),
            TextButton(onPressed: _busy ? null : widget.onUseDemo, child: const Text('Use demo data')),
          ],
        ),
      ),
    );
  }
}
