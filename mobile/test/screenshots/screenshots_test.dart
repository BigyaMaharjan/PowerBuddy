// Renders app screens with sample data to PNG files. Not a regression test: run on demand with
//   SHOTS=1 flutter test test/screenshots --update-goldens
import 'dart:io';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:power_buddy/api.dart';
import 'package:power_buddy/main.dart';

class FakeApi extends Api {
  FakeApi(Json user) {
    me.value = user;
  }

  @override
  Future<dynamic> get(String path, [Map<String, String>? query]) async {
    final athlete = query?['athleteId'] != null;
    if (path == '/api/programs/active') {
      return [
        {'id': 'p1', 'name': 'BUILD', 'athleteId': 'a1', 'activeVersionId': 'v1'},
        {'id': 'p2', 'name': 'RESET', 'athleteId': 'a1', 'activeVersionId': 'v2'},
      ];
    }
    if (path.startsWith('/api/program-versions/')) {
      return path.endsWith('v1') ? _version('BUILD', '') : _version('RESET', 'r');
    }
    if (path == '/api/workout-sessions') return _sessions;
    if (path.startsWith('/api/training-days/')) return _day;
    if (path.startsWith('/api/workout-sessions/')) return _sessionDetail;
    if (path == '/api/analytics/weekly-volume') {
      return [
        for (final (i, v) in [8200, 9100, 10400, 9800, 11800, 12600, 11200, 13900].indexed)
          {
            'weekStart': DateTime(2026, 10, 26).add(Duration(days: 7 * i)).toIso8601String().substring(0, 10),
            'sets': 38 + i * 2,
            'volumeKg': athlete ? v * 0.8 : v,
          },
      ];
    }
    if (path == '/api/analytics/personal-records') {
      return [
        {'exerciseName': 'Squat', 'weightKg': 150, 'reps': 3, 'sessionDate': '2026-12-14', 'sessionId': 's'},
        {'exerciseName': 'Deadlift', 'weightKg': 185, 'reps': 2, 'sessionDate': '2026-12-10', 'sessionId': 's'},
        {'exerciseName': 'Bench press', 'weightKg': 102.5, 'reps': 5, 'sessionDate': '2026-12-12', 'sessionId': 's'},
        {'exerciseName': 'Overhead press', 'weightKg': 62.5, 'reps': 6, 'sessionDate': '2026-12-08', 'sessionId': 's'},
      ];
    }
    if (path == '/api/analytics/block-volume') {
      return [
        {'programName': 'BUILD', 'sets': 214, 'volumeKg': 61200},
        {'programName': 'RESET', 'sets': 98, 'volumeKg': 25800},
      ];
    }
    if (path == '/api/analytics/exercise-history') {
      return [
        for (final (i, w) in [125, 130, 132.5, 137.5, 140, 142.5, 145, 150].indexed)
          for (var s = 1; s <= 3; s++)
            {
              'sessionId': 's$i',
              'sessionDate': DateTime(2026, 10, 27).add(Duration(days: 7 * i)).toIso8601String().substring(0, 10),
              'exerciseName': 'Squat',
              'setNumber': s,
              'reps': 5 - (i ~/ 3),
              'weightKg': s == 3 ? w : w - 10,
              'effort': 7 + s * 0.5,
              'effortScale': 'RPE',
              'programName': 'BUILD',
            },
      ];
    }
    if (path == '/api/analytics/estimated-1rm') {
      return [
        for (final (i, e) in [158, 163, 166, 170, 172.5, 175, 177.5, 182.5].indexed)
          {
            'sessionId': 's$i',
            'sessionDate': DateTime(2026, 10, 27).add(Duration(days: 7 * i)).toIso8601String().substring(0, 10),
            'exerciseName': 'Squat',
            'setNumber': 3,
            'weightKg': 140,
            'reps': 5,
            'effort': 8,
            'effortScale': 'RPE',
            'estimatedOneRepMaxKg': e,
          },
      ];
    }
    if (path == '/api/athletes') {
      return [
        for (final (i, n) in ['Lee Lifter', 'Sam Rivera', 'Priya Nair', 'Jordan Okafor', 'Mika Tanaka'].indexed)
          {
            'id': 'a$i',
            'email': '${n.split(' ').first.toLowerCase()}@example.com',
            'displayName': n,
            'createdAt': '2026-11-01T00:00:00Z',
          },
      ];
    }
    if (path == '/api/coach/workout-sessions') {
      return [
        for (final s in _sessions) {...s, 'athleteId': 'a${_sessions.indexOf(s) % 4}'},
      ];
    }
    throw ApiException(404, 'No fake for $path');
  }

