import 'package:material_ui/material_ui.dart';

import '../api.dart';
import '../logic.dart';
import '../main.dart';
import '../widgets.dart';
import 'athlete_home.dart' show SessionTile;
import 'progress.dart';

class CoachHome extends StatelessWidget {
  const CoachHome({super.key});

  @override
  Widget build(BuildContext context) => const AdaptiveNav(
    titles: ['Athletes', 'Recent workouts'],
    actions: [AccountButton(), SizedBox(width: 8)],
    destinations: [
      NavigationDestination(icon: Icon(Icons.groups_outlined), selectedIcon: Icon(Icons.groups), label: 'Athletes'),
      NavigationDestination(
        icon: Icon(Icons.fact_check_outlined),
        selectedIcon: Icon(Icons.fact_check),
        label: 'Workouts',
      ),
    ],
    pages: [AthletesTab(), CoachSessionsTab()],
  );
}

Future<List<Json>> _athletes() async => ((await api.get('/api/athletes')) as List).cast<Json>()
  ..sort((a, b) => (a['displayName'] as String).toLowerCase().compareTo((b['displayName'] as String).toLowerCase()));

Future<List<Json>> _allSessions() async => ((await api.get('/api/coach/workout-sessions')) as List).cast<Json>();

class AthletesTab extends StatelessWidget {
  const AthletesTab({super.key});

  @override
  Widget build(BuildContext context) => Loader<List<Json>>(
    load: _athletes,
    builder: (context, athletes, reload) => Scaffold(
      body: athletes.isEmpty
          ? const MessageView(
              icon: Icons.group_add_outlined,
              title: 'No athletes yet',
              message: 'Add your first athlete to give them an account',
            )
          : RefreshList(
              onRefresh: reload,
              bottomPadding: 96,
              children: [
                Padding(
                  padding: const EdgeInsets.fromLTRB(4, 8, 4, 8),
                  child: Text(
                    '${athletes.length} athletes',
                    style: TextStyle(fontSize: 13, color: Theme.of(context).colorScheme.onSurfaceVariant),
                  ),
                ),
                GroupCard(
                  children: [
                    for (final a in athletes)
                      ListTile(
                        minTileHeight: 64,
                        leading: CircleAvatar(
                          radius: 18,
                          child: Text(
                            (a['displayName'] as String).characters.first.toUpperCase(),
                            style: const TextStyle(fontSize: 15, fontWeight: FontWeight.w500),
                          ),
                        ),
                        title: Text(a['displayName'] as String),
                        subtitle: Text(a['email'] as String),
                        trailing: Icon(Icons.chevron_right, size: 20, color: Theme.of(context).colorScheme.outline),
                        onTap: () =>
                            Navigator.of(context).push(MaterialPageRoute(builder: (_) => AthleteScreen(athlete: a))),
                      ),
                  ],
                ),
              ],
            ),
      floatingActionButton: FloatingActionButton.extended(
        onPressed: () async {
          final created = await showModalBottomSheet<bool>(
            context: context,
            isScrollControlled: true,
            showDragHandle: true,
            builder: (_) => const _NewAthleteSheet(),
          );
          if (created == true) reload();
        },
        icon: const Icon(Icons.person_add_alt_outlined),
        label: const Text('Add athlete'),
      ),
    ),
  );
}

class _NewAthleteSheet extends StatefulWidget {
  const _NewAthleteSheet();

  @override
  State<_NewAthleteSheet> createState() => _NewAthleteSheetState();
}

class _NewAthleteSheetState extends State<_NewAthleteSheet> {
  final _form = GlobalKey<FormState>();
  final _name = TextEditingController(), _email = TextEditingController(), _password = TextEditingController();
  bool _busy = false;

  @override
  void dispose() {
    _name.dispose();
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (!_form.currentState!.validate()) return;
    setState(() => _busy = true);
    try {
      await api.post(
        '/api/athletes',
        body: {'displayName': _name.text.trim(), 'email': _email.text.trim(), 'password': _password.text},
      );
      if (!mounted) return;
      showInfo(context, '${_name.text.trim()} can now sign in');
      Navigator.of(context).pop(true);
    } catch (e) {
      if (mounted) {
        showError(context, e);
        setState(() => _busy = false);
      }
    }
  }

