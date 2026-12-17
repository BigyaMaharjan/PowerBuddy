import 'package:flutter_test/flutter_test.dart';
import 'package:power_buddy/logic.dart';

void main() {
  test('buildSetRows merges prescribed and logged sets, sorted, keeping saved client ids', () {
    final session = {
      'exercises': [
        {
          'id': 'pe2',
          'prescribedExerciseId': 'x2',
          'exerciseName': 'Bench',
          'sortOrder': 2,
          'sets': <Map<String, dynamic>>[],
        },
        {
          'id': 'pe1',
          'prescribedExerciseId': 'x1',
          'exerciseName': 'Squat',
          'sortOrder': 1,
          'sets': [
            {'setNumber': 3, 'clientRecordId': 'c3', 'completed': true},
          ],
        },
      ],
    };
    final day = {
      'exercises': [
        {
          'id': 'x1',
          'sets': [
            {'setNumber': 2},
            {'setNumber': 1},
          ],
        },
        {
          'id': 'x2',
          'sets': [
            {'setNumber': 1},
          ],
        },
      ],
    };
    var n = 0;
    final groups = buildSetRows(session, day, newId: () => 'new${n++}');

    expect(groups.map((g) => g.first.exerciseName), ['Squat', 'Bench']);
    expect(groups[0].map((r) => r.setNumber), [1, 2, 3]);
    expect(groups[0][2].clientRecordId, 'c3'); // logged set keeps its id, so a re-save updates it
    expect(groups[0][2].target, isNull); // not prescribed
    expect(groups[0][0].clientRecordId, startsWith('new'));
    expect(groups[1].single.target, {'setNumber': 1});
  });

  test('buildSetRows without a day shows only logged sets', () {
    final session = {
      'exercises': [
        {
          'id': 'pe',
          'prescribedExerciseId': null,
          'exerciseName': 'Row',
          'sortOrder': 0,
          'sets': [
            {'setNumber': 1, 'clientRecordId': 'c'},
          ],
        },
      ],
    };
    expect(buildSetRows(session, null).single.single.clientRecordId, 'c');
  });

  test('uuidV4 has version 4 and RFC variant', () {
    final id = uuidV4();
    expect(id, matches(RegExp(r'^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$')));
    expect(uuidV4(), isNot(id));
  });

  test('labels', () {
    expect(repsLabel({'targetRepsMin': 8, 'targetRepsMax': 12}), '8–12');
    expect(repsLabel({'targetRepsMin': 5, 'targetRepsMax': 5}), '5');
    expect(repsLabel({}), '–');
    expect(targetLabel({'targetRepsMin': 5, 'targetWeightKg': 102.5, 'targetEffort': 8}), '5 × 102.5 kg @ RPE 8');
    expect(fmtNum(100.0), '100');
    expect(fmtVolume(12500), '12.5 t');
    expect(fmtDate('2026-12-17'), 'Thu, 17 Dec');
  });

  test('platesPerSide loads a 20 kg bar exactly or not at all', () {
    expect(platesPerSide(97.5), [25, 10, 2.5, 1.25]);
    expect(platesPerSide(140), [25, 25, 10]);
    expect(platesPerSide(20), isEmpty);
    expect(platesPerSide(100.5), [25, 15, 0.25]);
    expect(platesPerSide(100.3), isNull);
    expect(platesPerSide(15), isNull);
    expect(platesPerSide(null), isNull);
  });
}