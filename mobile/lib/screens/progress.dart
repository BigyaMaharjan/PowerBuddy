import 'dart:math';

import 'package:fl_chart/fl_chart.dart';
import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../logic.dart';
import '../widgets.dart';

// Analytics for the signed-in athlete, or for [athleteId] when a coach is looking.
class ProgressView extends StatelessWidget {
  const ProgressView({super.key, this.athleteId});
  final String? athleteId;

  Map<String, String>? get _query => athleteId == null ? null : {'athleteId': athleteId!};

  Future<(List<Json>, List<Json>, List<Json>)> _load() async {
    final r = await Future.wait([
      api.get('/api/analytics/weekly-volume', _query),
      api.get('/api/analytics/personal-records', _query),
      api.get('/api/analytics/block-volume', _query),
    ]);
    return ((r[0] as List).cast<Json>(), (r[1] as List).cast<Json>(), (r[2] as List).cast<Json>());
  }

  @override
  Widget build(BuildContext context) => Loader<(List<Json>, List<Json>, List<Json>)>(
    load: _load,
    builder: (context, data, reload) {
      final (weeks, records, blocks) = data;
      if (weeks.isEmpty && records.isEmpty) {
        return RefreshList(
          onRefresh: reload,
          children: const [
            SizedBox(
              height: 480,
              child: MessageView(
                icon: Icons.insights_outlined,
                title: 'No numbers yet',
                message: 'Completed sets with weight and reps show up here.',
              ),
            ),
          ],
        );
      }
      weeks.sort((a, b) => (a['weekStart'] as String).compareTo(b['weekStart'] as String));
      records.sort((a, b) => (b['weightKg'] as num).compareTo(a['weightKg'] as num));
      final volume = weeks.fold<num>(0, (s, w) => s + (w['volumeKg'] as num));
      final sets = weeks.fold<int>(0, (s, w) => s + (w['sets'] as int));

      return RefreshList(
        onRefresh: reload,
        children: [
          StatRow([
            StatTile(label: 'Total volume', value: fmtVolume(volume), icon: Icons.stacked_bar_chart_rounded),
            StatTile(label: 'Sets done', value: '$sets', icon: Icons.repeat_rounded),
            StatTile(label: 'Lifts tracked', value: '${records.length}', icon: Icons.emoji_events_outlined),
          ]),
          if (weeks.isNotEmpty) ...[
            const SectionTitle('Weekly volume'),
            Card(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(8, 20, 16, 8),
                child: SizedBox(
                  height: 220,
                  child: _WeeklyChart(weeks.length > 12 ? weeks.sublist(weeks.length - 12) : weeks),
                ),
              ),
            ),
          ],
          if (blocks.length > 1) ...[
            const SectionTitle('By block'),
            Wrap(
              spacing: 8,
              runSpacing: 8,
              children: [
                for (final b in blocks)
                  Chip(label: Text('${b['programName']} · ${fmtVolume(b['volumeKg'] as num)} · ${b['sets']} sets')),
              ],
            ),
          ],
          if (records.isNotEmpty) ...[
            const SectionTitle('Personal records'),
            for (final r in records)
              Card(
                clipBehavior: Clip.antiAlias,
                child: ListTile(
                  leading: CircleAvatar(
                    backgroundColor: Theme.of(context).colorScheme.tertiaryContainer,
                    child: const Icon(Icons.emoji_events_rounded),
                  ),
                  title: Text(r['exerciseName'] as String, style: const TextStyle(fontWeight: FontWeight.w600)),
                  subtitle: Text(fmtDate(r['sessionDate'] as String)),
                  trailing: Row(
                    mainAxisSize: MainAxisSize.min,
                    children: [
                      Text(
                        '${fmtNum(r['weightKg'] as num)} kg × ${r['reps']}',
                        style: const TextStyle(fontWeight: FontWeight.w700),
                      ),
                      const Icon(Icons.chevron_right_rounded),
                    ],
                  ),
                  onTap: () => Navigator.of(context).push(
                    MaterialPageRoute(
                      builder: (_) => ExerciseScreen(exercise: r['exerciseName'] as String, athleteId: athleteId),
                    ),
                  ),
                ),
              ),
          ],
        ],
      );
    },
  );
}

