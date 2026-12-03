/// Where the app takes its data from.
enum AppMode {
  /// Built-in demo trips; no server and no sign-in needed.
  demo,

  /// The real API; needs a signed-in user.
  live,
}
