import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_exception.dart';
import '../../core/api/trip.dart';
import '../../theme/app_colors.dart';
import '../../theme/app_layout.dart';
import '../../theme/glass.dart';
import 'trip_card.dart';
import 'trip_form_sheet.dart';

/// The signed-in user's trips. Tapping a trip opens its details.
class TripsScreen extends StatefulWidget {
  const TripsScreen({
    super.key,
    required this.api,
    required this.onTripSelected,
    this.isDemo = false,
    this.onAccount,
    this.revision = 0,
  });

  final ApiClient api;

  /// Called with the tapped trip and its position in the list.
  final void Function(Trip trip, int index) onTripSelected;

  /// Shows a "Demo data" badge when the trips come from the built-in fake API.
  final bool isDemo;

  /// Opens the account sheet (sign out, switch between demo data and the real API). No button when null.
  final VoidCallback? onAccount;

  /// A new number makes the list load again: a trip was changed or deleted elsewhere.
  final int revision;

  @override
  State<TripsScreen> createState() => _TripsScreenState();
}

class _TripsScreenState extends State<TripsScreen> {
  late Future<List<Trip>> _trips;

  @override
  void initState() {
    super.initState();
    _trips = widget.api.getMyTrips();
  }

  @override
  void didUpdateWidget(TripsScreen oldWidget) {
    super.didUpdateWidget(oldWidget);
    if (oldWidget.revision != widget.revision) {
      _reload();
    }
  }

  Future<void> _reload() {
    final next = widget.api.getMyTrips();
    // A block body: an arrow would return the Future from the setState callback, which Flutter forbids.
    setState(() {
      _trips = next;
    });
    return next.then((_) {}, onError: (_) {});
  }

  /// Opens the form of a new trip; once the API has stored it, the list is loaded again.
  Future<void> _createTrip() => showTripForm(
        context,
        onSave: (draft) async {
          await widget.api.createTrip(draft);
          if (mounted) {
            // Not awaited: the form closes at once, and the list shows its own progress.
            _reload();
          }
        },
      );

  @override
  Widget build(BuildContext context) {
    return SafeArea(
      bottom: false,
      child: FutureBuilder<List<Trip>>(
        future: _trips,
        builder: (context, snapshot) {
          final Widget body;
          if (snapshot.connectionState != ConnectionState.done) {
            body = const Padding(
              padding: EdgeInsets.only(top: 80),
              child: Center(child: CircularProgressIndicator()),
            );
          } else if (snapshot.hasError) {
            final error = snapshot.error;
            body = _Message(
              icon: Icons.cloud_off_outlined,
              title: 'Could not load trips',
              text: error is ApiException
                  ? error.message
                  : 'Something went wrong.',
              action: FilledButton(
                onPressed: _reload,
                child: const Text('Retry'),
              ),
            );
          } else if (snapshot.requireData.isEmpty) {
            body = const _Message(
              icon: Icons.luggage_outlined,
              title: 'No trips yet',
              text: 'Trips you create will appear here.',
            );
          } else {
            body = _TripList(
              trips: snapshot.requireData,
              onTripSelected: widget.onTripSelected,
            );
          }

          return RefreshIndicator(
            onRefresh: _reload,
            child: ListView(
              padding: const EdgeInsets.fromLTRB(
                20,
                16,
                20,
                AppLayout.navBarSpace + 16,
              ),
              children: [
                _Header(
                  isDemo: widget.isDemo,
                  onRefresh: _reload,
                  onNewTrip: _createTrip,
                  onAccount: widget.onAccount,
                ),
                const SizedBox(height: 24),
                body,
              ],
            ),
          );
        },
      ),
    );
  }
}

class _Header extends StatelessWidget {
  const _Header({required this.isDemo, required this.onRefresh, required this.onNewTrip, this.onAccount});

  final bool isDemo;
  final VoidCallback onRefresh;
  final VoidCallback onNewTrip;
  final VoidCallback? onAccount;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    return Row(
      children: [
        Expanded(
          child: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(
                'Welcome back',
                style: text.bodyMedium?.copyWith(
                  color: AppColors.textSecondary,
                ),
              ),
              const SizedBox(height: 2),
              Text('My trips', style: text.headlineMedium),
              if (isDemo) ...[
                const SizedBox(height: 8),
                Container(
                  padding: const EdgeInsets.symmetric(
                    horizontal: 10,
                    vertical: 4,
                  ),
                  decoration: BoxDecoration(
                    color: AppColors.butter,
                    borderRadius: BorderRadius.circular(20),
                  ),
                  child: const Text(
                    'Demo data',
                    style: TextStyle(
                      color: AppColors.background,
                      fontSize: 12,
                      fontWeight: FontWeight.w600,
                    ),
                  ),
                ),
              ],
            ],
          ),
        ),
        if (onAccount != null) ...[
          GlassIconButton(
            icon: Icons.person_outline,
            tooltip: 'Account',
            onPressed: onAccount,
          ),
          const SizedBox(width: 8),
        ],
        GlassIconButton(
          icon: Icons.refresh,
          tooltip: 'Refresh',
          onPressed: onRefresh,
        ),
        const SizedBox(width: 8),
        GlassIconButton(
          icon: Icons.add,
          tooltip: 'New trip',
          onPressed: onNewTrip,
        ),
      ],
    );
  }
}

class _TripList extends StatelessWidget {
  const _TripList({required this.trips, required this.onTripSelected});

  final List<Trip> trips;
  final void Function(Trip trip, int index) onTripSelected;

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final public = trips
        .where((t) => t.accessLevel == TripAccessLevel.public)
        .length;

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      children: [
        GlassPanel(
          child: Row(
            children: [
              Text(
                '${trips.length}',
                style: text.displaySmall?.copyWith(color: AppColors.pink),
              ),
              const SizedBox(width: 12),
              Expanded(
                child: Text(
                  '${trips.length == 1 ? 'trip' : 'trips'} in total\n$public shared publicly',
                  style: text.bodyMedium?.copyWith(
                    color: AppColors.textSecondary,
                  ),
                ),
              ),
            ],
          ),
        ),
        const SizedBox(height: 16),
        for (final (index, trip) in trips.indexed) ...[
          TripCard(
            trip: trip,
            index: index,
            onTap: () => onTripSelected(trip, index),
          ),
          const SizedBox(height: 12),
        ],
      ],
    );
  }
}

class _Message extends StatelessWidget {
  const _Message({
    required this.icon,
    required this.title,
    required this.text,
    this.action,
  });

  final IconData icon;
  final String title;
  final String text;
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context).textTheme;
    return GlassPanel(
      padding: const EdgeInsets.all(24),
      child: Column(
        children: [
          Icon(icon, size: 40, color: AppColors.lilac),
          const SizedBox(height: 12),
          Text(title, style: theme.titleMedium),
          const SizedBox(height: 4),
          Text(
            text,
            textAlign: TextAlign.center,
            style: theme.bodyMedium?.copyWith(color: AppColors.textSecondary),
          ),
          if (action != null) ...[const SizedBox(height: 16), action!],
        ],
      ),
    );
  }
}