class _WeeklyChart extends StatelessWidget {
  const _WeeklyChart(this.weeks);
  final List<Json> weeks;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final maxY = weeks.map((w) => (w['volumeKg'] as num).toDouble()).fold<double>(0, max);
    return BarChart(
      BarChartData(
        maxY: maxY == 0 ? 1 : maxY * 1.15,
        gridData: FlGridData(
          drawVerticalLine: false,
          getDrawingHorizontalLine: (_) => FlLine(color: scheme.outlineVariant.withValues(alpha: 0.5), strokeWidth: 1),
        ),
        borderData: FlBorderData(show: false),
        barTouchData: BarTouchData(
          touchTooltipData: BarTouchTooltipData(
            getTooltipColor: (_) => scheme.inverseSurface,
            getTooltipItem: (group, _, rod, _) => BarTooltipItem(
              'Week of ${shortDate(weeks[group.x]['weekStart'] as String)}\n${fmtVolume(rod.toY)} · ${weeks[group.x]['sets']} sets',
              TextStyle(color: scheme.onInverseSurface, fontWeight: FontWeight.w600),
            ),
          ),
        ),
        titlesData: FlTitlesData(
          topTitles: const AxisTitles(),
          rightTitles: const AxisTitles(),
          leftTitles: AxisTitles(
            sideTitles: SideTitles(
              showTitles: true,
              reservedSize: 44,
              // The top edge is padded headroom, not a round value, so it gets no label.
              getTitlesWidget: (v, meta) => v == meta.max
                  ? const SizedBox.shrink()
                  : SideTitleWidget(
                      meta: meta,
                      child: Text(
                        v >= 1000 ? '${(v / 1000).toStringAsFixed(v % 1000 == 0 ? 0 : 1)}t' : fmtNum(v),
                        style: Theme.of(context).textTheme.labelSmall,
                      ),
                    ),
            ),
          ),
          bottomTitles: AxisTitles(
            sideTitles: SideTitles(
              showTitles: true,
              reservedSize: 28,
              // On narrow screens label every other week, counting back from the latest.
              getTitlesWidget: (v, meta) =>
                  MediaQuery.sizeOf(context).width < 600 && weeks.length > 6 && (weeks.length - 1 - v.toInt()).isOdd
                  ? const SizedBox.shrink()
                  : SideTitleWidget(
                      meta: meta,
                      child: Text(
                        shortDate(weeks[v.toInt()]['weekStart'] as String),
                        style: Theme.of(context).textTheme.labelSmall,
                      ),
                    ),
            ),
          ),
        ),
        barGroups: [
          for (var i = 0; i < weeks.length; i++)
            BarChartGroupData(
              x: i,
              barRods: [
                BarChartRodData(
                  toY: (weeks[i]['volumeKg'] as num).toDouble(),
                  width: weeks.length > 8 ? 12 : 20,
                  borderRadius: const BorderRadius.vertical(top: Radius.circular(6)),
                  gradient: LinearGradient(
                    begin: Alignment.bottomCenter,
                    end: Alignment.topCenter,
                    colors: [scheme.primary, scheme.tertiary],
                  ),
                ),
              ],
            ),
        ],
      ),
      duration: const Duration(milliseconds: 600),
    );
  }
}

// One lift over time: top set per session and the estimated one-rep max where RPE was logged.
class ExerciseScreen extends StatelessWidget {
  const ExerciseScreen({super.key, required this.exercise, this.athleteId});
  final String exercise;
  final String? athleteId;

  Future<(List<Json>, List<Json>)> _load() async {
    final q = {'exercise': exercise, 'athleteId': ?athleteId};
    final r = await Future.wait([
      api.get('/api/analytics/exercise-history', q),
      api.get('/api/analytics/estimated-1rm', q),
    ]);
    return ((r[0] as List).cast<Json>(), (r[1] as List).cast<Json>());
  }

  @override
  Widget build(BuildContext context) => Scaffold(
    appBar: AppBar(title: Text(exercise)),
    body: Loader<(List<Json>, List<Json>)>(
      load: _load,
      builder: (context, data, reload) {
        final (history, estimates) = data;
        // Best value per session date, oldest first.
        Map<String, double> best(Iterable<Json> rows, String key) {
          final out = <String, double>{};
          for (final r in rows) {
            final v = (r[key] as num?)?.toDouble();
            if (v == null) continue;
            final d = r['sessionDate'] as String;
            out[d] = max(out[d] ?? 0, v);
          }
          return Map.fromEntries(out.entries.toList()..sort((a, b) => a.key.compareTo(b.key)));
        }

        final top = best(history, 'weightKg');
        final e1rm = best(estimates, 'estimatedOneRepMaxKg');
        final dates = {...top.keys, ...e1rm.keys}.toList()..sort();
        final bySession = <String, List<Json>>{};
        for (final h in history) {
          bySession.putIfAbsent(h['sessionDate'] as String, () => []).add(h);
        }
        final sessionDates = bySession.keys.toList()..sort((a, b) => b.compareTo(a));

        return RefreshList(
          onRefresh: reload,
          children: [
            StatRow([
              StatTile(
                label: 'Best weight',
                value: top.isEmpty ? '–' : '${fmtNum(top.values.reduce(max))} kg',
                icon: Icons.fitness_center_rounded,
              ),
              StatTile(
                label: 'Best e1RM',
                value: e1rm.isEmpty ? '–' : '${fmtNum(e1rm.values.reduce(max))} kg',
                icon: Icons.trending_up_rounded,
              ),
              StatTile(label: 'Sessions', value: '${bySession.length}', icon: Icons.event_available_rounded),
            ]),
            if (dates.length > 1) ...[
              const SectionTitle('Trend'),
              Card(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(8, 20, 16, 8),
                  child: SizedBox(
                    height: 240,
                    child: _TrendChart(dates: dates, top: top, e1rm: e1rm),
                  ),
                ),
              ),
              Padding(
                padding: const EdgeInsets.only(top: 4),
                child: Wrap(
                  spacing: 16,
                  children: [
                    _Legend(color: Theme.of(context).colorScheme.primary, label: 'Top set'),
                    if (e1rm.isNotEmpty) _Legend(color: Theme.of(context).colorScheme.tertiary, label: 'Estimated 1RM'),
                  ],
                ),
              ),
            ],
            const SectionTitle('History'),
            for (final d in sessionDates)
              Card(
                child: Padding(
                  padding: const EdgeInsets.all(14),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(fmtDate(d), style: const TextStyle(fontWeight: FontWeight.w700)),
                      const SizedBox(height: 8),
                      Wrap(
                        spacing: 6,
                        runSpacing: 6,
                        children: [
                          for (final s
                              in bySession[d]!
                                ..sort((a, b) => (a['setNumber'] as int).compareTo(b['setNumber'] as int)))
                            Chip(
                              visualDensity: VisualDensity.compact,
                              label: Text(
                                '${fmtNum(s['weightKg'] as num)} × ${s['reps']}'
                                '${s['effort'] == null ? '' : ' @${fmtNum(s['effort'] as num)}'}',
                              ),
                            ),
                        ],
                      ),
                    ],
                  ),
                ),
              ),
          ],
        );
      },
    ),
  );
}

