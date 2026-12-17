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
      NavigationDestination(icon: Icon(Icons.history_outlined), label: 'History'),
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

// Day name and where it sits ("BUILD · Week 2") for a training day id, from the loaded blocks.
Map<String, ({String day, String where})> dayLabels(List<Block> blocks) => {
  for (final b in blocks)
    for (final w in (b.version['weeks'] as List).cast<Json>())
      for (final d in (w['days'] as List).cast<Json>())
        d['id'] as String: (day: d['name'] as String, where: '${b.name} · Week ${w['weekNumber']}'),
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
                message: 'Your coach has not published a program for you. Pull down to check again',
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

      return RefreshList(
        onRefresh: reload,
        children: [
          if (blocks.length > 1) ...[
            SegmentedButton<int>(
              showSelectedIcon: false,
              segments: [for (var i = 0; i < blocks.length; i++) ButtonSegment(value: i, label: Text(blocks[i].name))],
              selected: {_block.clamp(0, blocks.length - 1)},
              onSelectionChanged: (s) => setState(() => _block = s.first),
            ),
            const SizedBox(height: 24),
          ],
          _BlockProgress(name: block.name, done: done, total: days.length),
          if (next != null) ...[
            const SizedBox(height: 24),
            _NextCard(
              week: next.week['weekNumber'] as int,
              day: next.day,
              inProgress: statusOf(next.day['id'] as String) == 'InProgress',
              onTap: () => _open(DayScreen(dayId: next.day['id'] as String), reload),
            ),
          ],
          for (final w in weeks) ...[
            SectionTitle(
              'Week ${w['weekNumber']}',
              trailing: Text(
                '${(w['days'] as List).where((d) => statusOf(d['id'] as String) == 'Completed').length}'
                '/${(w['days'] as List).length}',
                style: mono(context, size: 13, color: Theme.of(context).colorScheme.onSurfaceVariant),
              ),
            ),
            GroupCard(
              children: [
                for (final d in (w['days'] as List).cast<Json>())
                  _DayRow(
                    day: d,
                    status: statusOf(d['id'] as String),
                    onTap: () => _open(DayScreen(dayId: d['id'] as String), reload),
                  ),
              ],
            ),
          ],
        ],
      );
    },
  );
}

// The block's progress as a figure and one thin bar.
class _BlockProgress extends StatelessWidget {
  const _BlockProgress({required this.name, required this.done, required this.total});
  final String name;
  final int done;
  final int total;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    return Padding(
      padding: const EdgeInsets.symmetric(horizontal: 4),
      child: Column(
        crossAxisAlignment: CrossAxisAlignment.start,
        children: [
          Text('$name block', style: TextStyle(fontSize: 13, color: scheme.onSurfaceVariant)),
          const SizedBox(height: 4),
          Text.rich(
            TextSpan(
              children: [
                TextSpan(text: '$done', style: mono(context, size: 32, weight: FontWeight.w500)),
                TextSpan(text: '  of ', style: TextStyle(fontSize: 15, color: scheme.onSurfaceVariant)),
                TextSpan(text: '$total', style: mono(context, size: 15, color: scheme.onSurfaceVariant)),
                TextSpan(text: ' workouts done', style: TextStyle(fontSize: 15, color: scheme.onSurfaceVariant)),
              ],
            ),
          ),
          const SizedBox(height: 12),
          TweenAnimationBuilder<double>(
            tween: Tween(begin: 0, end: total == 0 ? 0 : done / total),
            duration: const Duration(milliseconds: 500),
            curve: ease,
            builder: (_, v, _) => LinearProgressIndicator(value: v, minHeight: 4, borderRadius: BorderRadius.circular(2)),
          ),
        ],
      ),
    );
  }
}

