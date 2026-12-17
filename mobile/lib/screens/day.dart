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
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  Chip(avatar: const Icon(Icons.view_day_outlined, size: 18), label: Text('Day ${day['dayNumber']}')),
                  if (day['scheduledDate'] != null)
                    Chip(
                      avatar: const Icon(Icons.event_outlined, size: 18),
                      label: Text(fmtDate(day['scheduledDate'] as String)),
                    ),
                  Chip(
                    avatar: const Icon(Icons.fitness_center_rounded, size: 18),
                    label: Text('${exercises.length} exercises'),
                  ),
                ],
              ),
              if ((day['notes'] as String?)?.isNotEmpty ?? false)
                Card(
                  color: theme.colorScheme.tertiaryContainer,
                  child: ListTile(
                    leading: const Icon(Icons.sticky_note_2_outlined),
                    title: const Text('Coach notes'),
                    subtitle: Text(day['notes'] as String),
                  ),
                ),
              for (final s in done)
                Card(
                  color: theme.colorScheme.primaryContainer,
                  clipBehavior: Clip.antiAlias,
                  child: ListTile(
                    leading: const Icon(Icons.check_circle_rounded),
                    title: Text('Completed ${fmtDate(s['sessionDate'] as String)}'),
                    trailing: const Icon(Icons.chevron_right_rounded),
                    onTap: () =>
                        Navigator.of(context)
                            .push(MaterialPageRoute(builder: (_) => SessionScreen(sessionId: s['id'] as String))),
                  ),
                ),
              for (final (i, e) in exercises.indexed) ExerciseCard(index: i + 1, exercise: e),
            ],
          ),
        ),
        floatingActionButton: FloatingActionButton.extended(
          onPressed: _starting ? null : () => _start(open),
          icon: _starting
              ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.5))
              : Icon(open != null ? Icons.play_arrow_rounded : Icons.bolt_rounded),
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
    final sets = (exercise['sets'] as List).cast<Json>();
    final details = [
      if (exercise['variation'] != null) exercise['variation'],
      if (exercise['tempo'] != null) 'Tempo ${exercise['tempo']}',
      if (exercise['rest'] != null) 'Rest ${exercise['rest']}',
    ];
    return Card(
      child: Padding(
        padding: const EdgeInsets.all(16),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                CircleAvatar(radius: 14, child: Text('$index', style: const TextStyle(fontSize: 13))),
                const SizedBox(width: 12),
                Expanded(
                  child: Text(
                    exercise['name'] as String,
                    style: theme.textTheme.titleMedium?.copyWith(fontWeight: FontWeight.w700),
                  ),
                ),
              ],
            ),
            if (details.isNotEmpty) ...[
              const SizedBox(height: 6),
              Text(details.join(' · '), style: TextStyle(color: theme.colorScheme.onSurfaceVariant)),
            ],
            if ((exercise['notes'] as String?)?.isNotEmpty ?? false) ...[
              const SizedBox(height: 6),
              Text(
                exercise['notes'] as String,
                style: theme.textTheme.bodySmall?.copyWith(fontStyle: FontStyle.italic),
              ),
            ],
            if (sets.isNotEmpty) ...[
              const SizedBox(height: 12),
              Wrap(
                spacing: 8,
                runSpacing: 8,
                children: [
                  for (final s in sets)
                    Container(
                      padding: const EdgeInsets.symmetric(horizontal: 12, vertical: 8),
                      decoration: BoxDecoration(
                        color: theme.colorScheme.surfaceContainerHighest,
                        borderRadius: BorderRadius.circular(12),
                      ),
                      child: Text.rich(
                        TextSpan(
                          children: [
                            TextSpan(
                              text: 'S${s['setNumber']}  ',
                              style: TextStyle(color: theme.colorScheme.primary, fontWeight: FontWeight.w700),
                            ),
                            TextSpan(text: targetLabel(s)),
                          ],
                        ),
                      ),
                    ),
                ],
              ),
            ],
          ],
        ),
      ),
    );
  }
}
