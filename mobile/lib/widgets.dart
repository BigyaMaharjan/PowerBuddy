import 'package:material_ui/material_ui.dart';

import 'logic.dart';

// Runs [load], shows a spinner, an error with retry, or [builder]. Keeps the old data on screen while reloading.
class Loader<T extends Object> extends StatefulWidget {
  const Loader({super.key, required this.load, required this.builder});
  final Future<T> Function() load;
  final Widget Function(BuildContext context, T data, Future<void> Function() reload) builder;

  @override
  State<Loader<T>> createState() => _LoaderState<T>();
}

class _LoaderState<T extends Object> extends State<Loader<T>> {
  late Future<T> _future = widget.load();

  Future<void> _reload() {
    final next = widget.load();
    setState(() {
      _future = next;
    });
    return next.then((_) {}, onError: (_) {});
  }

  @override
  Widget build(BuildContext context) => FutureBuilder<T>(
    future: _future,
    builder: (context, snap) {
      if (snap.hasError && snap.connectionState == ConnectionState.done) {
        return MessageView(
          icon: Icons.cloud_off_outlined,
          title: 'Could not load',
          message: '${snap.error}',
          action: OutlinedButton.icon(
            onPressed: _reload,
            icon: const Icon(Icons.refresh),
            label: const Text('Try again'),
          ),
        );
      }
      if (!snap.hasData) return const Center(child: CircularProgressIndicator());
      return widget.builder(context, snap.data as T, _reload);
    },
  );
}

// One easing curve for every animation in the app.
const ease = Cubic(0.22, 1, 0.36, 1);

// Weights, reps and dates: Plex Mono with tabular figures, so numbers line up in columns.
TextStyle mono(BuildContext context, {double size = 14, FontWeight weight = FontWeight.w400, Color? color}) =>
    TextStyle(
      fontFamily: 'IBMPlexMono',
      fontSize: size,
      fontWeight: weight,
      color: color ?? Theme.of(context).colorScheme.onSurface,
      fontFeatures: const [FontFeature.tabularFigures()],
    );

class MessageView extends StatelessWidget {
  const MessageView({super.key, required this.icon, required this.title, this.message, this.action});
  final IconData icon;
  final String title;
  final String? message;
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(32),
        child: Column(
          mainAxisSize: MainAxisSize.min,
          children: [
            Icon(icon, size: 32, color: theme.colorScheme.outline),
            const SizedBox(height: 16),
            Text(title, style: theme.textTheme.titleMedium, textAlign: TextAlign.center),
            if (message != null) ...[
              const SizedBox(height: 8),
              ConstrainedBox(
                constraints: const BoxConstraints(maxWidth: 320),
                child: Text(
                  message!,
                  style: theme.textTheme.bodyMedium?.copyWith(color: theme.colorScheme.onSurfaceVariant),
                  textAlign: TextAlign.center,
                ),
              ),
            ],
            if (action != null) ...[const SizedBox(height: 24), action!],
          ],
        ),
      ),
    );
  }
}

// Pull-to-refresh list, centred and width-limited so tablets and landscape phones read well.
class RefreshList extends StatelessWidget {
  const RefreshList({super.key, required this.onRefresh, required this.children, this.bottomPadding = 32});
  final Future<void> Function() onRefresh;
  final List<Widget> children;
  final double bottomPadding;

  @override
  Widget build(BuildContext context) => RefreshIndicator(
    onRefresh: onRefresh,
    child: ListView(
      physics: const AlwaysScrollableScrollPhysics(),
      padding: EdgeInsets.fromLTRB(16, 8, 16, bottomPadding),
      children: [
        for (final child in children)
          // Full width on phones, a 760 px column on wider screens; children stay left-aligned.
          Center(child: SizedBox(width: 760, child: child)),
      ],
    ),
  );
}

// A section label sits closer to its own content (8) than to the section above (24).
class SectionTitle extends StatelessWidget {
  const SectionTitle(this.text, {super.key, this.trailing});
  final String text;
  final Widget? trailing;

