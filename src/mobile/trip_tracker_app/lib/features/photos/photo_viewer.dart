import 'dart:typed_data';

import 'package:material_ui/material_ui.dart';

import '../../core/api/api_client.dart';
import '../../core/api/api_exception.dart';
import '../../core/api/trip_photo.dart';
import '../../theme/app_colors.dart';
import 'photo_thumbnail.dart';

/// Shows a photo full screen, with zoom. Returns true when the user deleted it there.
Future<bool> showPhotoViewer(BuildContext context, {required ApiClient api, required TripPhoto photo}) async {
  final deleted = await Navigator.of(context).push<bool>(
    MaterialPageRoute(fullscreenDialog: true, builder: (_) => PhotoViewerScreen(api: api, photo: photo)),
  );
  return deleted ?? false;
}

/// One photo full screen. "Delete" asks first; the photo is then removed from the trip and its marker.
class PhotoViewerScreen extends StatefulWidget {
  const PhotoViewerScreen({super.key, required this.api, required this.photo});

  final ApiClient api;
  final TripPhoto photo;

  @override
  State<PhotoViewerScreen> createState() => _PhotoViewerScreenState();
}

class _PhotoViewerScreenState extends State<PhotoViewerScreen> {
  late final Future<Uint8List> _image = loadPhotoImage(widget.api, widget.photo, thumbnail: false);
  bool _deleting = false;

  Future<void> _delete() async {
    final confirmed = await showDialog<bool>(
      context: context,
      builder: (dialogContext) => AlertDialog(
        title: const Text('Delete photo?'),
        content: Text('"${widget.photo.fileName}" will be removed from the trip. This cannot be undone.'),
        actions: [
          TextButton(onPressed: () => Navigator.of(dialogContext).pop(false), child: const Text('Cancel')),
          FilledButton(onPressed: () => Navigator.of(dialogContext).pop(true), child: const Text('Delete')),
        ],
      ),
    );
    if (confirmed != true || !mounted) {
      return;
    }

    setState(() => _deleting = true);
    try {
      await widget.api.deletePhoto(widget.photo.tripId, widget.photo.id);
      forgetPhotoImage(widget.photo);
      if (mounted) {
        Navigator.of(context).pop(true);
      }
    } on ApiException catch (e) {
      if (mounted) {
        setState(() => _deleting = false);
        ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(e.message)));
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    return Scaffold(
      backgroundColor: Colors.black,
      appBar: AppBar(
        backgroundColor: Colors.black,
        foregroundColor: Colors.white,
        title: Text(widget.photo.fileName, overflow: TextOverflow.ellipsis),
        actions: [
          IconButton(
            tooltip: 'Delete photo',
            onPressed: _deleting ? null : _delete,
            icon: const Icon(Icons.delete_outline),
          ),
        ],
      ),
      body: FutureBuilder<Uint8List>(
        future: _image,
        builder: (context, snapshot) {
          final bytes = snapshot.data;
          if (bytes != null && bytes.isNotEmpty) {
            return InteractiveViewer(maxScale: 5, child: Center(child: Image.memory(bytes)));
          }

          if (snapshot.hasError || (bytes != null && bytes.isEmpty)) {
            return const Center(
              child: Text('The photo could not be loaded.', style: TextStyle(color: AppColors.textSecondary)),
            );
          }

          return const Center(child: CircularProgressIndicator());
        },
      ),
    );
  }
}
