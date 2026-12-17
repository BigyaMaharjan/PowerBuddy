import 'dart:async';

import 'package:material_ui/material_ui.dart';
import 'package:flutter/services.dart';

import '../api.dart';
import '../logic.dart';
import '../widgets.dart';

enum RowState { clean, dirty, saving, error }

class _RowEdit {
  _RowEdit(this.row)
    : reps = TextEditingController(text: _text(row.saved?['actualReps'])),
      weight = TextEditingController(text: _text(row.saved?['actualWeightKg'])),
      effort = TextEditingController(text: _text(row.saved?['actualEffort'])),
      done = row.saved?['completed'] as bool? ?? false;

  final SetRow row;
  final TextEditingController reps, weight, effort;
  bool done;
  RowState state = RowState.clean;
  Future<bool>? inflight;

  static String _text(Object? v) => v == null ? '' : fmtNum(v as num);

  void dispose() {
    reps.dispose();
    weight.dispose();
    effort.dispose();
  }
}

// Logs one workout. Each set saves on its own when ticked or edited. Coaches and finished workouts are read-only.
class SessionScreen extends StatefulWidget {
  const SessionScreen({super.key, required this.sessionId, this.readOnly = false});
  final String sessionId;
  final bool readOnly;

  @override
  State<SessionScreen> createState() => _SessionScreenState();
}

class _SessionScreenState extends State<SessionScreen> {
  Json? _session;
  Object? _error;
  List<List<_RowEdit>> _groups = [];
  final _notes = TextEditingController();
  bool _finishing = false;
  DateTime? _restStart;
  Timer? _ticker;

  bool get _readOnly => widget.readOnly || _session?['status'] == 'Completed';
  Iterable<_RowEdit> get _rows => _groups.expand((g) => g);

  @override
  void initState() {
    super.initState();
    _load();
  }

  @override
  void dispose() {
    _ticker?.cancel();
    _notes.dispose();
    for (final r in _rows) {
      r.dispose();
    }
    super.dispose();
  }

  Future<void> _load() async {
    setState(() => _error = null);
    try {
      var detail = await api.get('/api/workout-sessions/${widget.sessionId}') as Json;
      final summary = detail['session'] as Json;
      Json? day;
      try {
        day = await api.get('/api/training-days/${summary['trainingDayId']}') as Json;
      } on ApiException catch (e) {
        if (e.status != 404) rethrow; // an old program version may be gone; show what was logged
      }
      if (!widget.readOnly && summary['startedAt'] == null && summary['status'] != 'Completed') {
        detail = await api.put(
          '/api/workout-sessions/${widget.sessionId}',
          body: {'startedAt': DateTime.now().toUtc().toIso8601String(), 'sessionNotes': summary['sessionNotes']},
        ) as Json;
      }
      if (!mounted) return;
      for (final r in _rows) {
        r.dispose();
      }
      setState(() {
        _session = detail['session'] as Json;
        _notes.text = (_session!['sessionNotes'] as String?) ?? '';
        _groups = buildSetRows(
          detail,
          day,
        ).where((g) => g.isNotEmpty).map((g) => g.map(_RowEdit.new).toList()).toList();
      });
    } catch (e) {
      if (mounted) setState(() => _error = e);
    }
  }

  // Empty fields take the coach's target when a set is ticked.
  void _fillFromTarget(_RowEdit r) {
    final t = r.row.target;
    if (t == null) return;
    if (r.reps.text.isEmpty && (t['targetRepsMin'] ?? t['targetRepsMax']) != null) {
      r.reps.text = '${t['targetRepsMin'] ?? t['targetRepsMax']}';
    }
    if (r.weight.text.isEmpty && t['targetWeightKg'] != null) r.weight.text = fmtNum(t['targetWeightKg'] as num);
    if (r.effort.text.isEmpty && t['targetEffort'] != null) r.effort.text = fmtNum(t['targetEffort'] as num);
  }