  @override
  Widget build(BuildContext context) => Padding(
    padding: const EdgeInsets.fromLTRB(4, 24, 4, 8),
    child: Row(
      children: [
        Expanded(child: Text(text, style: Theme.of(context).textTheme.titleMedium)),
        ?trailing,
      ],
    ),
  );
}

// Rows in one card, split by hairlines, so a list reads as one block.
class GroupCard extends StatelessWidget {
  const GroupCard({super.key, required this.children});
  final List<Widget> children;

  @override
  Widget build(BuildContext context) => Card(
    clipBehavior: Clip.antiAlias,
    child: Column(
      children: [
        for (var i = 0; i < children.length; i++) ...[if (i > 0) const Divider(indent: 16), children[i]],
      ],
    ),
  );
}

class Stat {
  const Stat(this.label, this.value);
  final String label;
  final String value;
}

// Key figures in one card: a label and a number each, no icons.
class StatStrip extends StatelessWidget {
  const StatStrip(this.stats, {super.key});
  final List<Stat> stats;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Card(
      child: IntrinsicHeight(
        child: Row(
          children: [
            for (var i = 0; i < stats.length; i++) ...[
              if (i > 0) const VerticalDivider(width: 1),
              Expanded(
                child: Padding(
                  padding: const EdgeInsets.fromLTRB(16, 16, 12, 16),
                  child: Column(
                    crossAxisAlignment: CrossAxisAlignment.start,
                    children: [
                      Text(
                        stats[i].label,
                        style: theme.textTheme.bodySmall?.copyWith(fontSize: 13, color: theme.colorScheme.onSurfaceVariant),
                      ),
                      const SizedBox(height: 4),
                      FittedBox(
                        fit: BoxFit.scaleDown,
                        alignment: Alignment.centerLeft,
                        child: Text(stats[i].value, style: mono(context, size: 24, weight: FontWeight.w500)),
                      ),
                    ],
                  ),
                ),
              ),
            ],
          ],
        ),
      ),
    );
  }
}

// Status as a small dot and a word. The accent dot marks the one thing that is live.
class StatusLabel extends StatelessWidget {
  const StatusLabel(this.status, {super.key});
  final String status;

  @override
  Widget build(BuildContext context) {
    final scheme = Theme.of(context).colorScheme;
    final positive = scheme.brightness == Brightness.dark ? const Color(0xFF4CC38A) : const Color(0xFF16A34A);
    final (label, dot) = switch (status) {
      'Completed' => ('Done', positive),
      'InProgress' => ('In progress', scheme.primary),
      'Succeeded' => ('Succeeded', positive),
      'Failed' => ('Failed', scheme.error),
      'NoChange' => ('No change', scheme.outline),
      'Running' || 'Queued' => (status, scheme.primary),
      _ => (status == 'NotStarted' ? 'Not started' : status, scheme.outline),
    };
    return Row(
      mainAxisSize: MainAxisSize.min,
      children: [
        Container(
          width: 8,
          height: 8,
          decoration: BoxDecoration(color: dot, shape: BoxShape.circle),
        ),
        const SizedBox(width: 8),
        Text(label, style: TextStyle(fontSize: 13, color: scheme.onSurfaceVariant)),
      ],
    );
  }
}

// The signature: the plates to load on each side of a 20 kg bar, in competition colours.
class PlateStrip extends StatelessWidget {
  const PlateStrip(this.kg, {super.key, this.showLabel = true});
  final num? kg;
  final bool showLabel;

  static final _plates = <double, (Color, double)>{
    25.0: (Color(0xFFD7262B), 28.0),
    20.0: (Color(0xFF1F5FBF), 28.0),
    15.0: (Color(0xFFE8B416), 24.0),
    10.0: (Color(0xFF2E8B57), 20.0),
    5.0: (Color(0xFFF2F2F2), 16.0),
    2.5: (Color(0xFF2B2B2E), 14.0),
    1.25: (Color(0xFFB8B8BC), 12.0),
    0.5: (Color(0xFFB8B8BC), 10.0),
    0.25: (Color(0xFFB8B8BC), 8.0),
  };

