import 'package:flutter_test/flutter_test.dart';
import 'package:trip_tracker_app/features/auth/auth_validators.dart';

void main() {
  group('newPassword (at least 8 characters, a letter and a digit)', () {
    test('accepts a letter of any case, with a digit', () {
      for (final password in ['PASSWORD1', 'password1', 'Passw0rd', 'ПАРОЛЬ123', '1234567a']) {
        expect(AuthValidators.newPassword(password), isNull, reason: password);
      }
    });

    test('rejects a short one, one without a digit and one without a letter', () {
      for (final password in ['short1', 'nodigitshere', 'PASSWORDONLY', '12345678', '!!!!!!!!1']) {
        expect(AuthValidators.newPassword(password), AuthValidatorsMessages.weak, reason: password);
      }
    });

    test('does not count digits other than 0-9 (the server does not)', () {
      expect(AuthValidators.newPassword('password\u0661'), AuthValidatorsMessages.weak);
    });

    test('asks for a password when it is empty or missing', () {
      expect(AuthValidators.newPassword(''), 'Password is required');
      expect(AuthValidators.newPassword(null), 'Password is required');
    });
  });

  group('passwordRequired (sign-in)', () {
    test('only asks for something, whatever it is', () {
      expect(AuthValidators.passwordRequired('x'), isNull);
      expect(AuthValidators.passwordRequired(''), 'Password is required');
    });
  });

  group('email', () {
    test('accepts an address and ignores spaces around it', () {
      expect(AuthValidators.email('ann@example.com'), isNull);
      expect(AuthValidators.email('  ann@example.com  '), isNull);
    });

    test('rejects an empty value and a value that is not an address', () {
      expect(AuthValidators.email(''), 'E-mail is required');
      expect(AuthValidators.email('   '), 'E-mail is required');
      for (final value in ['ann', 'ann@', '@example.com', 'a nn@example.com', 'a@b@c']) {
        expect(AuthValidators.email(value), 'Enter a valid e-mail address', reason: value);
      }
    });
  });

  group('name', () {
    test('needs something other than spaces, and at most 100 characters', () {
      expect(AuthValidators.name('Ann'), isNull);
      expect(AuthValidators.name('   '), 'Name is required');
      expect(AuthValidators.name('a' * 100), isNull);
      expect(AuthValidators.name('a' * 101), 'Name must be at most 100 characters');
    });
  });
}

/// The text of the password message, so that the tests do not repeat it.
abstract final class AuthValidatorsMessages {
  static const weak = 'Use at least 8 characters, with a letter and a digit';
}