  String? _invalid(_RowEdit r) {
    final reps = r.reps.text.isEmpty ? null : int.tryParse(r.reps.text);
    final weight = r.weight.text.isEmpty ? null : double.tryParse(r.weight.text.replaceAll(',', '.'));
    final effort = r.effort.text.isEmpty ? null : double.tryParse(r.effort.text.replaceAll(',', '.'));
    if (r.reps.text.isNotEmpty && (reps == null || reps < 0 || reps > 1000)) {
      return 'Reps must be a whole number up to 1000.';
    }
    if (r.weight.text.isNotEmpty && (weight == null || weight < 0 || weight > 99999.99)) return 'Enter a valid weight.';
    if (r.effort.text.isNotEmpty && (effort == null || effort < 1 || effort > 10)) {
      return 'RPE must be between 1 and 10.';
    }
    return null;
  }

  // Saves of one row run one after another: leaving a field and ticking the set both save, in that order.
  Future<bool> _save(_RowEdit r, {bool? done}) async {
    while (r.inflight != null) {
      await r.inflight;
    }
    final save = _saveNow(r, done: done);
    r.inflight = save;
    try {
      return await save;
    } finally {
      r.inflight = null;
    }
  }

  Future<bool> _saveNow(_RowEdit r, {bool? done}) async {
    if (_readOnly || !mounted) return false;
    if (done == true) _fillFromTarget(r);
    final problem = _invalid(r);
    if (problem != null) {
      setState(() => r.state = RowState.error);
      showError(context, problem);
      return false;
    }
    final wasDone = r.done;
    setState(() {
      r.done = done ?? r.done;
      r.state = RowState.saving;
    });
    final effort = r.effort.text.isEmpty ? null : double.parse(r.effort.text.replaceAll(',', '.'));
    try {
      r.row.saved = await api.post(
        '/api/performed-sets',
        body: {
          'clientRecordId': r.row.clientRecordId,
          'performedExerciseId': r.row.performedExerciseId,
          'setNumber': r.row.setNumber,
          'actualReps': r.reps.text.isEmpty ? null : int.parse(r.reps.text),
          'actualWeightKg': r.weight.text.isEmpty ? null : double.parse(r.weight.text.replaceAll(',', '.')),
          'actualEffort': effort,
          'effortScale': effort == null ? null : 'RPE',
          'completed': r.done,
          'notes': null,
          'recordedAt': null,
        },
      ) as Json;
      if (!mounted) return true;
      setState(() => r.state = RowState.clean);
      if (r.done && !wasDone) {
        HapticFeedback.mediumImpact();
        _startRest();
      }
      return true;
    } catch (e) {
      if (mounted) {
        setState(() {
          r.done = wasDone;
          r.state = RowState.error;
        });
        showError(context, e);
      }
      return false;
    }
  }

  void _startRest() {
    _ticker?.cancel();
    _restStart = DateTime.now();
    _ticker = Timer.periodic(const Duration(seconds: 1), (_) => setState(() {}));
  }

  void _stopRest() {
    _ticker?.cancel();
    setState(() => _restStart = null);
  }

