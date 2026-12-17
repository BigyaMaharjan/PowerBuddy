import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../logic.dart';
import '../widgets.dart';
import 'session.dart';

// The prescribed day. Starting records a workout against today's date; the server returns today's one if it exists.
class DayScreen extends StatefulWidget {
  const DayScreen({super.key, required this.dayId});
  final String dayId;

  @override
  State<DayScreen> createState() => _DayScreenState();
}

class _DayScreenState extends State<DayScreen> {
  bool _starting = false;

  // An unfinished workout for this day is continued, so a second tap never creates a duplicate.
  Future<void> _start(Json? open) async {
    setState(() => _starting = true);
    try {
      final id =
          open?['id'] as String? ??
          ((await api.post('/api/workout-sessions', body: {'trainingDayId': widget.dayId, 'sessionDate': today()})
                      as Json)['session']
                  as Json)['id']
              as String;
      if (!mounted) return;
      await Navigator.of(context).pushReplacement(MaterialPageRoute(builder: (_) => SessionScreen(sessionId: id)));
    } catch (e) {
      if (mounted) {
        showError(context, e);
        setState(() => _starting = false);
      }
    }
  }

  Future<(Json, List<Json>)> _load() async {
    final r = await Future.wait([api.get('/api/training-days/${widget.dayId}'), api.get('/api/workout-sessions')]);
    final sessions = (r[1] as List).cast<Json>().where((s) => s['trainingDayId'] == widget.dayId).toList();
    return (r[0] as Json, sessions);
  }

  @override
  Widget build(BuildContext context) => Loader<(Json, List<Json>)>(
    load: _load,
    builder: (context, data, reload) {
      final (day, sessions) = data;
      final open = sessions.where((s) => s['status'] != 'Completed').firstOrNull;
      final done = sessions.where((s) => s['status'] == 'Completed').toList();
      final exercises = (day['exercises'] as List).cast<Json>()
        ..sort((a, b) => (a['sortOrder'] as int).compareTo(b['sortOrder'] as int));
      final theme = Theme.of(context);
      return Scaffold(
        body: NestedScrollView(
          headerSliverBuilder: (_, _) => [SliverAppBar.large(title: Text(day['name'] as String))],
          body: RefreshList(
            onRefresh: reload,
            bottomPadding: 120,
            children: [
              Padding(
                padding: const EdgeInsets.symmetric(horizontal: 4),
                child: Text(
                  [
                    'Day ${day['dayNumber']}',
                    if (day['scheduledDate'] != null) fmtDate(day['scheduledDate'] as String),
                    '${exercises.length} exercises',
                  ].join(' · '),
                  style: TextStyle(fontSize: 15, color: theme.colorScheme.onSurfaceVariant),
                ),
              ),
              const SizedBox(height: 16),
              if ((day['notes'] as String?)?.isNotEmpty ?? false)
                Card(
                  child: Padding(
                    padding: const EdgeInsets.all(16),
                    child: Column(
                      crossAxisAlignment: CrossAxisAlignment.start,
                      children: [
                        Text('Coach notes', style: TextStyle(fontSize: 13, color: theme.colorScheme.onSurfaceVariant)),
                        const SizedBox(height: 4),
                        Text(day['notes'] as String, style: theme.textTheme.bodyLarge),
                      ],
                    ),
                  ),
                ),
              if (done.isNotEmpty)
                GroupCard(
                  children: [
                    for (final s in done)
                      ListTile(
                        leading: const Icon(Icons.check_circle_outline, size: 20),
                        title: Text('Completed ${fmtDate(s['sessionDate'] as String)}'),
                        trailing: const Icon(Icons.chevron_right, size: 20),
                        onTap: () => Navigator.of(
                          context,
                        ).push(MaterialPageRoute(builder: (_) => SessionScreen(sessionId: s['id'] as String))),
                      ),
                  ],
                ),
              const SizedBox(height: 8),
              for (final (i, e) in exercises.indexed) ExerciseCard(index: i + 1, exercise: e),
            ],
          ),
        ),
        floatingActionButton: FloatingActionButton.extended(
          onPressed: _starting ? null : () => _start(open),
          icon: _starting
              ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.5))
              : Icon(open != null ? Icons.play_arrow_outlined : Icons.fitness_center_outlined),
          label: Text(
            open != null
                ? 'Continue workout'
                : done.isEmpty
                ? 'Start workout'
                : 'Train again',
          ),
        ),
      );
    },
  );
}

class ExerciseCard extends StatelessWidget {
  const ExerciseCard({super.key, required this.index, required this.exercise});
  final int index;
  final Json exercise;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final muted = theme.colorScheme.onSurfaceVariant;
    final sets = (exercise['sets'] as List).cast<Json>();
    final details = [
      if (exercise['variation'] != null) exercise['variation'],
      if (exercise['tempo'] != null) 'Tempo ${exercise['tempo']}',
      if (exercise['rest'] != null) 'Rest ${exercise['rest']}',
    ];
    return Card(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 16, 16, 12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              crossAxisAlignment: CrossAxisAlignment.baseline,
              textBaseline: TextBaseline.alphabetic,
              children: [
                SizedBox(width: 24, child: Text('$index', style: mono(context, size: 15, color: muted))),
                Expanded(child: Text(exercise['name'] as String, style: theme.textTheme.titleMedium?.copyWith(fontSize: 17))),
              ],
            ),
            if (details.isNotEmpty) ...[
              const SizedBox(height: 4),
              Padding(
                padding: const EdgeInsets.only(left: 24),
                child: Text(details.join(' · '), style: TextStyle(fontSize: 14, color: muted)),
              ),
            ],
            if ((exercise['notes'] as String?)?.isNotEmpty ?? false) ...[
              const SizedBox(height: 4),
              Padding(
                padding: const EdgeInsets.only(left: 24),
                child: Text(exercise['notes'] as String, style: TextStyle(fontSize: 14, color: muted)),
              ),
            ],
            if (sets.isNotEmpty) ...[
              const SizedBox(height: 12),
              const Divider(),
              for (final s in sets)
                SizedBox(
                  height: 40,
                  child: Row(
                    children: [
                      SizedBox(width: 24, child: Text('${s['setNumber']}', style: mono(context, size: 13, color: muted))),
                      Expanded(
                        child: Text.rich(
                          TextSpan(
                            children: [
                              TextSpan(text: repsLabel(s), style: mono(context, size: 15, weight: FontWeight.w500)),
                              if (s['targetWeightKg'] != null)
                                TextSpan(
                                  text: ' × ${fmtNum(s['targetWeightKg'] as num)} kg',
                                  style: mono(context, size: 15, weight: FontWeight.w500),
                                ),
                              if (s['targetWeightKg'] == null && s['targetEffort'] == null && s['rawIntensity'] != null)
                                TextSpan(text: '   ${s['rawIntensity']}', style: TextStyle(fontSize: 14, color: muted)),
                            ],
                          ),
                        ),
                      ),
                      // RPE and plates sit in fixed columns so every set lines up.
                      SizedBox(
                        width: 72,
                        child: s['targetEffort'] == null
                            ? null
                            : Text(
                                '${s['effortScale'] ?? 'RPE'} ${fmtNum(s['targetEffort'] as num)}',
                                style: mono(context, size: 13, color: muted),
                              ),
                      ),
                      SizedBox(
                        width: 80,
                        child: Align(
                          alignment: Alignment.centerRight,
                          child: PlateStrip(s['targetWeightKg'] as num?, showLabel: false),
                        ),
                      ),                    ],
                  ),
                ),
            ],
          ],
        ),
      ),
    );
  }
}