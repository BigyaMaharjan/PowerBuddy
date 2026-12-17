import 'package:flutter/foundation.dart';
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

const _seed = Color(0xFFFF5A1F);

ThemeData _theme(Brightness brightness) {
  final scheme = ColorScheme.fromSeed(
    seedColor: _seed,
    brightness: brightness,
    dynamicSchemeVariant: DynamicSchemeVariant.vibrant,
  );
  // Button labels extend the platform's label style, so they keep its font family.
  final label = Typography.material2021(platform: defaultTargetPlatform).black.labelLarge!;
  return ThemeData(
    colorScheme: scheme,
    useMaterial3: true,
    scaffoldBackgroundColor: scheme.surface,
    appBarTheme: AppBarTheme(centerTitle: false, backgroundColor: scheme.surface, scrolledUnderElevation: 2),
    cardTheme: CardThemeData(
      elevation: 0,
      color: scheme.surfaceContainerLow,
      shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(20)),
      margin: const EdgeInsets.symmetric(vertical: 6),
    ),
    inputDecorationTheme: InputDecorationTheme(
      filled: true,
      fillColor: scheme.surfaceContainerHighest.withValues(alpha: 0.5),
      border: OutlineInputBorder(borderRadius: BorderRadius.circular(14), borderSide: BorderSide.none),
    ),
    filledButtonTheme: FilledButtonThemeData(
      style: FilledButton.styleFrom(
        minimumSize: const Size(64, 52),
        shape: RoundedRectangleBorder(borderRadius: BorderRadius.circular(16)),
        textStyle: label.copyWith(fontWeight: FontWeight.w700, fontSize: 16),
      ),
    ),
    navigationBarTheme: NavigationBarThemeData(indicatorColor: scheme.primaryContainer),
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
        child: Text(name.isEmpty ? '?' : name[0].toUpperCase(), style: const TextStyle(fontWeight: FontWeight.w700)),
      ),
      itemBuilder: (_) => [
        PopupMenuItem(
          enabled: false,
          child: ListTile(title: Text(name), subtitle: Text('${me?['email'] ?? ''}')),
        ),
        PopupMenuItem(
          onTap: api.logout,
          child: const ListTile(leading: Icon(Icons.logout_rounded), title: Text('Sign out')),
        ),
      ],
    );
  }
}