  @override
  Future<dynamic> post(String path, {Object? body, Map<String, String>? query}) async => {
    ...(body as Map<String, dynamic>),
    'id': 'set-${body['clientRecordId']}',
    'recordedAt': '2026-12-17T10:00:00Z',
    'updatedAt': '2026-12-17T10:00:00Z',
  };
}

Map<String, dynamic> _version(String sheet, String p) => {
  'id': 'v1',
  'versionNumber': 1,
  'sheetName': sheet,
  'status': 'Active',
  'importedAt': '2026-12-01T00:00:00Z',
  'activatedAt': null,
  'weeks': [
    for (var w = 1; w <= 3; w++)
      {
        'id': 'w$w',
        'weekNumber': w,
        'days': [
          for (final (d, n) in ['Heavy squat', 'Bench volume', 'Deadlift + back'].indexed)
            {
              'id': '${p}w${w}d${d + 1}',
              'dayNumber': d + 1,
              'name': n,
              'scheduledDate': DateTime(
                2026,
                12,
                7,
              ).add(Duration(days: (w - 1) * 7 + d * 2)).toIso8601String().substring(0, 10),
            },
        ],
      },
  ],
};

final _sessions = [
  for (final (id, date, status) in [
    ('w2d2', '2026-12-17', 'InProgress'),
    ('w2d1', '2026-12-14', 'Completed'),
    ('w1d3', '2026-12-11', 'Completed'),
    ('w1d2', '2026-12-09', 'Completed'),
    ('w1d1', '2026-12-07', 'Completed'),
  ])
    {
      'id': 's-$id',
      'athleteId': 'a1',
      'trainingDayId': id,
      'programVersionId': 'v1',
      'sessionDate': date,
      'status': status,
      'startedAt': '${date}T09:00:00Z',
      'completedAt': null,
      'sessionNotes': null,
    },
];

Map<String, dynamic> _set(int n, int min, int? max, num? kg, num? rpe, [String? raw]) => {
  'setNumber': n,
  'targetRepsMin': min,
  'targetRepsMax': max ?? min,
  'targetWeightKg': kg,
  'targetEffort': rpe,
  'effortScale': rpe == null ? null : 'RPE',
  'rawIntensity': raw,
};

final _day = {
  'id': 'w2d2',
  'dayNumber': 2,
  'name': 'Bench volume',
  'scheduledDate': '2026-12-16',
  'notes': 'Pause every first rep on the chest. Leave 2 in the tank on the last set.',
  'exercises': [
    {
      'id': 'x1',
      'name': 'Bench press',
      'variation': 'Competition grip',
      'notes': null,
      'sortOrder': 1,
      'tempo': '3-1-1',
      'rest': '3 min',
      'sets': [_set(1, 5, null, 95, 7), _set(2, 5, null, 97.5, 8), _set(3, 5, null, 97.5, 8)],
    },
    {
      'id': 'x2',
      'name': 'Close-grip bench',
      'variation': null,
      'notes': null,
      'sortOrder': 2,
      'tempo': null,
      'rest': '2 min',
      'sets': [_set(1, 8, null, 80, 7), _set(2, 8, null, 80, 7.5)],
    },
    {
      'id': 'x3',
      'name': 'Dumbbell row',
      'variation': null,
      'notes': 'Strict, no hip drive.',
      'sortOrder': 3,
      'tempo': null,
      'rest': '90 s',
      'sets': [_set(1, 10, 12, null, null, 'moderate'), _set(2, 10, 12, null, null, 'moderate')],
    },
  ],
};

Map<String, dynamic> _logged(int n, int reps, num kg, num rpe) => {
  'id': 'ps$n',
  'clientRecordId': 'c$n-$kg',
  'setNumber': n,
  'actualReps': reps,
  'actualWeightKg': kg,
  'actualEffort': rpe,
  'effortScale': 'RPE',
  'completed': true,
  'notes': null,
  'recordedAt': '2026-12-17T09:10:00Z',
  'updatedAt': '2026-12-17T09:10:00Z',
};

final _sessionDetail = {
  'session': _sessions.first,
  'exercises': [
    {
      'id': 'pe1',
      'prescribedExerciseId': 'x1',
      'exerciseName': 'Bench press',
      'sortOrder': 1,
      'status': 'Pending',
      'notes': null,
      'videoUrl': null,
      'sets': [_logged(1, 5, 95, 7), _logged(2, 5, 97.5, 8)],
    },
    {
      'id': 'pe2',
      'prescribedExerciseId': 'x2',
      'exerciseName': 'Close-grip bench',
      'sortOrder': 2,
      'status': 'Pending',
      'notes': null,
      'videoUrl': null,
      'sets': [],
    },
    {
      'id': 'pe3',
      'prescribedExerciseId': 'x3',
      'exerciseName': 'Dumbbell row',
      'sortOrder': 3,
      'status': 'Pending',
      'notes': null,
      'videoUrl': null,
      'sets': [],
    },
  ],
};