  @override
  Widget build(BuildContext context) => Padding(
    padding: EdgeInsets.fromLTRB(20, 0, 20, 20 + MediaQuery.viewInsetsOf(context).bottom),
    child: Form(
      key: _form,
      child: Column(
        mainAxisSize: MainAxisSize.min,
        crossAxisAlignment: CrossAxisAlignment.stretch,
        children: [
          Text('New athlete', style: Theme.of(context).textTheme.titleLarge),
          const SizedBox(height: 16),
          TextFormField(
            controller: _name,
            textCapitalization: TextCapitalization.words,
            decoration: const InputDecoration(labelText: 'Name', prefixIcon: Icon(Icons.badge_outlined)),
            validator: (v) => (v == null || v.trim().isEmpty) ? 'Enter a name' : null,
          ),
          const SizedBox(height: 12),
          TextFormField(
            controller: _email,
            keyboardType: TextInputType.emailAddress,
            decoration: const InputDecoration(labelText: 'Email', prefixIcon: Icon(Icons.mail_outline)),
            validator: (v) => (v == null || !v.contains('@')) ? 'Enter an email' : null,
          ),
          const SizedBox(height: 12),
          TextFormField(
            controller: _password,
            decoration: const InputDecoration(
              labelText: 'Temporary password',
              helperText: 'At least 12 characters; share it with the athlete',
              prefixIcon: Icon(Icons.key_outlined),
            ),
            validator: (v) => (v == null || v.length < 12) ? 'Use at least 12 characters' : null,
          ),
          const SizedBox(height: 20),
          FilledButton(
            onPressed: _busy ? null : _submit,
            child: _busy
                ? const SizedBox(width: 22, height: 22, child: CircularProgressIndicator(strokeWidth: 2.5))
                : const Text('Create account'),
          ),
        ],
      ),
    ),
  );
}

class CoachSessionsTab extends StatelessWidget {
  const CoachSessionsTab({super.key});

  Future<(List<Json>, Map<String, String>)> _load() async {
    final r = await Future.wait([_allSessions(), _athletes()]);
    final names = {for (final a in r[1]) a['id'] as String: a['displayName'] as String};
    return (r[0], names);
  }

  @override
  Widget build(BuildContext context) => Loader<(List<Json>, Map<String, String>)>(
    load: _load,
    builder: (context, data, reload) {
      final (sessions, names) = data;
      if (sessions.isEmpty) {
        return RefreshList(
          onRefresh: reload,
          children: const [
            SizedBox(
              height: 480,
              child: MessageView(
                icon: Icons.fact_check_outlined,
                title: 'No workouts yet',
                message: 'Logged workouts appear here',
              ),
            ),
          ],
        );
      }
      return RefreshList(
        onRefresh: reload,
        children: [
          GroupCard(
            children: [
              for (final s in sessions) SessionTile(session: s, title: names[s['athleteId']] ?? 'Athlete', readOnly: true),
            ],
          ),
        ],
      );
    },
  );
}

// One athlete: their progress, workouts and workbook sync.
class AthleteScreen extends StatelessWidget {
  const AthleteScreen({super.key, required this.athlete});
  final Json athlete;

  @override
  Widget build(BuildContext context) {
    final id = athlete['id'] as String;
    return DefaultTabController(
      length: 3,
      child: Scaffold(
        appBar: AppBar(
          title: Text(athlete['displayName'] as String),
          bottom: const TabBar(
            tabs: [
              Tab(icon: Icon(Icons.insights_outlined), text: 'Progress'),
              Tab(icon: Icon(Icons.fact_check_outlined), text: 'Workouts'),
              Tab(icon: Icon(Icons.cloud_sync_outlined), text: 'Workbook'),
            ],
          ),
        ),
        body: TabBarView(
          children: [
            ProgressView(athleteId: id),
            Loader<List<Json>>(
              load: () async => (await _allSessions()).where((s) => s['athleteId'] == id).toList(),
              builder: (context, sessions, reload) => sessions.isEmpty
                  ? const MessageView(icon: Icons.fact_check_outlined, title: 'No workouts yet')
                  : RefreshList(
                      onRefresh: reload,
                      children: [
                        GroupCard(children: [for (final s in sessions) SessionTile(session: s, readOnly: true)]),
                      ],
                    ),
            ),
            _DriveTab(athleteId: id),
          ],
        ),
      ),
    );
  }
}

