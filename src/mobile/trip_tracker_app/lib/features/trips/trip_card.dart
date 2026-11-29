import 'package:material_ui/material_ui.dart';
import 'package:intl/intl.dart';

import '../../core/api/trip.dart';
import '../../theme/app_colors.dart';

/// A bright card for one trip, in the pastel gradient style of the reference.
class TripCard extends StatelessWidget {
  const TripCard({super.key, required this.trip, required this.index, required this.onTap});

  final Trip trip;

  /// Position in the list; alternates the pink and periwinkle cards.
  final int index;
  final VoidCallback onTap;

  static const _ink = Color(0xFF1B1222);
  static final _dayMonth = DateFormat('d MMM');
  static final _dayMonthYear = DateFormat('d MMM yyyy');

  String get _dates {
    final sameYear = trip.startDate.year == trip.endDate.year;
    final start = sameYear ? _dayMonth.format(trip.startDate) : _dayMonthYear.format(trip.startDate);
    return '$start – ${_dayMonthYear.format(trip.endDate)}';
  }

  @override
  Widget build(BuildContext context) {
    final gradient = index.isEven ? AppColors.pinkGradient : AppColors.periwinkleGradient;
    final text = Theme.of(context).textTheme;

    // Clips the decorative circles to the rounded corners; a plain Stack would cut them square.
    return Material(
      color: Colors.transparent,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(28)),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        borderRadius: BorderRadius.circular(28),
        onTap: onTap,
        child: Ink(
          height: 168,
          decoration: BoxDecoration(gradient: gradient, borderRadius: BorderRadius.circular(28)),
          child: Stack(
            children: [
              // Soft shapes in the corner, like the reference cards.
              Positioned(
                right: -40,
                top: -30,
                child: _Blob(size: 150, color: Colors.white.withValues(alpha: 0.28)),
              ),
              Positioned(
                right: 30,
                bottom: -60,
                child: _Blob(size: 120, color: AppColors.pinkDeep.withValues(alpha: 0.35)),
              ),
              Padding(
                padding: const EdgeInsets.all(20),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Row(
                      children: [
                        _AccessChip(level: trip.accessLevel),
                        const Spacer(),
                        const CircleAvatar(
                          radius: 20,
                          backgroundColor: Colors.white,
                          child: Icon(Icons.north_east, color: _ink, size: 20),
                        ),
                      ],
                    ),
                    const Spacer(),
                    Text(
                      trip.title,
                      maxLines: 1,
                      overflow: TextOverflow.ellipsis,
                      style: text.titleLarge?.copyWith(color: _ink, fontSize: 22),
                    ),
                    const SizedBox(height: 4),
                    Text(_dates, style: text.bodyMedium?.copyWith(color: _ink.withValues(alpha: 0.7))),
                  ],
                ),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _AccessChip extends StatelessWidget {
  const _AccessChip({required this.level});

  final TripAccessLevel level;

  IconData get _icon => switch (level) {
        TripAccessLevel.private => Icons.lock_outline,
        TripAccessLevel.byLink => Icons.link,
        TripAccessLevel.public => Icons.public,
      };

  @override
  Widget build(BuildContext context) {
    return Container(
      padding: const EdgeInsets.symmetric(horizontal: 10, vertical: 5),
      decoration: BoxDecoration(
        color: TripCard._ink.withValues(alpha: 0.12),
        borderRadius: BorderRadius.circular(20),
      ),
      child: Row(
        mainAxisSize: MainAxisSize.min,
        children: [
          Icon(_icon, size: 14, color: TripCard._ink),
          const SizedBox(width: 4),
          Text(level.label, style: const TextStyle(color: TripCard._ink, fontSize: 12, fontWeight: FontWeight.w600)),
        ],
      ),
    );
  }
}

class _Blob extends StatelessWidget {
  const _Blob({required this.size, required this.color});

  final double size;
  final Color color;

  @override
  Widget build(BuildContext context) =>
      Container(width: size, height: size, decoration: BoxDecoration(color: color, shape: BoxShape.circle));
}