const _athleteUser = {
  'id': 'a1',
  'email': 'lee@example.com',
  'displayName': 'Lee Lifter',
  'roles': ['Athlete'],
};
const _coachUser = {
  'id': 'c1',
  'email': 'casey@example.com',
  'displayName': 'Casey Coach',
  'roles': ['Coach'],
};

Future<void> _loadFonts() async {
  const dir = 'D:/dev/flutter/bin/cache/artifacts/material_fonts';
  Future<ByteData> font(String f) async => ByteData.sublistView(await File('$dir/$f').readAsBytes());
  final roboto = FontLoader('Roboto');
  for (final f in [
    'roboto-regular.ttf',
    'roboto-medium.ttf',
    'roboto-bold.ttf',
    'roboto-black.ttf',
    'roboto-italic.ttf',
  ]) {
    roboto.addFont(font(f));
  }
  await roboto.load();
  Future<ByteData> asset(String f) async => ByteData.sublistView(await File('assets/fonts/$f').readAsBytes());
  final sans = FontLoader('IBMPlexSans');
  for (final f in ['IBMPlexSans-Regular.ttf', 'IBMPlexSans-Medium.ttf', 'IBMPlexSans-SemiBold.ttf']) {
    sans.addFont(asset(f));
  }
  await sans.load();
  final mono = FontLoader('IBMPlexMono');
  for (final f in ['IBMPlexMono-Regular.ttf', 'IBMPlexMono-Medium.ttf']) {
    mono.addFont(asset(f));
  }
  await mono.load();
  await (FontLoader('MaterialIcons')..addFont(font('materialicons-regular.otf'))).load();
}

void main() {
  final on = Platform.environment['SHOTS'] != null;

  Future<void> shot(WidgetTester tester, String name) async {
    await tester.pumpAndSettle();
    await expectLater(find.byType(MaterialApp), matchesGoldenFile('out/$name.png'));
  }

  Future<void> start(WidgetTester tester, Json user, {bool dark = false, Size size = const Size(400, 860)}) async {
    tester.view.physicalSize = size * 2;
    tester.view.devicePixelRatio = 2;
    tester.platformDispatcher.platformBrightnessTestValue = dark ? Brightness.dark : Brightness.light;
    addTearDown(tester.view.reset);
    addTearDown(tester.platformDispatcher.clearPlatformBrightnessTestValue);
    FocusManager.instance.highlightStrategy = FocusHighlightStrategy.alwaysTouch; // as on a phone
    api = FakeApi(user);
    await tester.pumpWidget(const PowerBuddyApp());
  }

  setUpAll(() async {
    if (on) await _loadFonts();
  });

  testWidgets('login', (tester) async {
    await start(tester, _athleteUser);
    api.me.value = null;
    await shot(tester, '01-login');
  }, skip: !on);

  testWidgets('athlete flow', (tester) async {
    await start(tester, _athleteUser);
    await shot(tester, '02-training');

    await tester.tap(find.text('Continue'));
    await shot(tester, '03-day');

    await tester.tap(find.text('Continue workout'));
    await tester.pumpAndSettle();
    await tester.tap(find.byTooltip('Mark set done').first); // ticks set 3: fills target, starts the rest timer
    await tester.pump(const Duration(seconds: 47));
    await shot(tester, '04-workout');
    await tester.pumpWidget(const SizedBox()); // disposes the rest timer
  }, skip: !on);

  testWidgets('athlete progress', (tester) async {
    await start(tester, _athleteUser);
    await tester.tap(find.text('Progress'));
    await shot(tester, '05-progress');
    await tester.ensureVisible(find.text('Squat'));
    await tester.pumpAndSettle();
    await tester.tap(find.text('Squat'));
    await shot(tester, '06-lift');
  }, skip: !on);

  testWidgets('history dark', (tester) async {
    await start(tester, _athleteUser, dark: true);
    await shot(tester, '07-training-dark');
    await tester.tap(find.text('History'));
    await shot(tester, '08-history-dark');
  }, skip: !on);

  testWidgets('coach', (tester) async {
    await start(tester, _coachUser);
    await shot(tester, '09-coach-athletes');
    await tester.tap(find.text('Lee Lifter'));
    await shot(tester, '10-coach-athlete');
  }, skip: !on);

  testWidgets('tablet', (tester) async {
    await start(tester, _athleteUser, size: const Size(1100, 760));
    await tester.tap(find.text('Progress'));
    await shot(tester, '11-tablet');
  }, skip: !on);
}
