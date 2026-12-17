import 'dart:math';

import 'api.dart';

const _months = ['Jan', 'Feb', 'Mar', 'Apr', 'May', 'Jun', 'Jul', 'Aug', 'Sep', 'Oct', 'Nov', 'Dec'];
const _days = ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'];

// "2026-12-17" -> "Thu, 17 Dec". Dates from the API are calendar dates, so no time zone is applied.
String fmtDate(String? iso) {
  if (iso == null) return '';
  final d = DateTime.tryParse(iso);
  if (d == null) return iso;
  return '${_days[d.weekday - 1]}, ${d.day} ${_months[d.month - 1]}';
}

String shortDate(String iso) {
  final d = DateTime.parse(iso);
  return '${d.day} ${_months[d.month - 1]}';
}

// Today as the API's DateOnly, in the phone's local time zone.
String today() {
  final n = DateTime.now();
  return '${n.year}-${_two(n.month)}-${_two(n.day)}';
}

String _two(int v) => v.toString().padLeft(2, '0');

// 100.0 -> "100", 102.5 -> "102.5".
String fmtNum(num? v) {
  if (v == null) return '–';
  return v == v.roundToDouble() ? v.toInt().toString() : v.toStringAsFixed(1);
}

String fmtVolume(num kg) => kg >= 10000 ? '${(kg / 1000).toStringAsFixed(1)} t' : '${fmtNum(kg)} kg';

// "8", or "8–12" when the target is a range.
String repsLabel(Json set) {
  final min = set['targetRepsMin'] as int?, max = set['targetRepsMax'] as int?;
  if (min == null && max == null) return '–';
  if (min == null || max == null || min == max) return '${min ?? max}';
  return '$min–$max';
}

// "8 × 100 kg @ RPE 8"
String targetLabel(Json set) {
  final parts = [repsLabel(set)];
  if (set['targetWeightKg'] != null) parts.add('× ${fmtNum(set['targetWeightKg'])} kg');
  if (set['targetEffort'] != null) parts.add('@ ${set['effortScale'] ?? 'RPE'} ${fmtNum(set['targetEffort'])}');
  final raw = set['rawIntensity'] as String?;
  if (set['targetWeightKg'] == null && set['targetEffort'] == null && raw != null && raw.isNotEmpty) parts.add(raw);
  return parts.join(' ');
}

final _random = Random.secure();

// Random version 4 UUID. Used as clientRecordId so a retried save updates the same set (spec 4.6).
String uuidV4() {
  final b = List<int>.generate(16, (_) => _random.nextInt(256));
  b[6] = (b[6] & 0x0f) | 0x40;
  b[8] = (b[8] & 0x3f) | 0x80;
  final h = b.map((x) => x.toRadixString(16).padLeft(2, '0')).join();
  return '${h.substring(0, 8)}-${h.substring(8, 12)}-${h.substring(12, 16)}-${h.substring(16, 20)}-${h.substring(20)}';
}

class SetRow {
  SetRow({
    required this.performedExerciseId,
    required this.exerciseName,
    required this.setNumber,
    required this.target,
    required this.saved,
    required this.clientRecordId,
  });

  final String performedExerciseId;
  final String exerciseName;
  final int setNumber;
  // What the coach prescribed, or null when the day has no such set.
  final Json? target;
  // The logged set, or null until saved.
  Json? saved;
  final String clientRecordId;
}

// One row per set: every prescribed set, plus any logged set the prescription does not cover. Grouped by exercise.
List<List<SetRow>> buildSetRows(Json session, Json? day, {String Function() newId = uuidV4}) {
  final exercises = [...(session['exercises'] as List).cast<Json>()]
    ..sort((a, b) => (a['sortOrder'] as int).compareTo(b['sortOrder'] as int));
  final prescribed = (day?['exercises'] as List? ?? const []).cast<Json>();

  return exercises.map((exercise) {
    final targets =
        (prescribed.where((e) => e['id'] == exercise['prescribedExerciseId']).firstOrNull?['sets'] as List? ?? const [])
            .cast<Json>();
    final logged = (exercise['sets'] as List).cast<Json>();
    final numbers = {...targets.map((t) => t['setNumber'] as int), ...logged.map((s) => s['setNumber'] as int)}.toList()
      ..sort();
    return numbers.map((n) {
      final saved = logged.where((s) => s['setNumber'] == n).firstOrNull;
      return SetRow(
        performedExerciseId: exercise['id'] as String,
        exerciseName: exercise['exerciseName'] as String,
        setNumber: n,
        target: targets.where((t) => t['setNumber'] == n).firstOrNull,
        saved: saved,
        clientRecordId: saved?['clientRecordId'] as String? ?? newId(),
      );
    }).toList();
  }).toList();
}

// Competition plates, heaviest first.
const plateSizes = [25.0, 20.0, 15.0, 10.0, 5.0, 2.5, 1.25, 0.5, 0.25];

// Plates for one side of a 20 kg bar, heaviest first. Null when the weight cannot be loaded exactly.
List<double>? platesPerSide(num? kg, {num bar = 20}) {
  if (kg == null || kg < bar) return null;
  // Work in grams so 1.25 and 0.25 add up exactly.
  var left = ((kg - bar) * 1000 / 2).round();
  final plates = <double>[];
  for (final p in plateSizes) {
    final g = (p * 1000).round();
    while (left >= g) {
      plates.add(p);
      left -= g;
    }
  }
  return left == 0 ? plates : null;
}