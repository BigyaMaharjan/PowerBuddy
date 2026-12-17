import 'package:flutter_test/flutter_test.dart';
import 'package:material_ui/material_ui.dart';
import 'package:power_buddy/main.dart';

void main() {
  testWidgets('signed out shows sign-in and validates empty fields', (tester) async {
    await tester.pumpWidget(const PowerBuddyApp());
    expect(find.text('Power Buddy'), findsOneWidget);

    await tester.tap(find.widgetWithText(FilledButton, 'Sign in'));
    await tester.pump();
    expect(find.text('Enter your email'), findsOneWidget);
    expect(find.text('Enter your password'), findsOneWidget);
  });

  testWidgets('sign-in fits a small phone without overflow', (tester) async {
    tester.view.physicalSize = const Size(320, 568);
    tester.view.devicePixelRatio = 1;
    addTearDown(tester.view.reset);
    await tester.pumpWidget(const PowerBuddyApp());
    await tester.pumpAndSettle();
    expect(tester.takeException(), isNull);
  });
}