  @override
  Widget build(BuildContext context) {
    final plates = platesPerSide(kg);
    if (plates == null) return const SizedBox.shrink();
    final scheme = Theme.of(context).colorScheme;
    final edge = scheme.onSurface.withValues(alpha: 0.18);
    final perSide = (kg! - 20) / 2;
    return Semantics(
      label: plates.isEmpty ? 'Empty bar' : '${_kg(perSide)} kilograms each side: ${plates.map(_kg).join(', ')}',
      child: ExcludeSemantics(
        child: Row(
          mainAxisSize: MainAxisSize.min,
          children: [
            // Sleeve end, then the plates from the collar outwards.
            Container(width: 6, height: 4, color: scheme.outline),
            for (final p in plates)
              Container(
                width: p >= 10 ? 8 : 5,
                height: _plates[p]!.$2,
                margin: const EdgeInsets.only(left: 2),
                decoration: BoxDecoration(
                  color: _plates[p]!.$1,
                  borderRadius: BorderRadius.circular(1.5),
                  border: Border.all(color: edge, width: 0.5),
                ),
              ),
            Container(width: plates.isEmpty ? 16 : 8, height: 4, margin: const EdgeInsets.only(left: 2), color: scheme.outline),
            if (showLabel) ...[
              const SizedBox(width: 8),
              Text(
                plates.isEmpty ? 'bar' : '${_kg(perSide)} a side',
                style: mono(context, size: 12, color: scheme.onSurfaceVariant),
              ),
            ],
          ],
        ),
      ),
    );
  }

  static String _kg(num v) => v == v.roundToDouble() ? '${v.toInt()}' : '$v';
}
void showError(BuildContext context, Object error) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(
      SnackBar(
        content: Text('$error'),
        backgroundColor: Theme.of(context).colorScheme.error,
        behavior: SnackBarBehavior.floating,
      ),
    );
}

void showInfo(BuildContext context, String message) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message), behavior: SnackBarBehavior.floating));
}

// Bottom navigation on phones, a side rail on wide screens.
class AdaptiveNav extends StatefulWidget {
  const AdaptiveNav({super.key, required this.destinations, required this.pages, required this.titles, this.actions});
  final List<NavigationDestination> destinations;
  final List<Widget> pages;
  final List<String> titles;
  final List<Widget>? actions;

  @override
  State<AdaptiveNav> createState() => _AdaptiveNavState();
}

class _AdaptiveNavState extends State<AdaptiveNav> {
  int _index = 0;

  @override
  Widget build(BuildContext context) {
    final wide = MediaQuery.sizeOf(context).width >= 700;
    // IndexedStack keeps each tab's scroll position and loaded data.
    final body = IndexedStack(index: _index, children: widget.pages);
    return Scaffold(
      appBar: AppBar(title: Text(widget.titles[_index]), actions: widget.actions),
      body: wide
          ? Row(
              children: [
                NavigationRail(
                  selectedIndex: _index,
                  labelType: NavigationRailLabelType.all,
                  onDestinationSelected: (i) => setState(() => _index = i),
                  destinations: [
                    for (final d in widget.destinations)
                      NavigationRailDestination(icon: d.icon, selectedIcon: d.selectedIcon, label: Text(d.label)),
                  ],
                ),
                const VerticalDivider(width: 1),
                Expanded(child: body),
              ],
            )
          : body,
      bottomNavigationBar: wide
          ? null
          : DecoratedBox(
              decoration: BoxDecoration(
                border: Border(top: BorderSide(color: Theme.of(context).colorScheme.outlineVariant)),
              ),
              child: NavigationBar(
                selectedIndex: _index,
                onDestinationSelected: (i) => setState(() => _index = i),
                destinations: widget.destinations,
              ),
            ),
    );
  }
}
