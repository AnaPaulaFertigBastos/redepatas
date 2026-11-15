import 'dart:async';

import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:latlong2/latlong.dart';
import 'package:redepatas/data/repository.dart';
import 'package:redepatas/domain/models.dart';
import 'package:redepatas/ui/entry_sheet.dart';

class PendingRepository extends MockRedePatasRepository {
  int calls = 0;
  StreetAnimal? submitted;
  Completer<void> completion = Completer<void>();

  @override
  Future<void> addAnimal(StreetAnimal animal) {
    calls++;
    submitted = animal;
    return completion.future;
  }
}

void main() {
  testWidgets(
    'avistamento mantém formulário em erro e bloqueia envio duplicado',
    (tester) async {
      final repository = PendingRepository();
      addTearDown(repository.dispose);
      await tester.pumpWidget(
        MaterialApp(
          home: Scaffold(
            body: Builder(
              builder: (context) => TextButton(
                onPressed: () => showEntrySheet(
                  context,
                  repository,
                  const LatLng(-25.4, -49.2),
                ),
                child: const Text('Abrir cadastro'),
              ),
            ),
          ),
        ),
      );
      await tester.tap(find.text('Abrir cadastro'));
      await tester.pumpAndSettle();
      await tester.tap(find.text('Animal'));
      await tester.pumpAndSettle();
      await tester.enterText(find.byType(TextFormField).at(0), 'Cão caramelo');
      await tester.enterText(
        find.byType(TextFormField).at(1),
        'Sem coleira, próximo da praça',
      );
      await tester.tap(find.text('Registrar avistamento'));
      await tester.pump();
      expect(repository.calls, 1);
      expect(repository.submitted!.position.latitude, -25.4);
      expect(repository.submitted!.lastSeen.isAfter(DateTime.now()), isFalse);
      expect(find.text('Salvando...'), findsOneWidget);
      await tester.tap(find.text('Salvando...'));
      await tester.pump();
      expect(repository.calls, 1);
      repository.completion.completeError(Exception('Sem conexão'));
      await tester.pumpAndSettle();
      expect(find.text('Cão caramelo'), findsOneWidget);
      expect(find.textContaining('Não foi possível salvar'), findsOneWidget);
      expect(find.byType(EntrySheet), findsOneWidget);
      repository.completion = Completer<void>();
      await tester.tap(find.text('Registrar avistamento'));
      await tester.pump();
      expect(repository.calls, 2);
      repository.completion.complete();
      await tester.pumpAndSettle();
      expect(find.byType(EntrySheet), findsNothing);
      expect(find.text('Avistamento registrado no mapa.'), findsOneWidget);
    },
  );
}
