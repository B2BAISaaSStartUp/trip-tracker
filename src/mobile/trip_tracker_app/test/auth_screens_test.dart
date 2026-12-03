import 'dart:async';

import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:trip_tracker_app/core/api/api_exception.dart';
import 'package:trip_tracker_app/core/auth/auth_user.dart';
import 'package:trip_tracker_app/features/auth/login_screen.dart';
import 'package:trip_tracker_app/features/auth/register_screen.dart';
import 'package:trip_tracker_app/theme/app_theme.dart';

import 'fake_auth_api.dart';

Widget _host(Widget screen) => MaterialApp(theme: AppTheme.dark(), home: screen);

/// A tall screen, so that the whole form is on it and every button can be tapped.
void _tallScreen(WidgetTester tester) {
  tester.view.physicalSize = const Size(900, 1800);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
}

void main() {
  group('LoginScreen', () {
    late FakeAuthApi auth;
    late List<AuthUser> signedIn;
    late int createAccount;
    late int useDemo;

    setUp(() {
      auth = FakeAuthApi();
      signedIn = [];
      createAccount = 0;
      useDemo = 0;
    });

    Future<void> open(WidgetTester tester) async {
      _tallScreen(tester);
      await tester.pumpWidget(_host(LoginScreen(
        auth: auth,
        onSignedIn: signedIn.add,
        onCreateAccount: () => createAccount++,
        onUseDemo: () => useDemo++,
      )));
    }

    Future<void> fill(WidgetTester tester, {String email = 'ann@example.com', String password = 'Passw0rd1'}) async {
      await tester.enterText(find.byKey(const ValueKey('login-email')), email);
      await tester.enterText(find.byKey(const ValueKey('login-password')), password);
    }

    testWidgets('empty fields show what is missing and call nothing', (tester) async {
      await open(tester);

      await tester.tap(find.text('Sign in'));
      await tester.pump();

      expect(find.text('E-mail is required'), findsOneWidget);
      expect(find.text('Password is required'), findsOneWidget);
      expect(auth.logins, isEmpty);
      expect(signedIn, isEmpty);
    });

    testWidgets('an e-mail that is not an address is refused before the request', (tester) async {
      await open(tester);
      await fill(tester, email: 'not-an-address');

      await tester.tap(find.text('Sign in'));
      await tester.pump();

      expect(find.text('Enter a valid e-mail address'), findsOneWidget);
      expect(auth.logins, isEmpty);
    });

    testWidgets('sends the trimmed e-mail and the password as typed, then reports the user', (tester) async {
      await open(tester);
      await fill(tester, email: '  ann@example.com  ', password: ' Passw0rd1 ');

      await tester.tap(find.text('Sign in'));
      await tester.pumpAndSettle();

      expect(auth.logins.single.email, 'ann@example.com');
      expect(auth.logins.single.password, ' Passw0rd1 ');
      expect(signedIn, [testUser]);
    });

    testWidgets('shows the answer of the server and stays on the form', (tester) async {
      auth.failure = const ApiException('E-mail or password is incorrect', statusCode: 401);
      await open(tester);
      await fill(tester);

      await tester.tap(find.text('Sign in'));
      await tester.pumpAndSettle();

      expect(find.text('E-mail or password is incorrect'), findsOneWidget);
      expect(signedIn, isEmpty);
      expect(find.text('Sign in'), findsOneWidget); // The button is back, not stuck on a spinner.
    });

    testWidgets('an unexpected failure shows a general message', (tester) async {
      auth.failure = const FormatException('bad answer');
      await open(tester);
      await fill(tester);

      await tester.tap(find.text('Sign in'));
      await tester.pumpAndSettle();

      expect(find.text('Something went wrong. Try again.'), findsOneWidget);
    });

    testWidgets('while the request is on its way the button is a spinner and a second tap does nothing', (tester) async {
      auth.gate = Completer<void>();
      await open(tester);
      await fill(tester);

      await tester.tap(find.text('Sign in'));
      await tester.pump();

      expect(find.byType(CircularProgressIndicator), findsOneWidget);
      expect(find.text('Sign in'), findsNothing);

      await tester.tap(find.byType(FilledButton), warnIfMissed: false);
      await tester.pump();
      expect(auth.logins, hasLength(1));

      auth.gate!.complete();
      await tester.pumpAndSettle();
      expect(signedIn, [testUser]);
    });

    testWidgets('the links open the sign-up form and switch to demo data', (tester) async {
      await open(tester);

      await tester.tap(find.text('Create an account'));
      await tester.tap(find.text('Use demo data'));

      expect(createAccount, 1);
      expect(useDemo, 1);
    });

    testWidgets('hides the password', (tester) async {
      await open(tester);

      final field = tester.widget<EditableText>(
        find.descendant(of: find.byKey(const ValueKey('login-password')), matching: find.byType(EditableText)),
      );

      expect(field.obscureText, isTrue);
    });
  });

  group('RegisterScreen', () {
    late FakeAuthApi auth;
    late List<AuthUser> signedIn;
    late int haveAccount;

    setUp(() {
      auth = FakeAuthApi();
      signedIn = [];
      haveAccount = 0;
    });

    Future<void> open(WidgetTester tester) async {
      _tallScreen(tester);
      await tester.pumpWidget(_host(RegisterScreen(
        auth: auth,
        onSignedIn: signedIn.add,
        onHaveAccount: () => haveAccount++,
        onUseDemo: () {},
      )));
    }

    Future<void> fill(
      WidgetTester tester, {
      String name = 'Ann',
      String email = 'ann@example.com',
      String password = 'Passw0rd1',
    }) async {
      await tester.enterText(find.byKey(const ValueKey('register-name')), name);
      await tester.enterText(find.byKey(const ValueKey('register-email')), email);
      await tester.enterText(find.byKey(const ValueKey('register-password')), password);
    }

    testWidgets('explains the password rule up front', (tester) async {
      await open(tester);

      expect(find.text('At least 8 characters, with a letter and a digit'), findsOneWidget);
    });

    testWidgets('empty fields show what is missing and call nothing', (tester) async {
      await open(tester);

      await tester.tap(find.text('Create account'));
      await tester.pump();

      expect(find.text('Name is required'), findsOneWidget);
      expect(find.text('E-mail is required'), findsOneWidget);
      expect(find.text('Password is required'), findsOneWidget);
      expect(auth.registrations, isEmpty);
    });

    for (final password in ['short1', 'nodigitshere', 'PASSWORDONLY', '12345678']) {
      testWidgets('the weak password "$password" is refused before the request', (tester) async {
        await open(tester);
        await fill(tester, password: password);

        await tester.tap(find.text('Create account'));
        await tester.pump();

        expect(find.text('Use at least 8 characters, with a letter and a digit'), findsOneWidget);
        expect(auth.registrations, isEmpty);
      });
    }

    testWidgets('a password of capitals and a digit is accepted: any letter will do', (tester) async {
      await open(tester);
      await fill(tester, name: '  Ann  ', email: '  ann@example.com  ', password: 'PASSWORD1');

      await tester.tap(find.text('Create account'));
      await tester.pumpAndSettle();

      final sent = auth.registrations.single;
      expect(sent.displayName, 'Ann');
      expect(sent.email, 'ann@example.com');
      expect(sent.password, 'PASSWORD1');
      expect(signedIn, [testUser]);
    });

    testWidgets('shows the answer of the server, for example that the e-mail is taken', (tester) async {
      auth.failure = emailTaken;
      await open(tester);
      await fill(tester);

      await tester.tap(find.text('Create account'));
      await tester.pumpAndSettle();

      expect(find.text('An account with this e-mail already exists'), findsOneWidget);
      expect(signedIn, isEmpty);
      expect(find.text('Create account'), findsOneWidget);
    });

    testWidgets('the link goes back to the sign-in form', (tester) async {
      await open(tester);

      await tester.tap(find.text('I already have an account'));

      expect(haveAccount, 1);
    });
  });
}
