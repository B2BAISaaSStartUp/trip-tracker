import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/api/trip.dart';
import '../../core/config/app_config.dart';
import '../../core/location/location_service.dart';
import '../../core/photos/image_picker_photo_picker.dart';
import '../../core/photos/photo_picker.dart';
import '../../core/tracking/track_point_buffer.dart';
import '../../core/tracking/track_recorder.dart';
import '../../theme/app_colors.dart';
import '../../theme/glass.dart';
import '../../theme/night_backdrop.dart';
import '../map/map_screen.dart';
import '../trips/trip_details_screen.dart';
import '../trips/trips_screen.dart';

/// The two tabs of the app, Trips and Map, with a floating glass navigation bar.
class HomeShell extends StatefulWidget {
  const HomeShell({
    super.key,
    required this.api,
    required this.buffer,
    required this.location,
    required this.isDemo,
    this.onAccount,
    this.webBaseUrl = AppConfig.defaultWebBaseUrl,
    this.photoPicker,
  });

  /// Chooses photos on the phone; the `image_picker` plugin when null.
  final PhotoPicker? photoPicker;

  final ApiClient api;
  final TrackPointBuffer buffer;
  final LocationService location;
  final bool isDemo;

  /// Address of the web client, for the trip links the app copies.
  final String webBaseUrl;

  /// Opens the account sheet from the Trips tab. No button when null.
  final VoidCallback? onAccount;

  @override
  State<HomeShell> createState() => _HomeShellState();
}

class _HomeShellState extends State<HomeShell> {
  static const _tripsTab = 0;
  static const _mapTab = 1;

  int _tab = _tripsTab;

  late final PhotoPicker _photoPicker = widget.photoPicker ?? ImagePickerPhotoPicker();

  /// The trip new route points are recorded for; chosen on the Trips tab.
  Trip? _activeTrip;

  /// Goes up whenever a trip is changed or deleted on its own screen, which makes the list load again.
  int _tripsRevision = 0;

  /// One recorder per home: it records with this home's API, and switching between demo and the real API (a new
  /// home) stops it. What it buffered stays on the phone.
  late final TrackRecorder _recorder = TrackRecorder(
    api: widget.api,
    location: widget.location,
    buffer: widget.buffer,
  );

  @override
  void dispose() {
    _recorder.dispose();
    super.dispose();
  }

  void _openOnMap(Trip trip) => setState(() {
        _activeTrip = trip;
        _tab = _mapTab;
      });

  /// The list is loaded again, and the map shows the new values of the active trip.
  void _tripChanged(Trip trip) {
    if (!mounted) {
      return;
    }

    setState(() {
      _tripsRevision++;
      if (_activeTrip?.id == trip.id) {
        _activeTrip = trip;
      }
    });
  }

  /// The list is loaded again, and the map lets go of a trip that no longer exists.
  void _tripDeleted(String tripId) {
    if (!mounted) {
      return;
    }

    setState(() {
      _tripsRevision++;
      if (_activeTrip?.id == tripId) {
        _activeTrip = null;
      }
    });
  }

  bool _isRecording(String tripId) => _recorder.status != RecorderStatus.idle && _recorder.tripId == tripId;

  void _openDetails(Trip trip, int index) {
    // The trip as it is now: it may be changed on its screen before "Record on map" is pressed.
    var current = trip;
    Navigator.of(context).push(MaterialPageRoute<void>(
      builder: (routeContext) => TripDetailsScreen(
        trip: current,
        index: index,
        api: widget.api,
        buffer: widget.buffer,
        photoPicker: _photoPicker,
        webBaseUrl: widget.webBaseUrl,
        isRecording: () => _isRecording(trip.id),
        onTripChanged: (changed) {
          current = changed;
          _tripChanged(changed);
        },
        onTripDeleted: _tripDeleted,
        onRecordOnMap: () {
          Navigator.of(routeContext).pop();
          _openOnMap(current);
        },
      ),
    ));
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      extendBody: true,
      body: NightBackdrop(
        child: Stack(
          children: [
            // Both tabs stay alive, so the map keeps its position when the user switches back.
            IndexedStack(
              index: _tab,
              children: [
                TripsScreen(
                  api: widget.api,
                  isDemo: widget.isDemo,
                  onAccount: widget.onAccount,
                  onTripSelected: _openDetails,
                  revision: _tripsRevision,
                ),
                MapScreen(
                  api: widget.api,
                  location: widget.location,
                  buffer: widget.buffer,
                  recorder: _recorder,
                  photoPicker: _photoPicker,
                  activeTrip: _activeTrip,
                  onChooseTrip: () => setState(() => _tab = _tripsTab),
                ),
              ],
            ),
            Positioned(
              left: 0,
              right: 0,
              bottom: 0,
              child: SafeArea(
                top: false,
                child: Padding(
                  padding: const EdgeInsets.only(bottom: 16),
                  child: Center(
                    child: GlassPanel(
                      // Dark glass: the bar also floats over the light map.
                      color: AppColors.glassDark,
                      radius: 40,
                      padding: const EdgeInsets.all(8),
                      child: Row(
                        mainAxisSize: MainAxisSize.min,
                        children: [
                          _NavButton(
                            icon: Icons.luggage_outlined,
                            label: 'Trips',
                            selected: _tab == _tripsTab,
                            onTap: () => setState(() => _tab = _tripsTab),
                          ),
                          const SizedBox(width: 8),
                          _NavButton(
                            icon: Icons.map_outlined,
                            label: 'Map',
                            selected: _tab == _mapTab,
                            onTap: () => setState(() => _tab = _mapTab),
                          ),
                        ],
                      ),
                    ),
                  ),
                ),
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _NavButton extends StatelessWidget {
  const _NavButton({required this.icon, required this.label, required this.selected, required this.onTap});

  final IconData icon;
  final String label;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    return Tooltip(
      message: label,
      child: Semantics(
        selected: selected,
        button: true,
        label: label,
        child: Material(
          color: selected ? AppColors.textPrimary : Colors.transparent,
          shape: const CircleBorder(),
          child: InkWell(
            customBorder: const CircleBorder(),
            onTap: onTap,
            child: SizedBox.square(
              dimension: 56,
              child: Icon(icon, color: selected ? AppColors.background : AppColors.textPrimary),
            ),
          ),
        ),
      ),
    );
  }
}
