import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../logic.dart';
import '../main.dart';
import '../widgets.dart';
import 'day.dart';
import 'progress.dart';
import 'session.dart';

class AthleteHome extends StatelessWidget {
  const AthleteHome({super.key});

  @override
  Widget build(BuildContext context) => const AdaptiveNav(
    titles: ['Training', 'History', 'Progress'],
    actions: [AccountButton(), SizedBox(width: 8)],
    destinations: [
      NavigationDestination(
        icon: Icon(Icons.calendar_today_outlined),
        selectedIcon: Icon(Icons.calendar_today),
        label: 'Training',
      ),
      NavigationDestination(icon: Icon(Icons.history_rounded), label: 'History'),
      NavigationDestination(icon: Icon(Icons.insights_outlined), selectedIcon: Icon(Icons.insights), label: 'Progress'),
    ],
    pages: [ProgramTab(), HistoryTab(), ProgressView()],
  );
}

// One training block (BUILD, RESET): the program name and its active version with weeks and days.
typedef Block = ({String name, Json version});

Future<List<Block>> loadBlocks() async {
  final programs = (await api.get('/api/programs/active') as List).cast<Json>();
  return Future.wait(
    programs
        .where((p) => p['activeVersionId'] != null)
        .map(
          (p) async => (
            name: p['name'] as String,
            version: await api.get('/api/program-versions/${p['activeVersionId']}') as Json,
          ),
        ),
  );
}

Future<List<Json>> loadOwnSessions() async {
  final list = (await api.get('/api/workout-sessions') as List).cast<Json>();
  return list..sort((a, b) => (b['sessionDate'] as String).compareTo(a['sessionDate'] as String));
}

// "BUILD · Week 2 · Heavy squat" for a training day id, from the loaded blocks.
Map<String, String> dayLabels(List<Block> blocks) => {
  for (final b in blocks)
    for (final w in (b.version['weeks'] as List).cast<Json>())
      for (final d in (w['days'] as List).cast<Json>())
        d['id'] as String: '${b.name} · Week ${w['weekNumber']} · ${d['name']}',
};

class ProgramTab extends StatefulWidget {
  const ProgramTab({super.key});

  @override
  State<ProgramTab> createState() => _ProgramTabState();
}

class _ProgramTabState extends State<ProgramTab> {
  int _block = 0;

  Future<(List<Block>, List<Json>)> _load() async {
    final r = await Future.wait([loadBlocks(), loadOwnSessions()]);
    return (r[0] as List<Block>, r[1] as List<Json>);
  }

  Future<void> _open(Widget page, Future<void> Function() reload) async {
    await Navigator.of(context).push(MaterialPageRoute(builder: (_) => page));
    reload();
  }