class _DriveTab extends StatefulWidget {
  const _DriveTab({required this.athleteId});
  final String athleteId;

  @override
  State<_DriveTab> createState() => _DriveTabState();
}

class _DriveTabState extends State<_DriveTab> {
  bool _syncing = false;

  Future<(Json, List<Json>)> _load() async {
    final q = {'athleteId': widget.athleteId};
    final r = await Future.wait([api.get('/api/drive/status', q), api.get('/api/drive/sync-runs', q)]);
    return (r[0] as Json, (r[1] as List).cast<Json>());
  }

  Future<void> _sync(Future<void> Function() reload) async {
    setState(() => _syncing = true);
    try {
      final outcome = await api.post('/api/drive/sync', query: {'athleteId': widget.athleteId}) as Json;
      if (mounted) {
        showInfo(
          context,
          'Sync ${outcome['status']}: ${outcome['versionsActivated']} block(s) updated, '
          '${outcome['warnings']} warning(s), ${outcome['errors']} error(s)',
        );
      }
    } catch (e) {
      if (mounted) showError(context, e);
    } finally {
      if (mounted) setState(() => _syncing = false);
      await reload();
    }
  }

  @override
  Widget build(BuildContext context) => Loader<(Json, List<Json>)>(
    load: _load,
    builder: (context, data, reload) {
      final (status, runs) = data;
      final connected = status['connected'] == true && status['revokedAt'] == null;
      final file = status['selectedFileName'] as String?;
      final scheme = Theme.of(context).colorScheme;
      return RefreshList(
        onRefresh: reload,
        children: [
          Card(
            child: Padding(
              padding: const EdgeInsets.all(16),
              child: Column(
                crossAxisAlignment: CrossAxisAlignment.start,
                children: [
                  StatusLabel(connected ? 'Succeeded' : 'Failed'),
                  const SizedBox(height: 8),
                  Text(connected ? 'Google Drive connected' : 'Google Drive not connected', style: Theme.of(context).textTheme.titleMedium),
                  const SizedBox(height: 4),
                  Text(
                    connected
                        ? (file ?? 'No workbook selected for this athlete')
                        : 'Connect Drive from the web API once; the app uses that connection',
                    style: TextStyle(color: scheme.onSurfaceVariant),
                  ),
                  if (status['lastSuccessfulSyncAt'] != null) ...[
                    const SizedBox(height: 4),
                    Text(
                      'Last synced ${_when(status['lastSuccessfulSyncAt'] as String)}',
                      style: mono(context, size: 13, color: scheme.onSurfaceVariant),
                    ),
                  ],
                  const SizedBox(height: 16),
                  FilledButton(
                    onPressed: !connected || file == null || _syncing ? null : () => _sync(reload),
                    child: _syncing
                        ? const SizedBox(width: 20, height: 20, child: CircularProgressIndicator(strokeWidth: 2.5))
                        : const Text('Sync now'),
                  ),
                ],
              ),
            ),
          ),          if (runs.isNotEmpty) ...[
            const SectionTitle('Recent syncs'),
            GroupCard(
              children: [
                for (final r in runs.take(20))
                  ListTile(
                    title: Text(
                      r['startedAt'] == null ? 'Queued' : _when(r['startedAt'] as String),
                      style: mono(context, size: 14, weight: FontWeight.w500),
                    ),
                    subtitle: Text([r['triggerType'], if (r['errorMessage'] != null) r['errorMessage']].join(' · ')),
                    trailing: StatusLabel(r['status'] as String),
                  ),
              ],
            ),
          ],
        ],
      );
    },
  );

  static String _when(String iso) {
    final t = DateTime.parse(iso).toLocal();
    return '${fmtDate(t.toIso8601String())} ${t.hour.toString().padLeft(2, '0')}:${t.minute.toString().padLeft(2, '0')}';
  }
}
