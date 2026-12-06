import 'package:material_ui/material_ui.dart';

import '../../core/api/api_exception.dart';
import '../../core/api/trip_marker.dart';
import '../../core/photos/photo_limits.dart';
import '../../core/photos/photo_picker.dart';
import '../../core/photos/picked_photo.dart';
import '../../theme/app_colors.dart';
import '../../theme/glass.dart';
import '../auth/auth_layout.dart';
import '../common/marker_style.dart';
import '../photos/photos_section.dart';

/// Saves what the form collected. Throws [ApiException] to keep the form open with the server's message.
typedef MarkerSaver = Future<void> Function(MarkerDraft draft);

/// Asks the user for a day; null means "no change". Replaceable in tests.
typedef DatePicker = Future<DateTime?> Function(BuildContext context, DateTime? current);

/// Opens the marker form over the map. Closes itself once [onSave] succeeds and returns the photos chosen for the
/// new marker (empty when none, when the form was cancelled, or when a marker is being changed). With a
/// [photoPicker], a new marker can get photos right in the form; they are checked here and uploaded by the caller.
Future<List<PickedPhoto>> showMarkerForm(
  BuildContext context, {
  required double latitude,
  required double longitude,
  required MarkerSaver onSave,
  TripMarker? marker,
  PhotoPicker? photoPicker,
}) async {
  final photos = await showModalBottomSheet<List<PickedPhoto>>(
    context: context,
    isScrollControlled: true,
    backgroundColor: Colors.transparent,
    builder: (_) => MarkerFormSheet(
      latitude: latitude,
      longitude: longitude,
      onSave: onSave,
      marker: marker,
      photoPicker: photoPicker,
    ),
  );
  return photos ?? const [];
}

/// Form of a marker: title (required), category (one of five), description and visit date (both optional).
/// New when [marker] is null, otherwise the marker is being changed and its values are shown.
class MarkerFormSheet extends StatefulWidget {
  const MarkerFormSheet({
    super.key,
    required this.latitude,
    required this.longitude,
    required this.onSave,
    this.marker,
    this.pickDate,
    this.photoPicker,
  });

  final double latitude;
  final double longitude;
  final TripMarker? marker;
  final MarkerSaver onSave;

  /// Lets a new marker get photos in the form. No photo section without it, and never when changing a marker:
  /// the photos of an existing marker are managed in its details.
  final PhotoPicker? photoPicker;

  /// Opens the date picker by default.
  final DatePicker? pickDate;

  @override
  State<MarkerFormSheet> createState() => _MarkerFormSheetState();
}

class _MarkerFormSheetState extends State<MarkerFormSheet> {
  /// The five categories in the order they are offered.
  static const _categories = [
    MarkerCategory.lodging,
    MarkerCategory.food,
    MarkerCategory.landmark,
    MarkerCategory.nature,
    MarkerCategory.other,
  ];

  final _form = GlobalKey<FormState>();
  late final TextEditingController _title;
  late final TextEditingController _description;
  late MarkerCategory _category;
  DateTime? _visitDate;

  bool _busy = false;
  String? _error;

  /// Photos chosen for the new marker; uploaded after it is saved.
  final List<PickedPhoto> _photos = [];
  List<String> _photoProblems = const [];

  bool get _offersPhotos => widget.photoPicker != null && !_editing;

  void _addPhotos(List<PickedPhoto> files) {
    final problems = <String>[];
    for (final file in files) {
      final problem = PhotoLimits.problemWith(file.name, file.sizeBytes);
      if (problem != null) {
        problems.add(problem);
      } else if (_photos.length >= PhotoLimits.maxPerMarker) {
        problems.add('${file.name}: a marker can have at most ${PhotoLimits.maxPerMarker} photos');
      } else {
        _photos.add(file);
      }
    }
    setState(() => _photoProblems = problems);
  }

  Future<void> _pickPhotos() async =>
      _addPhotos(await widget.photoPicker!.pickFromGallery(limit: PhotoLimits.maxPerMarker - _photos.length));

  Future<void> _takePhoto() async {
    final file = await widget.photoPicker!.takePhoto();
    if (file != null) {
      _addPhotos([file]);
    }
  }

  bool get _editing => widget.marker != null;

  @override
  void initState() {
    super.initState();
    final marker = widget.marker;
    _title = TextEditingController(text: marker?.title);
    _description = TextEditingController(text: marker?.description);
    _category = marker?.category ?? MarkerCategory.other;
    _visitDate = marker?.visitDate;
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

    return text.length > MarkerDraft.titleMaxLength
        ? 'Title must be at most ${MarkerDraft.titleMaxLength} characters'
        : null;
  }

  String? _validateDescription(String? value) =>
      (value?.trim().length ?? 0) > MarkerDraft.descriptionMaxLength
          ? 'Description must be at most ${MarkerDraft.descriptionMaxLength} characters'
          : null;

