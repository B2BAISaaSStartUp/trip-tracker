import 'package:geolocator/geolocator.dart';

import 'location_service.dart';

/// [LocationService] on top of the `geolocator` plugin.
class GeolocatorLocationService implements LocationService {
  @override
  Future<GeoPosition> getCurrentPosition() async {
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

    final position = await Geolocator.getCurrentPosition(
      locationSettings: const LocationSettings(accuracy: LocationAccuracy.high),
    );

    return GeoPosition(
      latitude: position.latitude,
      longitude: position.longitude,
      altitude: position.altitude,
      accuracy: position.accuracy,
      timestamp: position.timestamp,
    );
  }
}
