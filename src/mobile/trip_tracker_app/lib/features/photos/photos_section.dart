import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_exception.dart';
import '../../core/api/trip_photo.dart';
import '../../core/photos/photo_limits.dart';
import '../../core/photos/photo_picker.dart';
import '../../core/photos/photo_selection.dart';
import '../../core/photos/picked_photo.dart';
import '../../theme/app_colors.dart';
import 'photo_thumbnail.dart';
import 'photo_viewer.dart';

/// Photos of a marker, or of a whole trip when [markerId] is null (FR-16, FR-18): those on the server, those being
/// uploaded, and, when there is a [picker], buttons to add more from the gallery or the camera.
///
/// Every chosen photo is checked on the phone first (format, 15 MB, and 20 per marker) and uploaded right away; a
/// photo whose upload failed stays here with the reason and a "Retry upload" button. A tap opens a photo full screen.
class PhotosSection extends StatefulWidget {
  const PhotosSection({
    super.key,
    required this.api,
    required this.tripId,
    this.markerId,
    this.picker,
    this.grid = false,
    this.emptyText = 'No photos yet.',
  });

  final ApiClient api;
  final String tripId;
  final String? markerId;

  /// Chooses photos on the phone; without it the photos are only shown.
  final PhotoPicker? picker;

  /// A grid of three columns (the trip gallery) instead of one scrolling row (a marker).
  final bool grid;

  final String emptyText;

  @override
  State<PhotosSection> createState() => _PhotosSectionState();
}

class _PhotosSectionState extends State<PhotosSection> {
  late final PhotoSelection _selection =
      PhotoSelection(api: widget.api, tripId: widget.tripId, markerId: widget.markerId)..addListener(_changed);

  List<TripPhoto> _photos = const [];
  bool _loading = true;
  String? _loadError;
  List<String> _problems = const [];

