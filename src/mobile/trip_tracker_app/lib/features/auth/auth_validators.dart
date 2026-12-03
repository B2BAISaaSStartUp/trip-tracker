/// Checks of the sign-up form. They repeat the server's rules so that a mistake is shown at once, but the API
/// checks again and has the final say.
abstract final class AuthValidators {
  static const passwordMinLength = 8;

  /// The API's limit for a display name.
  static const nameMaxLength = 100;

  static const passwordRule = 'At least 8 characters, with a letter and a digit';

  static final _letter = RegExp(r'\p{L}', unicode: true);
  static final _digit = RegExp('[0-9]');
  static final _email = RegExp(r'^[^@\s]+@[^@\s]+$');

  static String? name(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return 'Name is required';
    }

    return text.length > nameMaxLength ? 'Name must be at most $nameMaxLength characters' : null;
  }

  static String? email(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return 'E-mail is required';
    }

    return _email.hasMatch(text) ? null : 'Enter a valid e-mail address';
  }

  /// The sign-in form only asks for something: the password policy applies to a new password.
  static String? passwordRequired(String? value) =>
      value == null || value.isEmpty ? 'Password is required' : null;

  /// At least 8 characters, a letter of any case and script, and a digit 0-9 (the server's rule).
  static String? newPassword(String? value) {
    if (value == null || value.isEmpty) {
      return 'Password is required';
    }

    final strong = value.length >= passwordMinLength && _letter.hasMatch(value) && _digit.hasMatch(value);
    return strong ? null : 'Use at least 8 characters, with a letter and a digit';
  }
}
