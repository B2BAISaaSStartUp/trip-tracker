/// The signed-in account, as the API describes it (`UserDto`). It never holds password data.
class AuthUser {
  const AuthUser({required this.id, required this.email, required this.displayName, required this.role});

  factory AuthUser.fromJson(Map<String, dynamic> json) => AuthUser(
        id: json['id'] as String,
        email: json['email'] as String,
        displayName: json['displayName'] as String,
        role: json['role'] as String,
      );

  final String id;
  final String email;
  final String displayName;

  /// `User` or `Admin`.
  final String role;
}