  bool get _forMarker => widget.markerId != null;

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _selection
      ..removeListener(_changed)
      ..dispose();
    super.dispose();
  }

  void _changed() {
    if (mounted) {
      setState(() {});
    }
  }

  Future<void> _load() async {
    try {
      final photos = await widget.api.getPhotos(widget.tripId, markerId: widget.markerId);
      if (mounted) {
        setState(() {
          _photos = photos;
          _loading = false;
          _loadError = null;
        });
      }
    } on ApiException catch (e) {
      if (mounted) {
        setState(() {
          _loading = false;
          _loadError = e.message;
        });
      }
    }
  }

  int get _room => _selection.room(_photos.length);

  Future<void> _pickFromGallery() async => _addAndUpload(await widget.picker!.pickFromGallery(limit: _room));

  Future<void> _takePhoto() async {
    final file = await widget.picker!.takePhoto();
    await _addAndUpload([?file]);
  }

  Future<void> _addAndUpload(List<PickedPhoto> files) async {
    if (files.isEmpty || !mounted) {
      return;
    }

    setState(() => _problems = _selection.add(files, attached: _photos.length));
    await _upload();
  }

  Future<void> _upload() async {
    final stored = await _selection.upload();
    if (mounted && stored.isNotEmpty) {
      setState(() => _photos = [..._photos, ...stored]);
    }
  }

  Future<void> _open(TripPhoto photo) async {
    if (await showPhotoViewer(context, api: widget.api, photo: photo) && mounted) {
      setState(() => _photos = [for (final p in _photos) if (p.id != photo.id) p]);
    }
  }

  @override
  Widget build(BuildContext context) {
    final text = Theme.of(context).textTheme;
    final pending = _selection.pending;
    final busy = _loading || _selection.isUploading;
    final full = _room <= 0;

    final tiles = [
      for (final photo in _photos)
        (Key(photo.id), (double size) => PhotoThumbnail(api: widget.api, photo: photo, size: size, onTap: () => _open(photo))),
      for (final photo in pending) (ObjectKey(photo), (double size) => _PendingTile(photo: photo, size: size)),
    ];

    return Column(
      crossAxisAlignment: CrossAxisAlignment.stretch,
      mainAxisSize: MainAxisSize.min,
      children: [
        if (_forMarker) ...[
          Row(
            children: [
              Expanded(child: Text('Photos', style: text.titleSmall)),
              Text(
                '${_photos.length + pending.length} / ${PhotoLimits.maxPerMarker}',
                style: text.bodySmall?.copyWith(color: AppColors.textSecondary),
              ),
            ],
          ),
          const SizedBox(height: 8),
        ],
        if (_loading)
          const Padding(padding: EdgeInsets.all(12), child: Center(child: CircularProgressIndicator()))
        else if (_loadError != null)
          Text(_loadError!, style: text.bodySmall?.copyWith(color: AppColors.pinkDeep))
        else if (tiles.isEmpty)
          Text(widget.emptyText, style: text.bodyMedium?.copyWith(color: AppColors.textMuted))
        else if (widget.grid)
          GridView.count(
            crossAxisCount: 3,
            mainAxisSpacing: 8,
            crossAxisSpacing: 8,
            // Without it the grid adds the status bar height above the first row.
            padding: EdgeInsets.zero,
            shrinkWrap: true,
            physics: const NeverScrollableScrollPhysics(),
            children: [
              for (final (key, tile) in tiles)
                LayoutBuilder(key: key, builder: (context, constraints) => tile(constraints.maxWidth)),
            ],
          )
        else
          SizedBox(
            height: 88,
            child: ListView(
              scrollDirection: Axis.horizontal,
              padding: EdgeInsets.zero,
              children: [
                for (final (key, tile) in tiles)
                  Padding(key: key, padding: const EdgeInsets.only(right: 8), child: tile(88)),
              ],
            ),
          ),
        for (final problem in _problems)
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Text(problem, style: text.bodySmall?.copyWith(color: AppColors.pinkDeep)),
          ),
        for (final photo in pending.where((p) => p.error != null))
          Padding(
            padding: const EdgeInsets.only(top: 6),
            child: Text(
              '${photo.file.name}: ${photo.error}',
              style: text.bodySmall?.copyWith(color: AppColors.pinkDeep),
            ),
          ),
        if (widget.picker != null) ...[
          const SizedBox(height: 8),
          PhotoAddButtons(
            onGallery: busy || full ? null : _pickFromGallery,
            onCamera: busy || full ? null : _takePhoto,
          ),
        ],
        if (pending.any((p) => p.error != null))
          TextButton.icon(
            onPressed: _selection.isUploading ? null : _upload,
            icon: const Icon(Icons.refresh),
            label: const Text('Retry upload'),
          ),
      ],
    );
  }
}

/// "Gallery" and "Camera", side by side.
class PhotoAddButtons extends StatelessWidget {
  const PhotoAddButtons({super.key, required this.onGallery, required this.onCamera});

  final VoidCallback? onGallery;
  final VoidCallback? onCamera;

  @override
  Widget build(BuildContext context) {
    return Row(
      children: [
        Expanded(
          child: OutlinedButton.icon(
            onPressed: onGallery,
            icon: const Icon(Icons.photo_library_outlined),
            label: const Text('Gallery'),
          ),
        ),
        const SizedBox(width: 8),
        Expanded(
          child: OutlinedButton.icon(
            onPressed: onCamera,
            icon: const Icon(Icons.photo_camera_outlined),
            label: const Text('Camera'),
          ),
        ),
      ],
    );
  }
}

/// A chosen photo that is not on the server yet: uploading, or failed.
class _PendingTile extends StatelessWidget {
  const _PendingTile({required this.photo, required this.size});

  final PendingPhoto photo;
  final double size;

  @override
  Widget build(BuildContext context) {
    return Tooltip(
      message: photo.error ?? 'Uploading ${photo.file.name}',
      child: ClipRRect(
        borderRadius: BorderRadius.circular(14),
        child: SizedBox.square(
          dimension: size,
          child: ColoredBox(
            color: AppColors.glassDark,
            child: Center(
              child: photo.error != null
                  ? const Icon(Icons.cloud_off_outlined, color: AppColors.pinkDeep)
                  : const SizedBox.square(dimension: 20, child: CircularProgressIndicator(strokeWidth: 2)),
            ),
          ),
        ),
      ),
    );
  }
}
