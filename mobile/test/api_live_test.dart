// Runs only against a live API: PB_API=http://127.0.0.1:5099 PB_COACH=email:password flutter test test/api_live_test.dart
import 'dart:io';

import 'package:flutter_secure_storage/flutter_secure_storage.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:power_buddy/api.dart';
import 'package:power_buddy/logic.dart';

void main() {
  final base = Platform.environment['PB_API'];
  final coach = Platform.environment['PB_COACH']?.split(':');

  test('coach and athlete flows: cookie session, csrf, roles, reads', () async {
    FlutterSecureStorage.setMockInitialValues({});
    final api = Api();

    await api.login(base!, coach![0], coach[1]);
    expect(api.hasRole('Coach'), isTrue);

    final email = 'athlete-${uuidV4().substring(0, 8)}@check.local';
    final created = await api.post(
      '/api/athletes',
      body: {'displayName': 'Alex Athlete', 'email': email, 'password': 'AthleteCheck-123'},
    ) as Json;
    expect(created['email'], email);
    expect((await api.get('/api/athletes') as List).any((a) => a['email'] == email), isTrue);
    expect(await api.get('/api/analytics/weekly-volume', {'athleteId': created['id'] as String}), isEmpty);
    expect(await api.get('/api/coach/workout-sessions'), isA<List>());

    await api.logout();
    expect(api.me.value, isNull);
    await expectLater(api.get('/api/me'), throwsA(isA<ApiException>().having((e) => e.status, 'status', 401)));

    await api.login(base, email, 'AthleteCheck-123');
    expect(api.hasRole('Athlete'), isTrue);
    expect(await api.get('/api/programs/active'), isEmpty);
    expect(await api.get('/api/workout-sessions'), isEmpty);
    expect(await api.get('/api/analytics/personal-records'), isEmpty);
    await expectLater(api.get('/api/athletes'), throwsA(isA<ApiException>().having((e) => e.status, 'status', 403)));

    // A restart restores the session from storage.
    final again = Api();
    await again.restore();
    expect(again.me.value?['email'], email);

    await expectLater(api.login(base, email, 'wrong-password-123'), throwsA(isA<ApiException>()));
  }, skip: base == null || coach == null ? 'set PB_API and PB_COACH' : false);

  // PB_LIFTER: an athlete whose program is already imported.
  final lifter = Platform.environment['PB_LIFTER']?.split(':');
  test('athlete logs a workout the way the session screen does', () async {
    FlutterSecureStorage.setMockInitialValues({});
    final api = Api();
    await api.login(base!, lifter![0], lifter[1]);

    final programs = (await api.get('/api/programs/active') as List).cast<Json>();
    final version = await api.get('/api/program-versions/${programs.first['activeVersionId']}') as Json;
    final dayId = (((version['weeks'] as List).first as Json)['days'] as List).first['id'] as String;
    final day = await api.get('/api/training-days/$dayId') as Json;

    final detail =
        await api.post('/api/workout-sessions', body: {'trainingDayId': dayId, 'sessionDate': today()}) as Json;
    final id = (detail['session'] as Json)['id'] as String;
    await api.put(
      '/api/workout-sessions/$id',
      body: {'startedAt': DateTime.now().toUtc().toIso8601String(), 'sessionNotes': null},
    );

    final rows = buildSetRows(detail, day).expand((g) => g).toList();
    expect(rows, isNotEmpty);
    expect(rows.first.target, isNotNull);
    final first = rows.first;
    Future<Json> save(int reps) async => await api.post(
      '/api/performed-sets',
      body: {
        'clientRecordId': first.clientRecordId,
        'performedExerciseId': first.performedExerciseId,
        'setNumber': first.setNumber,
        'actualReps': reps,
        'actualWeightKg': 100.0,
        'actualEffort': 8.0,
        'effortScale': 'RPE',
        'completed': true,
        'notes': null,
        'recordedAt': null,
      },
    ) as Json;
    final saved = await save(5);
    expect((await save(6))['id'], saved['id']); // same clientRecordId updates, never duplicates

    await api.put('/api/workout-sessions/$id', body: {'startedAt': null, 'sessionNotes': 'felt good'});
    final done = await api.post('/api/workout-sessions/$id/complete') as Json;
    expect((done['session'] as Json)['status'], 'Completed');
    expect((done['session'] as Json)['sessionNotes'], 'felt good');

    final records = (await api.get('/api/analytics/personal-records') as List).cast<Json>();
    expect(records.single['weightKg'], 100);
    expect(await api.get('/api/analytics/weekly-volume'), isNotEmpty);
    final e1rm = await api.get('/api/analytics/estimated-1rm', {'exercise': first.exerciseName}) as List;
    expect(e1rm, isNotEmpty);
  }, skip: base == null || lifter == null ? 'set PB_API and PB_LIFTER' : false);
}