// The one place on the screen that carries the accent: what to train next.
class _NextCard extends StatelessWidget {
  const _NextCard({required this.week, required this.day, required this.inProgress, required this.onTap});
  final int week;
  final Json day;
  final bool inProgress;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final soft = scheme.onPrimary.withValues(alpha: 0.78);
    return Card(
      color: scheme.primary,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: Padding(
          padding: const EdgeInsets.all(20),
          child: Row(
            children: [
              Expanded(
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      inProgress ? 'In progress · Week $week, day ${day['dayNumber']}' : 'Up next · Week $week, day ${day['dayNumber']}',
                      style: TextStyle(fontSize: 13, color: soft),
                    ),
                    const SizedBox(height: 4),
                    Text(
                      day['name'] as String,
                      style: Theme.of(context).textTheme.titleLarge?.copyWith(fontSize: 22, color: scheme.onPrimary),
                    ),
                    if (day['scheduledDate'] != null) ...[
                      const SizedBox(height: 4),
                      Text(fmtDate(day['scheduledDate'] as String), style: mono(context, size: 13, color: soft)),
                    ],
                  ],
                ),
              ),
              const SizedBox(width: 16),
              FilledButton(
                onPressed: onTap,
                style: FilledButton.styleFrom(backgroundColor: scheme.onPrimary, foregroundColor: scheme.primary),
                child: Text(inProgress ? 'Continue' : 'Open'),
              ),
            ],
          ),
        ),
      ),
    );
  }
}

class _DayRow extends StatelessWidget {
  const _DayRow({required this.day, required this.status, required this.onTap});
  final Json day;
  final String? status;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final done = status == 'Completed';
    return ListTile(
      onTap: onTap,
      minTileHeight: 64,
      leading: SizedBox(
        width: 24,
        child: Center(
          child: done
              ? Icon(Icons.check_circle_outline, size: 20, color: scheme.onSurface)
              : Text('${day['dayNumber']}', style: mono(context, size: 15, color: scheme.onSurfaceVariant)),
        ),
      ),
      title: Text(
        day['name'] as String,
        style: done ? TextStyle(color: scheme.onSurfaceVariant, fontWeight: FontWeight.w500) : null,
      ),
      subtitle: day['scheduledDate'] == null ? null : Text(fmtDate(day['scheduledDate'] as String)),
      trailing: status == 'InProgress'
          ? StatusLabel(status!)
          : Icon(Icons.chevron_right, size: 20, color: scheme.outline),
    );
  }
}

class HistoryTab extends StatelessWidget {
  const HistoryTab({super.key});

  Future<(List<Json>, Map<String, ({String day, String where})>)> _load() async {
    final r = await Future.wait([loadOwnSessions(), loadBlocks()]);
    return (r[0] as List<Json>, dayLabels(r[1] as List<Block>));
  }

  @override
  Widget build(BuildContext context) => Loader<(List<Json>, Map<String, ({String day, String where})>)>(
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
                icon: Icons.history_outlined,
                title: 'No workouts yet',
                message: 'Start a training day and it shows up here',
              ),
            ),
          ],
        );
      }
      final done = sessions.where((s) => s['status'] == 'Completed').length;
      return RefreshList(
        onRefresh: reload,
        children: [
          StatStrip([
            Stat('Completed', '$done'),
            Stat('Started', '${sessions.length}'),
            Stat('Last workout', shortDate(sessions.first['sessionDate'] as String)),
          ]),
          const SectionTitle('All workouts'),
          GroupCard(
            children: [
              for (final s in sessions)
                SessionTile(
                  session: s,
                  title: labels[s['trainingDayId']]?.day,
                  where: labels[s['trainingDayId']]?.where,
                  onChanged: reload,
                ),
            ],
          ),
        ],
      );
    },
  );
}

// One workout as a list row: what was trained, where it sits, when, and its status.
class SessionTile extends StatelessWidget {
  const SessionTile({super.key, required this.session, this.title, this.where, this.onChanged, this.readOnly = false});
  final Json session;
  final String? title;
  final String? where;
  final Future<void> Function()? onChanged;
  final bool readOnly;

  @override
  Widget build(BuildContext context) {
    final date = fmtDate(session['sessionDate'] as String);
    return ListTile(
      minTileHeight: 64,
      title: Text(title ?? date, maxLines: 1, overflow: TextOverflow.ellipsis),
      subtitle: title == null ? null : Text([?where, date].join(' · '), maxLines: 1, overflow: TextOverflow.ellipsis),
      trailing: StatusLabel(session['status'] as String),
      onTap: () async {
        await Navigator.of(context).push(
          MaterialPageRoute(
            builder: (_) => SessionScreen(sessionId: session['id'] as String, readOnly: readOnly),
          ),
        );
        onChanged?.call();
      },
    );
  }
}