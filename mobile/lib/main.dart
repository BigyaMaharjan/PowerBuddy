import 'package:material_ui/material_ui.dart';

import 'api.dart';
import 'screens/athlete_home.dart';
import 'screens/coach_home.dart';
import 'screens/login.dart';

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  await api.restore();
  runApp(const PowerBuddyApp());
}

// Graphite neutrals for every surface; competition-plate red is the one accent.
ThemeData _theme(Brightness brightness) {
  final dark = brightness == Brightness.dark;
  final ink = dark ? const Color(0xFFEDEDED) : const Color(0xFF171717);
  final scheme = ColorScheme(
    brightness: brightness,
    primary: dark ? const Color(0xFFCF3A3E) : const Color(0xFFC4262E),
    onPrimary: Colors.white,
    primaryContainer: dark ? const Color(0xFF232325) : const Color(0xFFF4F4F5),
    onPrimaryContainer: ink,
    secondary: dark ? const Color(0xFFA1A1A6) : const Color(0xFF525252),
    onSecondary: dark ? const Color(0xFF141415) : Colors.white,
    secondaryContainer: dark ? const Color(0xFF2A2A2D) : const Color(0xFFE9E9EB),
    onSecondaryContainer: ink,
    tertiary: dark ? const Color(0xFFA1A1A6) : const Color(0xFF525252),
    onTertiary: dark ? const Color(0xFF141415) : Colors.white,
    tertiaryContainer: dark ? const Color(0xFF232325) : const Color(0xFFF4F4F5),
    onTertiaryContainer: ink,
    error: dark ? const Color(0xFFE5484D) : const Color(0xFFDC2626),
    onError: Colors.white,
    errorContainer: dark ? const Color(0xFF3A1D1F) : const Color(0xFFFDECEC),
    onErrorContainer: dark ? const Color(0xFFFFB4B4) : const Color(0xFF7F1D1D),
    surface: dark ? const Color(0xFF141415) : const Color(0xFFFAFAFA),
    onSurface: ink,
    onSurfaceVariant: dark ? const Color(0xFFA1A1A6) : const Color(0xFF525252),
    surfaceContainerLowest: dark ? const Color(0xFF0F0F10) : Colors.white,
    surfaceContainerLow: dark ? const Color(0xFF19191B) : Colors.white,
    surfaceContainer: dark ? const Color(0xFF1E1E20) : const Color(0xFFF4F4F5),
    surfaceContainerHigh: dark ? const Color(0xFF232325) : const Color(0xFFEFEFF0),
    surfaceContainerHighest: dark ? const Color(0xFF2A2A2D) : const Color(0xFFE9E9EB),
    outline: dark ? const Color(0xFF85858B) : const Color(0xFF737373),
    outlineVariant: ink.withValues(alpha: 0.08),
    inverseSurface: ink,
    onInverseSurface: dark ? const Color(0xFF141415) : const Color(0xFFFAFAFA),
    shadow: Colors.black,
    surfaceTint: Colors.transparent,
  );
  const sans = 'IBMPlexSans';
  final base = ThemeData(brightness: brightness, fontFamily: sans).textTheme;
  // Hierarchy from size and colour; weights stay at 400 to 600.
  final text = base.copyWith(
    headlineMedium: base.headlineMedium?.copyWith(fontSize: 28, height: 1.15, fontWeight: FontWeight.w500),
    headlineSmall: base.headlineSmall?.copyWith(fontSize: 24, height: 1.2, fontWeight: FontWeight.w500),
    titleLarge: base.titleLarge?.copyWith(fontSize: 20, fontWeight: FontWeight.w500),
    titleMedium: base.titleMedium?.copyWith(fontSize: 16, fontWeight: FontWeight.w500),
    labelLarge: base.labelLarge?.copyWith(fontSize: 15, fontWeight: FontWeight.w500),
  ).apply(bodyColor: ink, displayColor: ink);
  final hairline = BorderSide(color: scheme.outlineVariant);
  return ThemeData(
    colorScheme: scheme,
    useMaterial3: true,
    fontFamily: sans,
    textTheme: text,
    scaffoldBackgroundColor: scheme.surface,
    dividerTheme: DividerThemeData(color: scheme.outlineVariant, space: 1, thickness: 1),
    appBarTheme: AppBarTheme(
      centerTitle: false,
      backgroundColor: scheme.surface,
      surfaceTintColor: Colors.transparent,
      scrolledUnderElevation: 0,
      titleTextStyle: text.titleLarge,
    ),
    cardTheme: CardThemeData(
      elevation: 0,
      color: scheme.surfaceContainerLow,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16), side: hairline),
      margin: const EdgeInsets.symmetric(vertical: 4),
    ),
    listTileTheme: ListTileThemeData(
      contentPadding: const EdgeInsets.symmetric(horizontal: 16),
      titleTextStyle: text.bodyLarge?.copyWith(fontSize: 16, fontWeight: FontWeight.w500),
      subtitleTextStyle: text.bodyMedium?.copyWith(fontSize: 14, color: scheme.onSurfaceVariant),
      iconColor: scheme.onSurfaceVariant,
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: scheme.surfaceContainer,
      border: OutlineInputBorder(borderRadius: BorderRadius.circular(10), borderSide: BorderSide.none),
      focusedBorder: OutlineInputBorder(
        borderRadius: BorderRadius.circular(10),
        borderSide: BorderSide(color: ink, width: 1.5),
      ),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size(64, 48),
        padding: const EdgeInsets.symmetric(horizontal: 20),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
        textStyle: const TextStyle(fontFamily: sans, fontSize: 16, fontWeight: FontWeight.w500),
      ),
    ),
    textButtonTheme: TextButtonThemeData(
      style: TextButton.styleFrom(
        foregroundColor: ink,
        textStyle: const TextStyle(fontFamily: sans, fontSize: 15, fontWeight: FontWeight.w500),
      ),
    ),
    floatingActionButtonTheme: FloatingActionButtonThemeData(
      backgroundColor: scheme.primary,
      foregroundColor: scheme.onPrimary,
      elevation: 0,
      highlightElevation: 0,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(12)),
      extendedTextStyle: const TextStyle(fontFamily: sans, fontSize: 16, fontWeight: FontWeight.w500),
    ),
    chipTheme: ChipThemeData(
      backgroundColor: scheme.surfaceContainerLow,
      side: hairline,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(8)),
    ),
    segmentedButtonTheme: SegmentedButtonThemeData(
      style: SegmentedButton.styleFrom(
        selectedBackgroundColor: scheme.surfaceContainerHighest,
        selectedForegroundColor: ink,
        foregroundColor: scheme.onSurfaceVariant,
        side: BorderSide(color: ink.withValues(alpha: 0.12)),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10)),
        textStyle: const TextStyle(fontFamily: sans, fontSize: 15, fontWeight: FontWeight.w500),
      ),
    ),
    navigationBarTheme: NavigationBarThemeData(
      backgroundColor: scheme.surface,
      surfaceTintColor: Colors.transparent,
      indicatorColor: scheme.surfaceContainerHighest,
      height: 68,
      labelTextStyle: WidgetStatePropertyAll(text.labelMedium?.copyWith(fontSize: 12, fontWeight: FontWeight.w500)),
    ),
    navigationRailTheme: NavigationRailThemeData(
      backgroundColor: scheme.surface,
      indicatorColor: scheme.surfaceContainerHighest,
    ),
    tabBarTheme: TabBarThemeData(
      labelColor: ink,
      unselectedLabelColor: scheme.onSurfaceVariant,
      indicatorColor: scheme.primary,
      dividerColor: scheme.outlineVariant,
      labelStyle: const TextStyle(fontFamily: sans, fontSize: 14, fontWeight: FontWeight.w500),
    ),
    progressIndicatorTheme: ProgressIndicatorThemeData(
      color: scheme.primary,
      linearTrackColor: scheme.surfaceContainerHighest,
      circularTrackColor: Colors.transparent,
    ),
    dialogTheme: DialogThemeData(
      backgroundColor: scheme.surfaceContainerLow,
      surfaceTintColor: Colors.transparent,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
    ),
    bottomSheetTheme: BottomSheetThemeData(
      backgroundColor: scheme.surfaceContainerLow,
      surfaceTintColor: Colors.transparent,
    ),
    popupMenuTheme: PopupMenuThemeData(color: scheme.surfaceContainerLow, surfaceTintColor: Colors.transparent),
    snackBarTheme: SnackBarThemeData(shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(10))),
  );
}
class PowerBuddyApp extends StatelessWidget {
  const PowerBuddyApp({super.key});

