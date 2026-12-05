import 'package:intl/intl.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/api/api_exception.dart';
import '../../core/api/trip.dart';
import '../../theme/glass.dart';
import '../auth/auth_layout.dart';
import '../map/marker_form_sheet.dart' show DatePicker;

/// Saves what the form collected. Throws [ApiException] to keep the form open with the server's message.
typedef TripSaver = Future<void> Function(TripDraft draft);

/// Opens the trip form. Closes itself once [onSave] succeeds.
Future<void> showTripForm(BuildContext context, {required TripSaver onSave, Trip? trip}) {
  return showModalBottomSheet<void>(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (_) => TripFormSheet(onSave: onSave, trip: trip),
  );
}

/// The one form of a trip: title (required), start and end dates (required, the end not before the start) and
/// description (optional). New when [trip] is null, otherwise the trip is being changed and its values are shown.
class TripFormSheet extends StatefulWidget {
  const TripFormSheet({super.key, required this.onSave, this.trip, this.pickDate});

  final Trip? trip;
  final TripSaver onSave;

  /// Opens the date picker by default.
  final DatePicker? pickDate;

  @override
  State<TripFormSheet> createState() => _TripFormSheetState();
}

class _TripFormSheetState extends State<TripFormSheet> {
  static final _shownDate = DateFormat('d MMM yyyy');
  static final _firstDay = DateTime(1900);
  static final _lastDay = DateTime(2100, 12, 31);

  final _form = GlobalKey<FormState>();
  late final TextEditingController _title;
  late final TextEditingController _description;
  DateTime? _startDate;
  DateTime? _endDate;
  String? _dateError;

  bool _busy = false;
  String? _error;

  bool get _editing => widget.trip != null;

  @override
  void initState() {
    super.initState();
    final trip = widget.trip;
    _title = TextEditingController(text: trip?.title);
    _description = TextEditingController(text: trip?.description);
    _startDate = trip?.startDate;
    _endDate = trip?.endDate;
  }

  @override
  void dispose() {
    _title.dispose();
    _description.dispose();
    super.dispose();
  }

  String? _validateTitle(String? value) {
    final text = value?.trim() ?? '';
    if (text.isEmpty) {
      return 'Title is required';
    }

    return text.length > TripDraft.titleMaxLength
        ? 'Title must be at most ${TripDraft.titleMaxLength} characters'
        : null;
  }

  String? _validateDescription(String? value) => (value?.trim().length ?? 0) > TripDraft.descriptionMaxLength
      ? 'Description must be at most ${TripDraft.descriptionMaxLength} characters'
      : null;

  /// The server's rules for the dates: both are needed, and a trip cannot end before it starts.
  String? _checkDates() {
    final start = _startDate;
    final end = _endDate;
    if (start == null || end == null) {
      return 'Choose the start and end dates';
    }

    return end.isBefore(start) ? 'End date must not be before the start date' : null;
  }

  Future<void> _chooseDate({required bool start}) async {
    final current = start ? _startDate : _endDate ?? _startDate;
    final picked = await (widget.pickDate ?? _showDatePicker)(context, current);
    if (picked == null || !mounted) {
      return;
    }

    final day = DateTime(picked.year, picked.month, picked.day);
    setState(() {
      if (start) {
        _startDate = day;
      } else {
        _endDate = day;
      }

      // A complaint that is on screen is checked again, so it goes away once the dates are right.
      if (_dateError != null) {
        _dateError = _checkDates();
      }
    });
  }

  static Future<DateTime?> _showDatePicker(BuildContext context, DateTime? current) {
    // The picker refuses to start outside its range, and a trip saved elsewhere may have any date.
    var initial = current ?? DateTime.now();
    if (initial.isBefore(_firstDay)) {
      initial = _firstDay;
    } else if (initial.isAfter(_lastDay)) {
      initial = _lastDay;
    }

    return showDatePicker(context: context, initialDate: initial, firstDate: _firstDay, lastDate: _lastDay);
  }

  Future<void> _save() async {
    if (_busy) {
      return;
    }

    // Both checks run, so that every problem is shown at once.
    final fieldsValid = _form.currentState!.validate();
    final dateError = _checkDates();
    setState(() => _dateError = dateError);
    if (!fieldsValid || dateError != null) {
      return;
    }

    final description = _description.text.trim();
    final draft = TripDraft(
      title: _title.text.trim(),
      description: description.isEmpty ? null : description,
      startDate: _startDate!,
      endDate: _endDate!,
    );

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      await widget.onSave(draft);
      if (mounted) {
        Navigator.of(context).pop();
      }
    } on ApiException catch (error) {
      if (mounted) {
        setState(() => _error = error.message);
      }
    } on Exception {
      if (mounted) {
        setState(() => _error = 'Something went wrong. Try again.');
      }
    } finally {
      if (mounted) {
        setState(() => _busy = false);
      }
    }
  }

  Widget _dateButton({required bool start}) {
    final date = start ? _startDate : _endDate;
    final name = start ? 'Start' : 'End';

    return OutlinedButton.icon(
      key: ValueKey(start ? 'trip-start' : 'trip-end'),
      onPressed: _busy ? null : () => _chooseDate(start: start),
      icon: const Icon(Icons.event_outlined),
      label: Text(date == null ? '$name date' : '$name: ${_shownDate.format(date)}'),
    );
  }

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final text = theme.textTheme;

    return SafeArea(
      child: Padding(
        // Keeps the form above the keyboard.
        padding: EdgeInsets.fromLTRB(16, 16, 16, 16 + MediaQuery.viewInsetsOf(context).bottom),
        child: GlassPanel(
          padding: const EdgeInsets.all(20),
          child: SingleChildScrollView(
            child: Form(
              key: _form,
              child: Column(
                mainAxisSize: MainAxisSize.min,
                crossAxisAlignment: CrossAxisAlignment.stretch,
                children: [
                  Text(_editing ? 'Edit trip' : 'New trip', style: text.titleLarge),
                  const SizedBox(height: 16),
                  if (_error != null) ...[
                    AuthErrorBanner(message: _error!),
                    const SizedBox(height: 16),
                  ],
                  TextFormField(
                    key: const ValueKey('trip-title'),
                    controller: _title,
                    decoration: authInputDecoration('Title'),
                    textCapitalization: TextCapitalization.sentences,
                    textInputAction: TextInputAction.next,
                    validator: _validateTitle,
                  ),
                  const SizedBox(height: 16),
                  // One under the other: side by side they do not fit a 360 dp wide phone.
                  _dateButton(start: true),
                  const SizedBox(height: 8),
                  _dateButton(start: false),
                  if (_dateError != null) ...[
                    const SizedBox(height: 8),
                    Text(_dateError!, style: text.bodySmall?.copyWith(color: theme.colorScheme.error)),
                  ],
                  const SizedBox(height: 16),
                  TextFormField(
                    key: const ValueKey('trip-description'),
                    controller: _description,
                    decoration: authInputDecoration('Description (optional)'),
                    textCapitalization: TextCapitalization.sentences,
                    minLines: 2,
                    maxLines: 4,
                    validator: _validateDescription,
                  ),
                  const SizedBox(height: 24),
                  AuthSubmitButton(label: 'Save', busy: _busy, onPressed: _save),
                  const SizedBox(height: 8),
                  TextButton(
                    onPressed: _busy ? null : () => Navigator.of(context).pop(),
                    child: const Text('Cancel'),
                  ),
                ],
              ),
            ),
          ),
        ),
      ),
    );
  }
}