  @override
  Widget build(BuildContext context) => Loader<(List<Block>, List<Json>)>(
    load: _load,
    builder: (context, data, reload) {
      final (blocks, sessions) = data;
      if (blocks.isEmpty) {
        return RefreshList(
          onRefresh: reload,
          children: const [
            SizedBox(
              height: 480,
              child: MessageView(
                icon: Icons.assignment_outlined,
                title: 'No program yet',
                message: 'Your coach has not published a training program for you. Pull down to check again.',
              ),
            ),
          ],
        );
      }
      final block = blocks[_block.clamp(0, blocks.length - 1)];
      final weeks = (block.version['weeks'] as List).cast<Json>();
      final byDay = <String, List<Json>>{};
      for (final s in sessions) {
        byDay.putIfAbsent(s['trainingDayId'] as String, () => []).add(s);
      }
      String? statusOf(String dayId) {
        final list = byDay[dayId];
        if (list == null) return null;
        return list.any((s) => s['status'] == 'Completed') ? 'Completed' : list.first['status'] as String;
      }

      final days = [
        for (final w in weeks)
          for (final d in (w['days'] as List).cast<Json>()) (week: w, day: d),
      ];
      final done = days.where((x) => statusOf(x.day['id'] as String) == 'Completed').length;
      final next = days.where((x) => statusOf(x.day['id'] as String) != 'Completed').firstOrNull;
      final firstName = ((api.me.value?['displayName'] as String?) ?? '').split(' ').first;

      return RefreshList(
        onRefresh: reload,
        children: [
          Text(
            'Hi $firstName',
            style: Theme.of(context).textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w800),
          ),
          const SizedBox(height: 4),
          Text('Here is your plan.', style: TextStyle(color: Theme.of(context).colorScheme.onSurfaceVariant)),
          const SizedBox(height: 16),
          if (blocks.length > 1) ...[
            SegmentedButton<int>(
              segments: [for (var i = 0; i < blocks.length; i++) ButtonSegment(value: i, label: Text(blocks[i].name))],
              selected: {_block.clamp(0, blocks.length - 1)},
              onSelectionChanged: (s) => setState(() => _block = s.first),
            ),
            const SizedBox(height: 16),
          ],
          _ProgressCard(done: done, total: days.length),
          if (next != null) ...[
            const SectionTitle('Up next'),
            _NextCard(
              week: next.week['weekNumber'] as int,
              day: next.day,
              inProgress: statusOf(next.day['id'] as String) == 'InProgress',
              onTap: () => _open(DayScreen(dayId: next.day['id'] as String), reload),
            ),
          ],
          for (final w in weeks) ...[
            SectionTitle('Week ${w['weekNumber']}'),
            for (final d in (w['days'] as List).cast<Json>())
              _DayTile(
                day: d,
                status: statusOf(d['id'] as String),
                onTap: () => _open(DayScreen(dayId: d['id'] as String), reload),
              ),
          ],
        ],
      );
    },
  );
}

class _ProgressCard extends StatelessWidget {
  const _ProgressCard({required this.done, required this.total});
  final int done;
  final int total;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final value = total == 0 ? 0.0 : done / total;
    return Card(
      color: scheme.primary,
      child: Padding(
        padding: const EdgeInsets.all(20),
        child: Row(
          children: [
            SizedBox(
              width: 72,
              height: 72,
              child: TweenAnimationBuilder<double>(
                tween: Tween(begin: 0, end: value),
                duration: const Duration(milliseconds: 900),
                curve: Curves.easeOutCubic,
                builder: (_, v, _) => Stack(
                  fit: StackFit.expand,
                  children: [
                    CircularProgressIndicator(
                      value: v,
                      strokeWidth: 8,
                      strokeCap: StrokeCap.round,
                      color: scheme.onPrimary,
                      backgroundColor: scheme.onPrimary.withValues(alpha: 0.2),
                    ),
                    Center(
                      child: Text(
                        '${(v * 100).round()}%',
                        style: TextStyle(color: scheme.onPrimary, fontWeight: FontWeight.w800, fontSize: 16),
                      ),
                    ),
                  ],
                ),
              ),
            ),
            const SizedBox(width: 20),
            Expanded(
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  Text('Block progress', style: TextStyle(color: scheme.onPrimary.withValues(alpha: 0.85))),
                  const SizedBox(height: 4),
                  Text(
                    '$done of $total workouts',
                    style: Theme.of(context).textTheme.titleLarge
                        ?.copyWith(color: scheme.onPrimary, fontWeight: FontWeight.w800),
                  ),
                ],
              ),
            ),
          ],
        ),
      ),
    );
  }
}