  @override
  Widget build(BuildContext context) => MaterialApp(
    title: 'Power Buddy',
    debugShowCheckedModeBanner: false,
    theme: _theme(Brightness.light),
    darkTheme: _theme(Brightness.dark),
    // Rebuilds from the root on sign-in, sign-out and expired sessions, which also clears pushed screens.
    home: ValueListenableBuilder(
      valueListenable: api.me,
      builder: (context, me, _) {
        final Widget page;
        if (me == null) {
          page = const LoginScreen();
        } else if (api.hasRole('Coach')) {
          page = const CoachHome();
        } else if (api.hasRole('Athlete')) {
          page = const AthleteHome();
        } else {
          page = const NoRoleScreen();
        }
        return AnimatedSwitcher(duration: const Duration(milliseconds: 300), child: page);
      },
    ),
  );
}

class NoRoleScreen extends StatelessWidget {
  const NoRoleScreen({super.key});

  @override
  Widget build(BuildContext context) => Scaffold(
    body: Center(
      child: Column(
        mainAxisSize: MainAxisSize.min,
        children: [
          const Text('This account has no coach or athlete role.'),
          const SizedBox(height: 16),
          FilledButton(onPressed: api.logout, child: const Text('Sign out')),
        ],
      ),
    ),
  );
}

// Shared app-bar menu: who is signed in, and sign out.
class AccountButton extends StatelessWidget {
  const AccountButton({super.key});

  @override
  Widget build(BuildContext context) {
    final me = api.me.value;
    final name = (me?['displayName'] as String?) ?? '';
    return PopupMenuButton<void>(
      tooltip: 'Account',
      icon: CircleAvatar(
        radius: 16,
        child: Text(name.isEmpty ? '?' : name[0].toUpperCase(), style: const TextStyle(fontSize: 14, fontWeight: FontWeight.w500)),
      ),
      itemBuilder: (_) => [
        PopupMenuItem(
          enabled: false,
          child: ListTile(title: Text(name), subtitle: Text('${me?['email'] ?? ''}')),
        ),
        PopupMenuItem(
          onTap: api.logout,
          child: const ListTile(leading: Icon(Icons.logout), title: Text('Sign out')),
        ),
      ],
    );
  }
}