  Future<void> _finish() async {
    final total = _rows.length, done = _rows.where((r) => r.done).length;
    final ok = await showDialog<bool>(
      context: context,
      builder: (context) => AlertDialog(
        icon: const Icon(Icons.flag_outlined),
        title: const Text('Finish workout?'),
        content: Text(
          done < total
              ? 'You ticked $done of $total sets. Unticked sets stay unlogged.'
              : 'All $total sets done',
        ),
        actions: [
          TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Keep going')),
          FilledButton(onPressed: () => Navigator.pop(context, true), child: const Text('Finish')),
        ],
      ),
    );
    if (ok != true || !mounted) return;
    setState(() => _finishing = true);
    try {
      // Unsaved edits go first, so finishing never drops a set.
      for (final r in _rows.where((r) => r.state != RowState.clean).toList()) {
        if (!await _save(r)) {
          throw ApiException(0, 'Set ${r.row.setNumber} of ${r.row.exerciseName} could not be saved.');
        }
      }
      await api.put(
        '/api/workout-sessions/${widget.sessionId}',
        body: {
          'startedAt': _session!['startedAt'],
          'sessionNotes': _notes.text.trim().isEmpty ? null : _notes.text.trim(),
        },
      );
      await api.post('/api/workout-sessions/${widget.sessionId}/complete');
      if (!mounted) return;
      HapticFeedback.heavyImpact();
      showInfo(context, 'Workout saved');
      Navigator.of(context).pop();
    } catch (e) {
      if (mounted) {
        showError(context, e);
        setState(() => _finishing = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final session = _session;
    if (session == null) {
      return Scaffold(
        appBar: AppBar(),
        body: _error == null
            ? const Center(child: CircularProgressIndicator())
            : MessageView(
                icon: Icons.cloud_off_outlined,
                title: 'Could not load this workout',
                message: '$_error',
                action: FilledButton.tonal(onPressed: _load, child: const Text('Try again')),
              ),
      );
    }

    final total = _rows.length, done = _rows.where((r) => r.done).length;
    final dirty = _rows.any((r) => r.state != RowState.clean);
    final scheme = Theme.of(context).colorScheme;

    return PopScope(
      canPop: !dirty || _readOnly,
      onPopInvokedWithResult: (didPop, _) async {
        if (didPop) return;
        final leave = await showDialog<bool>(
          context: context,
          builder: (context) => AlertDialog(
            title: const Text('Leave with unsaved sets?'),
            content: const Text('Some edited sets were not saved.'),
            actions: [
              TextButton(onPressed: () => Navigator.pop(context, false), child: const Text('Stay')),
              TextButton(onPressed: () => Navigator.pop(context, true), child: const Text('Leave')),
            ],
          ),
        );
        if (leave == true && context.mounted) Navigator.of(context).pop();
      },
      child: Scaffold(
        appBar: AppBar(
          title: Column(
            crossAxisAlignment: CrossAxisAlignment.start,
            children: [
              Text(_readOnly ? 'Workout' : 'Logging workout'),
              Text(
                fmtDate(session['sessionDate'] as String),
                style: mono(context, size: 13, color: scheme.onSurfaceVariant),
              ),
            ],
          ),
          actions: [
            Padding(padding: const EdgeInsets.only(right: 16), child: StatusLabel(session['status'] as String)),
          ],
          bottom: PreferredSize(
            preferredSize: const Size.fromHeight(3),
            child: TweenAnimationBuilder<double>(
              tween: Tween(end: total == 0 ? 0 : done / total),
              duration: const Duration(milliseconds: 400),
              curve: ease,
              builder: (_, v, _) => LinearProgressIndicator(value: v, minHeight: 3),
            ),
          ),
        ),
        body: _groups.isEmpty
            ? const MessageView(icon: Icons.inbox_outlined, title: 'No sets', message: 'This day has no prescribed sets')
            : RefreshList(
                onRefresh: _load,
                bottomPadding: 160,
                children: [
                  Padding(
                    padding: const EdgeInsets.fromLTRB(4, 8, 4, 8),
                    child: Text.rich(
                      TextSpan(
                        children: [
                          TextSpan(text: '$done', style: mono(context, size: 20, weight: FontWeight.w500)),
                          TextSpan(text: ' of $total sets done', style: TextStyle(fontSize: 15, color: scheme.onSurfaceVariant)),
                        ],
                      ),
                    ),
                  ),
                  for (final group in _groups)
                    _ExerciseBlock(
                      rows: group,
                      readOnly: _readOnly,
                      onToggle: (r) => _save(r, done: !r.done),
                      onEdited: (r) => setState(() => r.state = RowState.dirty),
                      onCommit: (r) => r.state == RowState.dirty ? _save(r) : null,
                    ),
                  const SectionTitle('Notes'),
                  TextField(
                    controller: _notes,
                    enabled: !_readOnly,
                    maxLines: 4,
                    minLines: 2,
                    maxLength: 4000,
                    decoration: const InputDecoration(hintText: 'How did it feel? Anything for your coach?'),
                  ),
                ],
              ),
        bottomNavigationBar: _readOnly
            ? null
            : DecoratedBox(
                decoration: BoxDecoration(
                  color: scheme.surface,
                  border: Border(top: BorderSide(color: scheme.outlineVariant)),
                ),
                child: SafeArea(
                  child: Padding(
                    padding: const EdgeInsets.fromLTRB(16, 12, 16, 12),
                    child: Column(
                      mainAxisSize: MainAxisSize.min,
                      children: [
                        AnimatedSize(
                          duration: const Duration(milliseconds: 300),
                          curve: ease,
                          child: _restStart == null
                              ? const SizedBox(width: double.infinity)
                              : Padding(
                                  padding: const EdgeInsets.only(bottom: 12),
                                  child: Row(
                                    children: [
                                      Icon(Icons.timer_outlined, size: 20, color: scheme.onSurfaceVariant),
                                      const SizedBox(width: 8),
                                      Text('Rest', style: TextStyle(fontSize: 15, color: scheme.onSurfaceVariant)),
                                      const SizedBox(width: 12),
                                      Text(
                                        _clock(DateTime.now().difference(_restStart!)),
                                        style: mono(context, size: 20, weight: FontWeight.w500),
                                      ),
                                      const Spacer(),
                                      TextButton(onPressed: _stopRest, child: const Text('Stop')),
                                    ],
                                  ),
                                ),
                        ),
                        SizedBox(
                          width: double.infinity,
                          child: FilledButton(
                            onPressed: _finishing ? null : _finish,
                            child: _finishing
                                ? const SizedBox(
                                    width: 20,
                                    height: 20,
                                    child: CircularProgressIndicator(strokeWidth: 2.5),
                                  )
                                : const Text('Finish workout'),
                          ),
                        ),
                      ],
                    ),
                  ),
                ),
              ),
      ),
    );
  }

  static String _clock(Duration d) => '${d.inMinutes}:${(d.inSeconds % 60).toString().padLeft(2, '0')}';
}

class _ExerciseBlock extends StatelessWidget {
  const _ExerciseBlock({
    required this.rows,
    required this.readOnly,
    required this.onToggle,
    required this.onEdited,
    required this.onCommit,
  });
  final List<_RowEdit> rows;
  final bool readOnly;
  final void Function(_RowEdit) onToggle, onEdited, onCommit;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    final muted = theme.colorScheme.onSurfaceVariant;
    final done = rows.where((r) => r.done).length;
    // The bar to load next: the first unticked set's weight, as typed or as prescribed.
    final next = rows.where((r) => !r.done).firstOrNull;
    final nextKg = next == null
        ? null
        : double.tryParse(next.weight.text.replaceAll(',', '.')) ?? (next.row.target?['targetWeightKg'] as num?);
    return Card(
      child: Padding(
        padding: const EdgeInsets.fromLTRB(16, 16, 12, 12),
        child: Column(
          crossAxisAlignment: CrossAxisAlignment.start,
          children: [
            Row(
              children: [
                Expanded(child: Text(rows.first.row.exerciseName, style: theme.textTheme.titleMedium?.copyWith(fontSize: 17))),
                Text('$done/${rows.length}', style: mono(context, size: 13, color: muted)),
              ],
            ),
            if (!readOnly && next != null && platesPerSide(nextKg) != null) ...[
              const SizedBox(height: 8),
              Row(
                children: [
                  Text('Set ${next.row.setNumber} · ${fmtNum(nextKg)} kg', style: mono(context, size: 13, color: muted)),
                  const SizedBox(width: 12),
                  PlateStrip(nextKg),
                ],
              ),
            ],
            const SizedBox(height: 12),
            Padding(
              padding: const EdgeInsets.only(left: 28, right: 48, bottom: 4),
              child: Row(
                children: [
                  for (final h in ['Reps', 'kg', 'RPE'])
                    Expanded(
                      child: Text(h, textAlign: TextAlign.center, style: TextStyle(fontSize: 12, color: muted)),
                    ),
                ],
              ),
            ),
            for (final r in rows)
              _SetRowView(
                edit: r,
                readOnly: readOnly,
                onToggle: () => onToggle(r),
                onEdited: () => onEdited(r),
                onCommit: () => onCommit(r),
              ),
          ],
        ),
      ),
    );
  }
}

class _SetRowView extends StatelessWidget {
  const _SetRowView({
    required this.edit,
    required this.readOnly,
    required this.onToggle,
    required this.onEdited,
    required this.onCommit,
  });
  final _RowEdit edit;
  final bool readOnly;
  final VoidCallback onToggle, onEdited, onCommit;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final t = edit.row.target;
    Widget field(TextEditingController c, String? hint, {bool decimal = true}) => Expanded(
      child: Padding(
        padding: const EdgeInsets.symmetric(horizontal: 2),
        child: TextField(
          controller: c,
          enabled: !readOnly,
          textAlign: TextAlign.center,
          keyboardType: TextInputType.numberWithOptions(decimal: decimal),
          inputFormatters: [FilteringTextInputFormatter.allow(RegExp(decimal ? r'[0-9.,]' : r'[0-9]'))],
          onChanged: (_) => onEdited(),
          onSubmitted: (_) => onCommit(),
          style: mono(context, size: 16, weight: FontWeight.w500),
          decoration: InputDecoration(
            isDense: true,
            hintText: hint,
            hintStyle: mono(context, size: 16, color: scheme.outline),
            contentPadding: const EdgeInsets.symmetric(vertical: 12),
            border: OutlineInputBorder(borderRadius: BorderRadius.circular(8), borderSide: BorderSide.none),
            focusedBorder: OutlineInputBorder(
              borderRadius: BorderRadius.circular(8),
              borderSide: BorderSide(color: scheme.onSurface, width: 1.5),
            ),
          ),
        ),
      ),
    );

    return Focus(
      // Leaving a row saves its edits.
      onFocusChange: (has) => has ? null : onCommit(),
      child: Padding(
        padding: const EdgeInsets.symmetric(vertical: 4),
        child: Row(
          children: [
            SizedBox(
              width: 28,
              child: Column(
                children: [
                  Text('${edit.row.setNumber}', style: mono(context, size: 15, color: scheme.onSurfaceVariant)),
                  if (edit.state == RowState.error)
                    Icon(Icons.error_outline, size: 12, color: scheme.error)
                  else if (edit.state == RowState.dirty)
                    Container(
                      width: 6,
                      height: 6,
                      margin: const EdgeInsets.only(top: 4),
                      decoration: BoxDecoration(color: scheme.onSurfaceVariant, shape: BoxShape.circle),
                    ),
                ],
              ),
            ),
            field(edit.reps, t == null ? null : repsLabel(t), decimal: false),
            field(edit.weight, t?['targetWeightKg'] == null ? null : fmtNum(t!['targetWeightKg'] as num)),
            field(edit.effort, t?['targetEffort'] == null ? null : fmtNum(t!['targetEffort'] as num)),
            const SizedBox(width: 4),
            SizedBox(
              width: 44,
              height: 44,
              child: edit.state == RowState.saving
                  ? const Padding(padding: EdgeInsets.all(12), child: CircularProgressIndicator(strokeWidth: 2))
                  : AnimatedContainer(
                      duration: const Duration(milliseconds: 160),
                      curve: ease,
                      decoration: BoxDecoration(
                        color: edit.done ? scheme.primary : Colors.transparent,
                        borderRadius: BorderRadius.circular(8),
                        border: edit.done ? null : Border.all(color: scheme.onSurface.withValues(alpha: 0.16)),
                      ),
                      child: IconButton(
                        tooltip: edit.done ? 'Mark set not done' : 'Mark set done',
                        onPressed: readOnly ? null : onToggle,
                        icon: Icon(Icons.check, size: 20, color: edit.done ? scheme.onPrimary : scheme.outline),
                      ),
                    ),
            ),
          ],
        ),
      ),
    );
  }
}