class _Legend extends StatelessWidget {
  const _Legend({required this.color, required this.label});
  final Color color;
  final String label;

  @override
  Widget build(BuildContext context) => Row(
    mainAxisSize: MainAxisSize.min,
    children: [
      Container(
        width: 12,
        height: 12,
        decoration: BoxDecoration(color: color, shape: BoxShape.circle),
      ),
      const SizedBox(width: 6),
      Text(label, style: Theme.of(context).textTheme.labelMedium),
    ],
  );
}

class _TrendChart extends StatelessWidget {
  const _TrendChart({required this.dates, required this.top, required this.e1rm});
  final List<String> dates;
  final Map<String, double> top, e1rm;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    LineChartBarData line(Map<String, double> values, Color color) => LineChartBarData(
      spots: [
        for (var i = 0; i < dates.length; i++)
          if (values[dates[i]] != null) FlSpot(i.toDouble(), values[dates[i]]!),
      ],
      isCurved: true,
      preventCurveOverShooting: true,
      color: color,
      barWidth: 3,
      dotData: const FlDotData(show: true),
      belowBarData: BarAreaData(show: true, color: color.withValues(alpha: 0.12)),
    );
    final step = (dates.length / 5).ceil();
    return LineChart(
      LineChartData(
        gridData: FlGridData(
          drawVerticalLine: false,
          getDrawingHorizontalLine: (_) => FlLine(color: scheme.outlineVariant.withValues(alpha: 0.5), strokeWidth: 1),
        ),
        borderData: FlBorderData(show: false),
        lineTouchData: LineTouchData(
          touchTooltipData: LineTouchTooltipData(
            getTooltipColor: (_) => scheme.inverseSurface,
            getTooltipItems: (spots) => [
              for (final s in spots)
                LineTooltipItem(
                  '${shortDate(dates[s.x.toInt()])}: ${fmtNum(s.y)} kg',
                  TextStyle(color: s.bar.color, fontWeight: FontWeight.w700),
                ),
            ],
          ),
        ),
        titlesData: FlTitlesData(
          topTitles: const AxisTitles(),
          rightTitles: const AxisTitles(),
          leftTitles: AxisTitles(
            sideTitles: SideTitles(
              showTitles: true,
              reservedSize: 40,
              getTitlesWidget: (v, meta) => v == meta.max || v == meta.min
                  ? const SizedBox.shrink()
                  : SideTitleWidget(
                      meta: meta,
                      child: Text(fmtNum(v), style: Theme.of(context).textTheme.labelSmall),
                    ),
            ),
          ),
          bottomTitles: AxisTitles(
            sideTitles: SideTitles(
              showTitles: true,
              reservedSize: 28,
              interval: 1,
              getTitlesWidget: (v, meta) => v.toInt() % step != 0 || v != v.roundToDouble()
                  ? const SizedBox.shrink()
                  : SideTitleWidget(
                      meta: meta,
                      child: Text(shortDate(dates[v.toInt()]), style: Theme.of(context).textTheme.labelSmall),
                    ),
            ),
          ),
        ),
        lineBarsData: [line(top, scheme.primary), if (e1rm.isNotEmpty) line(e1rm, scheme.tertiary)],
      ),
    );
  }
}
