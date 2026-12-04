import 'package:flutter/foundation.dart';
import 'package:geolocator/geolocator.dart';
import 'package:permission_handler/permission_handler.dart';

import 'location_service.dart';

/// [LocationService] on top of the `geolocator` plugin.
class GeolocatorLocationService implements LocationService {
  @override
  Future<GeoPosition> getCurrentPosition() async {
    await _ensurePermission();

    final position = await Geolocator.getCurrentPosition(
      locationSettings: const LocationSettings(accuracy: LocationAccuracy.high),
    );

    return _toGeoPosition(position);
  }

  @override
  Stream<GeoPosition> watchPosition({required double distanceFilterMeters}) async* {
    await _ensurePermission();
    await _askToShowTheRecordingNotification();

    final distanceFilter = distanceFilterMeters.round();
    final settings = defaultTargetPlatform == TargetPlatform.android
        ? AndroidSettings(
            accuracy: LocationAccuracy.high,
            distanceFilter: distanceFilter,
            // Keeps the app alive while recording: Android shows this notification until the stream is cancelled.
            foregroundNotificationConfig: const ForegroundNotificationConfig(
              notificationTitle: 'Trip Tracker is recording your route',
              notificationText: 'Open the app and press Stop to finish.',
              notificationChannelName: 'Route recording',
              enableWakeLock: true,
              setOngoing: true,
            ),
          )
        : LocationSettings(accuracy: LocationAccuracy.high, distanceFilter: distanceFilter);

    yield* Geolocator.getPositionStream(locationSettings: settings).map(_toGeoPosition);
  }

  static Future<void> _ensurePermission() async {
    if (!await Geolocator.isLocationServiceEnabled()) {
      throw const LocationUnavailableException('Location is turned off on this device.');
    }

    var permission = await Geolocator.checkPermission();
    if (permission == LocationPermission.denied) {
      permission = await Geolocator.requestPermission();
    }

    if (permission == LocationPermission.denied) {
      throw const LocationUnavailableException('Location permission was denied.');
    }

    if (permission == LocationPermission.deniedForever) {
      throw const LocationUnavailableException('Location permission is blocked. Allow it in the system settings.');
    }
  }

  /// Android 13 and newer hide the foreground service notification unless the user allows notifications, and the
  /// location plugin does not ask. Asked once; recording works without it, the notification is just not shown.
  static Future<void> _askToShowTheRecordingNotification() async {
    if (defaultTargetPlatform != TargetPlatform.android) {
      return;
    }

    if (await Permission.notification.isDenied) {
      await Permission.notification.request();
    }
  }

  static GeoPosition _toGeoPosition(Position position) => GeoPosition(
        latitude: position.latitude,
        longitude: position.longitude,
        altitude: position.altitude,
        accuracy: position.accuracy,
        timestamp: position.timestamp,
      );
}