  Future<void> _chooseDate() async {
    final picked = await (widget.pickDate ?? _showDatePicker)(context, _visitDate);
    if (picked != null && mounted) {
      setState(() => _visitDate = DateTime(picked.year, picked.month, picked.day));
    }
  }

  static Future<DateTime?> _showDatePicker(BuildContext context, DateTime? current) => showDatePicker(
        context: context,
        initialDate: current ?? DateTime.now(),
        firstDate: DateTime(2000),
        lastDate: DateTime(2100),
      );

  Future<void> _save() async {
    if (_busy || !_form.currentState!.validate()) {
      return;
    }

    final description = _description.text.trim();
    final draft = MarkerDraft(
      title: _title.text.trim(),
      description: description.isEmpty ? null : description,
      category: _category,
      latitude: widget.latitude,
      longitude: widget.longitude,
      visitDate: _visitDate,
    );

    setState(() {
      _busy = true;
      _error = null;
    });

    try {
      await widget.onSave(draft);
      if (mounted) {
        Navigator.of(context).pop(List<PickedPhoto>.of(_photos));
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

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;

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
                  Text(_editing ? 'Edit marker' : 'New marker', style: text.titleLarge),
                  const SizedBox(height: 4),
                  Text(
                    '${widget.latitude.toStringAsFixed(5)}, ${widget.longitude.toStringAsFixed(5)}',
                    style: text.bodySmall?.copyWith(color: AppColors.textSecondary),
                  ),
                  const SizedBox(height: 16),
                  if (_error != null) ...[
                    AuthErrorBanner(message: _error!),
                    const SizedBox(height: 16),
                  ],
                  TextFormField(
                    key: const ValueKey('marker-title'),
                    controller: _title,
                    decoration: authInputDecoration('Title'),
                    textCapitalization: TextCapitalization.sentences,
                    textInputAction: TextInputAction.next,
                    validator: _validateTitle,
                  ),
                  const SizedBox(height: 16),
                  Text('Category', style: text.labelLarge),
                  const SizedBox(height: 8),
                  Wrap(
                    spacing: 8,
                    runSpacing: 8,
                    children: [
                      for (final category in _categories)
                        ChoiceChip(
                          key: ValueKey('category-${category.name}'),
                          avatar: Icon(category.icon, size: 18, color: category.color),
                          label: Text(category.label),
                          selected: _category == category,
                          onSelected: (_) => setState(() => _category = category),
                        ),
                    ],
                  ),
                  const SizedBox(height: 16),
                  TextFormField(
                    key: const ValueKey('marker-description'),
                    controller: _description,
                    decoration: authInputDecoration('Description (optional)'),
                    textCapitalization: TextCapitalization.sentences,
                    minLines: 2,
                    maxLines: 4,
                    validator: _validateDescription,
                  ),
                  const SizedBox(height: 16),
                  Row(
                    children: [
                      Expanded(
                        child: OutlinedButton.icon(
                          key: const ValueKey('marker-date'),
                          onPressed: _busy ? null : _chooseDate,
                          icon: const Icon(Icons.event_outlined),
                          label: Text(
                            _visitDate == null ? 'Visit date (optional)' : MarkerDraft.formatDate(_visitDate!),
                          ),
                        ),
                      ),
                      if (_visitDate != null)
                        IconButton(
                          tooltip: 'Clear the date',
                          onPressed: _busy ? null : () => setState(() => _visitDate = null),
                          icon: const Icon(Icons.close),
                        ),
                    ],
                  ),
                  if (_offersPhotos) ...[
                    const SizedBox(height: 16),
                    Row(
                      children: [
                        Expanded(child: Text('Photos (optional)', style: text.labelLarge)),
                        Text(
                          '${_photos.length} / ${PhotoLimits.maxPerMarker}',
                          style: text.bodySmall?.copyWith(color: AppColors.textSecondary),
                        ),
                      ],
                    ),
                    const SizedBox(height: 8),
                    if (_photos.isNotEmpty)
                      Wrap(
                        spacing: 8,
                        runSpacing: 8,
                        children: [
                          for (final photo in _photos)
                            InputChip(
                              avatar: const Icon(Icons.image_outlined, size: 18),
                              label: Text(photo.name, overflow: TextOverflow.ellipsis),
                              onDeleted: _busy ? null : () => setState(() => _photos.remove(photo)),
                            ),
                        ],
                      ),
                    for (final problem in _photoProblems)
                      Padding(
                        padding: const EdgeInsets.only(top: 6),
                        child: Text(problem, style: text.bodySmall?.copyWith(color: AppColors.pinkDeep)),
                      ),
                    const SizedBox(height: 8),
                    PhotoAddButtons(
                      onGallery: _busy || _photos.length >= PhotoLimits.maxPerMarker ? null : _pickPhotos,
                      onCamera: _busy || _photos.length >= PhotoLimits.maxPerMarker ? null : _takePhoto,
                    ),
                  ],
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
