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
                message: 'Completed sets with weight and reps show up here',
              ),
            ),
          ],
        );
      }
      weeks.sort((a, b) => (a['weekStart'] as String).compareTo(b['weekStart'] as String));
      records.sort((a, b) => (b['weightKg'] as num).compareTo(a['weightKg'] as num));
      final volume = weeks.fold<num>(0, (s, w) => s + (w['volumeKg'] as num));
      final sets = weeks.fold<int>(0, (s, w) => s + (w['sets'] as int));

      final latest = weeks.isEmpty ? null : weeks.last['volumeKg'] as num;
      final previous = weeks.length < 2 ? null : weeks[weeks.length - 2]['volumeKg'] as num;
      final maxBlock = blocks.fold<num>(0, (m, b) => max(m, b['volumeKg'] as num));
      final muted = Theme.of(context).colorScheme.onSurfaceVariant;

      return RefreshList(
        onRefresh: reload,
        children: [
          StatStrip([
            Stat('Total volume', fmtVolume(volume)),
            Stat('Sets done', '$sets'),
            Stat('Lifts tracked', '${records.length}'),
          ]),
          if (latest != null) ...[
            const SectionTitle('Weekly volume'),
            Card(
              child: Padding(
                padding: const EdgeInsets.fromLTRB(16, 16, 16, 8),
                child: Column(
                  crossAxisAlignment: CrossAxisAlignment.start,
                  children: [
                    Text(
                      'Week of ${shortDate(weeks.last['weekStart'] as String)}',
                      style: TextStyle(fontSize: 13, color: muted),
                    ),
                    const SizedBox(height: 4),
                    Text.rich(
                      TextSpan(
                        children: [
                          TextSpan(text: fmtVolume(latest), style: mono(context, size: 28, weight: FontWeight.w500)),
                          if (previous != null && previous > 0)
                            TextSpan(
                              text: '   ${latest >= previous ? '+' : '−'}'
                                  '${((latest - previous).abs() / previous * 100).round()}% vs the week before',
                              style: TextStyle(fontSize: 14, color: muted),
                            ),
                        ],
                      ),
                    ),
                    const SizedBox(height: 16),
                    SizedBox(
                      height: 220,
                      child: _WeeklyChart(weeks.length > 12 ? weeks.sublist(weeks.length - 12) : weeks),
                    ),
                  ],
                ),
              ),
            ),
          ],
          if (blocks.length > 1) ...[
            const SectionTitle('By block'),
            Card(
              child: Padding(
                padding: const EdgeInsets.all(16),
                child: Column(
                  children: [
                    for (final (i, b) in blocks.indexed) ...[
                      if (i > 0) const SizedBox(height: 12),
                      Row(
                        children: [
                          Expanded(child: Text(b['programName'] as String, style: const TextStyle(fontWeight: FontWeight.w500))),
                          Text(
                            '${fmtVolume(b['volumeKg'] as num)} · ${b['sets']} sets',
                            style: mono(context, size: 13, color: muted),
                          ),
                        ],
                      ),
                      const SizedBox(height: 8),
                      LinearProgressIndicator(
                        value: maxBlock == 0 ? 0 : (b['volumeKg'] as num) / maxBlock,
                        minHeight: 4,
                        borderRadius: BorderRadius.circular(2),
                        color: muted,
                      ),
                    ],
                  ],
                ),
              ),
            ),
          ],
          if (records.isNotEmpty) ...[
            const SectionTitle('Personal records'),
            GroupCard(
              children: [
                for (final r in records)
                  ListTile(
                    minTileHeight: 64,
                    title: Text(r['exerciseName'] as String),
                    subtitle: Text(fmtDate(r['sessionDate'] as String)),
                    trailing: Row(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        Text(
                          '${fmtNum(r['weightKg'] as num)} kg × ${r['reps']}',
                          style: mono(context, size: 15, weight: FontWeight.w500),
                        ),
                        const SizedBox(width: 8),
                        Icon(Icons.chevron_right, size: 20, color: Theme.of(context).colorScheme.outline),
                      ],
                    ),
                    onTap: () => Navigator.of(context).push(
                      MaterialPageRoute(
                        builder: (_) => ExerciseScreen(exercise: r['exerciseName'] as String, athleteId: athleteId),
                      ),
                    ),
                  ),
              ],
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
          getDrawingHorizontalLine: (_) => FlLine(color: scheme.outlineVariant, strokeWidth: 1),
        ),
        borderData: FlBorderData(show: false),
        barTouchData: BarTouchData(
          touchTooltipData: BarTouchTooltipData(
            getTooltipColor: (_) => scheme.inverseSurface,
            getTooltipItem: (group, _, rod, _) => BarTooltipItem(
              'Week of ${shortDate(weeks[group.x]['weekStart'] as String)}\n${fmtVolume(rod.toY)} · ${weeks[group.x]['sets']} sets',
              mono(context, size: 12, color: scheme.onInverseSurface),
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
                        style: mono(context, size: 11, color: scheme.onSurfaceVariant),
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
                        style: mono(context, size: 11, color: scheme.onSurfaceVariant),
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
                  borderRadius: const BorderRadius.vertical(top: Radius.circular(4)),
                  // The latest week carries the accent; the weeks before it stay neutral.
                  color: i == weeks.length - 1 ? scheme.primary : scheme.onSurface.withValues(alpha: 0.16),
                ),
              ],
            ),
        ],
      ),
      duration: const Duration(milliseconds: 500),
      curve: ease,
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
            StatStrip([
              Stat('Best weight', top.isEmpty ? '–' : '${fmtNum(top.values.reduce(max))} kg'),
              Stat('Best e1RM', e1rm.isEmpty ? '–' : '${fmtNum(e1rm.values.reduce(max))} kg'),
              Stat('Sessions', '${bySession.length}'),
            ]),
            if (dates.length > 1) ...[
              const SectionTitle('Trend'),
              Card(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(8, 20, 16, 12),
                  child: Column(
                    children: [
                      SizedBox(height: 240, child: _TrendChart(dates: dates, top: top, e1rm: e1rm)),
                      const SizedBox(height: 12),
                      Wrap(
                        spacing: 16,
                        children: [
                          if (e1rm.isNotEmpty) _Legend(color: Theme.of(context).colorScheme.primary, label: 'Estimated 1RM'),
                          _Legend(color: Theme.of(context).colorScheme.onSurface.withValues(alpha: 0.35), label: 'Top set'),
                        ],
                      ),
                    ],
                  ),
                ),
              ),
            ],
            const SectionTitle('History'),
            GroupCard(
              children: [
                for (final d in sessionDates)
                  ListTile(
                    title: Text(fmtDate(d)),
                    subtitle: Text(
                      (bySession[d]!..sort((a, b) => (a['setNumber'] as int).compareTo(b['setNumber'] as int)))
                          .map(
                            (s) =>
                                '${fmtNum(s['weightKg'] as num)}×${s['reps']}'
                                '${s['effort'] == null ? '' : ' @${fmtNum(s['effort'] as num)}'}',
                          )
                          .join('   '),
                      style: mono(context, size: 13, color: Theme.of(context).colorScheme.onSurfaceVariant),
                    ),
                  ),
              ],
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
        width: 8,
        height: 8,
        decoration: BoxDecoration(color: color, shape: BoxShape.circle),
      ),
      const SizedBox(width: 8),
      Text(label, style: TextStyle(fontSize: 13, color: Theme.of(context).colorScheme.onSurfaceVariant)),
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
      barWidth: 2.5,
      // Only the latest point gets a dot.
      dotData: FlDotData(checkToShowDot: (spot, bar) => spot == bar.spots.last),
    );
    final step = (dates.length / 5).ceil();
    return LineChart(
      duration: const Duration(milliseconds: 500),
      curve: ease,
      LineChartData(
        gridData: FlGridData(
          drawVerticalLine: false,
          getDrawingHorizontalLine: (_) => FlLine(color: scheme.outlineVariant, strokeWidth: 1),
        ),
        borderData: FlBorderData(show: false),
        lineTouchData: LineTouchData(
          touchTooltipData: LineTouchTooltipData(
            getTooltipColor: (_) => scheme.inverseSurface,
            getTooltipItems: (spots) => [
              for (final s in spots)
                LineTooltipItem(
                  '${shortDate(dates[s.x.toInt()])}: ${fmtNum(s.y)} kg',
                  mono(context, size: 12, color: scheme.onInverseSurface),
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
                      child: Text(fmtNum(v), style: mono(context, size: 11, color: scheme.onSurfaceVariant)),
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
                      child: Text(shortDate(dates[v.toInt()]), style: mono(context, size: 11, color: scheme.onSurfaceVariant)),
                    ),
            ),
          ),
        ),
        lineBarsData: [line(top, scheme.onSurface.withValues(alpha: 0.35)), if (e1rm.isNotEmpty) line(e1rm, scheme.primary)],
      ),
    );
  }
}
