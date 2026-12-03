import 'package:material_ui/material_ui.dart';

import '../../core/auth/app_mode.dart';
import '../../core/auth/app_session.dart';
import '../../core/auth/auth_api.dart';
import '../../theme/app_colors.dart';
import '../../theme/glass.dart';

/// Opens the account sheet over the current screen.
Future<void> showAccountSheet(BuildContext context, {required AppSession session, required AuthApi auth}) {
  return showModalBottomSheet<void>(
    context: context,
    backgroundColor: Colors.transparent,
    builder: (sheetContext) => AccountSheet(
      session: session,
      auth: auth,
      onClose: () => Navigator.of(sheetContext).pop(),
    ),
  );
}

/// Who is signed in, how to sign out, and the switch between demo data and the real API.
class AccountSheet extends StatelessWidget {
  const AccountSheet({super.key, required this.session, required this.auth, required this.onClose});

  final AppSession session;
  final AuthApi auth;

  /// Closes the sheet. Called before the session changes, so the sheet is gone when the screen behind it is replaced.
  final VoidCallback onClose;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final user = session.user;

    return SafeArea(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: GlassPanel(
          padding: const EdgeInsets.all(20),
          child: Column(
            mainAxisSize: MainAxisSize.min,
            crossAxisAlignment: CrossAxisAlignment.stretch,
            children: [
              if (session.mode == AppMode.demo) ...[
                Text('Demo data', style: text.titleMedium),
                const SizedBox(height: 4),
                Text(
                  'You are looking at built-in sample trips. Nothing here is saved on a server.',
                  style: text.bodyMedium?.copyWith(color: AppColors.textSecondary),
                ),
                const SizedBox(height: 16),
                FilledButton(
                  onPressed: () {
                    onClose();
                    session.useLive();
                  },
                  child: const Text('Use the real API'),
                ),
              ] else ...[
                Text(user?.displayName ?? 'Signed in', style: text.titleMedium),
                if (user != null) ...[
                  const SizedBox(height: 4),
                  Text(user.email, style: text.bodyMedium?.copyWith(color: AppColors.textSecondary)),
                ],
                const SizedBox(height: 16),
                FilledButton(
                  onPressed: () {
                    onClose();
                    session.signOut(auth);
                  },
                  child: const Text('Sign out'),
                ),
                TextButton(
                  onPressed: () {
                    onClose();
                    session.useDemo();
                  },
                  child: const Text('Use demo data'),
                ),
              ],
            ],
          ),
        ),
      ),
    );
  }
}