class _NextCard extends StatelessWidget {
  const _NextCard({required this.week, required this.day, required this.inProgress, required this.onTap});
  final int week;
  final Json day;
  final bool inProgress;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Card(
      color: scheme.secondaryContainer,
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(18),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text('Week $week · Day ${day['dayNumber']}', style: TextStyle(color: scheme.onSecondaryContainer)),
                    const SizedBox(height: 4),
                    Text(
                      day['name'] as String,
                      style: Theme.of(context).textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w800),
                    ),
                    if (day['scheduledDate'] != null) Text(fmtDate(day['scheduledDate'] as String)),
                  ],
                ),
              ),
              FilledButton.icon(
                onPressed: onTap,
                icon: Icon(inProgress ? Icons.play_arrow_rounded : Icons.bolt_rounded),
                label: Text(inProgress ? 'Continue' : 'Open'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _DayTile extends StatelessWidget {
  const _DayTile({required this.day, required this.status, required this.onTap});
  final Json day;
  final String? status;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final done = status == 'Completed';
    return Card(
      clipBehavior: Clip.antiAlias,
      child: ListTile(
        onTap: onTap,
        contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 4),
        leading: CircleAvatar(
          backgroundColor: done ? scheme.primary : scheme.surfaceContainerHighest,
          foregroundColor: done ? scheme.onPrimary : scheme.onSurfaceVariant,
          child: done ? const Icon(Icons.check_rounded) : Text('${day['dayNumber']}'),
        ),
        title: Text(day['name'] as String, style: const TextStyle(fontWeight: FontWeight.w600)),
        subtitle: day['scheduledDate'] == null ? null : Text(fmtDate(day['scheduledDate'] as String)),
        trailing: status == null || done ? const Icon(Icons.chevron_right_rounded) : StatusPill(status!),
      ),
    );
  }
}

class HistoryTab extends StatelessWidget {
  const HistoryTab({super.key});

  Future<(List<Json>, Map<String, String>)> _load() async {
    final r = await Future.wait([loadOwnSessions(), loadBlocks()]);
    return (r[0] as List<Json>, dayLabels(r[1] as List<Block>));
  }

  @override
  Widget build(BuildContext context) => Loader<(List<Json>, Map<String, String>)>(
    load: _load,
    builder: (context, data, reload) {
      final (sessions, labels) = data;
      if (sessions.isEmpty) {
        return RefreshList(
          onRefresh: reload,
          children: const [
            SizedBox(
              height: 480,
              child: MessageView(
                icon: Icons.history_rounded,
                title: 'No workouts yet',
                message: 'Start a training day and it will show up here.',
              ),
            ),
          ],
        );
      }
      final done = sessions.where((s) => s['status'] == 'Completed').length;
      return RefreshList(
        onRefresh: reload,
        children: [
          StatRow([
            StatTile(label: 'Completed', value: '$done', icon: Icons.emoji_events_outlined),
            StatTile(label: 'Logged', value: '${sessions.length}', icon: Icons.event_note_outlined),
          ]),
          const SizedBox(height: 8),
          for (final s in sessions) SessionTile(session: s, title: labels[s['trainingDayId']], onChanged: reload),
        ],
      );
    },
  );
}

class SessionTile extends StatelessWidget {
  const SessionTile({super.key, required this.session, this.title, this.onChanged, this.readOnly = false});
  final Json session;
  final String? title;
  final Future<void> Function()? onChanged;
  final bool readOnly;

  @override
  Widget build(BuildContext context) => Card(
    clipBehavior: Clip.antiAlias,
    child: ListTile(
      contentPadding: const EdgeInsets.symmetric(horizontal: 16, vertical: 4),
      leading: const CircleAvatar(child: Icon(Icons.fitness_center_rounded, size: 20)),
      title: Text(
        title ?? fmtDate(session['sessionDate'] as String),
        maxLines: 2,
        overflow: TextOverflow.ellipsis,
        style: const TextStyle(fontWeight: FontWeight.w600),
      ),
      subtitle: title == null ? null : Text(fmtDate(session['sessionDate'] as String)),
      trailing: StatusPill(session['status'] as String),
      onTap: () async {
        await Navigator.of(context).push(
          MaterialPageRoute(
            builder: (_) => SessionScreen(sessionId: session['id'] as String, readOnly: readOnly),
          ),
        );
        onChanged?.call();
      },
    ),
  );
}
