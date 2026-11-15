import 'dart:convert';
import 'dart:async';
import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:latlong2/latlong.dart';
import 'package:redepatas/auth/auth_controller.dart';
import 'package:redepatas/auth/auth_service.dart';
import 'package:redepatas/auth/session_store.dart';
import 'package:redepatas/data/api_redepatas_repository.dart';
import 'package:redepatas/domain/models.dart';

void main() {
  test('acompanhamento e manutenção persistem, falhas não alteram o estado e logout limpa dados', () async {
    final auth = AuthController(MockAuthService(MemorySessionStore()));
    await auth.signIn(MockAuthService.demoEmail, MockAuthService.demoPassword);
    addTearDown(auth.dispose);
    var following = false;
    var status = 'ativo';
    var fail = false;
    final records = <Map<String, dynamic>>[];
    final client = MockClient((request) async {
      final path = request.url.path;
      if (path == '/api/avistamentos') return http.Response('[]', 200);
      if (path == '/api/pontos') {
        return http.Response(
          jsonEncode([
            {
              'id': 'p1',
              'name': 'Praça',
              'description': 'Ponto de apoio',
              'latitude': -25.4,
              'longitude': -49.2,
              'resources': ['water'],
              'status': status,
              'animalCount': 2,
              'updatedAt': '2026-11-06T12:00:00Z',
            },
          ]),
          200,
        );
      }
      expect(request.headers['Authorization'], startsWith('Bearer demo.'));
      if (fail) return http.Response('', 500);
      if (path == '/api/me/followed-points') {
        return http.Response(jsonEncode(following ? ['p1'] : []), 200);
      }
      if (path == '/api/manutencoes') {
        return http.Response(jsonEncode(records), 200);
      }
      if (path.endsWith('/maintenance')) {
        status =
            (jsonDecode(request.body) as Map<String, dynamic>)['status']
                as String;
        records.add({
          'id': 'm1',
          'pointId': 'p1',
          'action': 'Falta água',
          'author': 'Ana',
          'date': '2026-11-06T13:00:00Z',
        });
        return http.Response(
          jsonEncode({
            'status': status,
            'updatedAt': '2026-11-06T13:00:00Z',
            'maintenance': records.single,
          }),
          200,
        );
      }
      following = request.method == 'PUT';
      return http.Response('', 204);
    });
    final repository = ApiRedePatasRepository(
      baseUrl: 'https://example.test',
      auth: auth,
      client: client,
    );
    addTearDown(repository.dispose);
    await repository.load();
    expect(repository.maintenance, isEmpty);
    await repository.toggleFollowing('p1');
    await repository.updateStatus('p1', PointStatus.needsWater, 'ignored');
    await repository.load();
    expect(repository.points.single.following, isTrue);
    expect(repository.points.single.status, PointStatus.needsWater);
    expect(repository.maintenance.single.author, 'Ana');
    fail = true;
    await expectLater(repository.toggleFollowing('p1'), throwsException);
    expect(repository.points.single.following, isTrue);
    await expectLater(
      repository.updateStatus('p1', PointStatus.supplied, ''),
      throwsException,
    );
    expect(repository.points.single.status, PointStatus.needsWater);
    fail = false;
    await repository.toggleFollowing('p1');
    expect(repository.points.single.following, isFalse);
    await auth.signOut();
    expect(repository.points, isEmpty);
    expect(repository.maintenance, isEmpty);
  });
  test(
    'cadastro envia o ponto autenticado e usa o ID gerado pela API',
    () async {
      final auth = AuthController(MockAuthService(MemorySessionStore()));
      await auth.signIn(
        MockAuthService.demoEmail,
        MockAuthService.demoPassword,
      );
      addTearDown(auth.dispose);
      final calls = <String>[];
      final client = MockClient((request) async {
        calls.add('${request.method} ${request.url.path}');
        if (request.method == 'GET') return http.Response('[]', 200);
        expect(request.headers['Authorization'], startsWith('Bearer demo.'));
        final body = jsonDecode(request.body) as Map<String, dynamic>;
        expect(body['name'], 'Ponto Central');
        expect(body['resources'], ['water', 'food']);
        expect(body['photoBase64'], base64Encode([1, 2, 3]));
        return http.Response(
          jsonEncode({
            'id': 'server-id',
            'name': body['name'],
            'description': body['description'],
            'latitude': body['latitude'],
            'longitude': body['longitude'],
            'address': body['address'],
            'schedule': body['schedule'],
            'maintainer': body['maintainer'],
            'animalCount': body['animalCount'],
            'resources': body['resources'],
            'status': 'ativo',
            'updatedAt': '2026-11-03T12:00:00Z',
            'photoUrl': '/uploads/pontos/photo.jpg',
          }),
          201,
        );
      });
      final repository = ApiRedePatasRepository(
        baseUrl: 'https://example.test',
        auth: auth,
        client: client,
      );
      addTearDown(repository.dispose);
      await repository.load();
      await repository.addPoint(
        SupportPoint(
          id: 'temporary-id',
          name: 'Ponto Central',
          description: 'Água e ração',
          position: const LatLng(-25.43, -49.27),
          resources: {Resource.water, Resource.food},
          status: PointStatus.supplied,
          address: 'Praça',
          maintainer: 'Comunidade',
          schedule: 'Diário',
          animalCount: 3,
          updatedAt: DateTime.now(),
          photoBytes: Uint8List.fromList([1, 2, 3]),
        ),
      );
      expect(calls, [
        'GET /api/pontos',
        'GET /api/avistamentos',
        'GET /api/me/followed-points',
        'GET /api/manutencoes',
        'POST /api/pontos',
      ]);
      expect(repository.points.single.id, 'server-id');
      expect(
        repository.points.single.photoUrl,
        'https://example.test/uploads/pontos/photo.jpg',
      );
    },
  );
  test('avistamento com foto é recuperado em outro repositório; erros não inserem registros', () async {
    final auth = AuthController(MockAuthService(MemorySessionStore()));
    await auth.signIn(MockAuthService.demoEmail, MockAuthService.demoPassword);
    addTearDown(auth.dispose);
    final saved = <Map<String, dynamic>>[];
    var fail = false;
    Future<http.Response> handle(http.Request request) async {
      if (request.url.path != '/api/avistamentos') {
        return http.Response('[]', 200);
      }
      if (fail) return http.Response('{"message":"Falha de teste"}', 400);
      if (request.method == 'GET') return http.Response(jsonEncode(saved), 200);
      expect(request.headers['Authorization'], startsWith('Bearer demo.'));
      final body = jsonDecode(request.body) as Map<String, dynamic>;
      expect(body['photoBase64'], base64Encode([1, 2, 3]));
      expect(body['lastSeen'], '2026-11-10T15:30:00.000Z');
      expect(body.containsKey('id'), isFalse);
      saved.add({
        ...body,
        'id': 'sighting-id',
        'photoUrl': '/uploads/avistamentos/test.png',
      });
      return http.Response(jsonEncode(saved.last), 201);
    }

    final first = ApiRedePatasRepository(
      baseUrl: 'https://example.test',
      auth: auth,
      client: MockClient(handle),
    );
    addTearDown(first.dispose);
    expect(first.animals, isEmpty);
    final draft = StreetAnimal(
      id: 'temporary',
      name: 'Cão caramelo',
      description: 'Sem coleira',
      position: const LatLng(-25.4, -49.2),
      lastSeen: DateTime.utc(2026, 11, 10, 15, 30),
      photoBytes: Uint8List.fromList([1, 2, 3]),
    );
    fail = true;
    await expectLater(first.addAnimal(draft), throwsException);
    expect(first.animals, isEmpty);
    fail = false;
    await first.addAnimal(draft);
    expect(first.animals.single.id, 'sighting-id');
    expect(first.animals.single.photoBytes, isNull);
    final reopened = ApiRedePatasRepository(
      baseUrl: 'https://example.test',
      auth: auth,
      client: MockClient(handle),
    );
    addTearDown(reopened.dispose);
    await reopened.load();
    expect(reopened.animals.single.name, draft.name);
    expect(reopened.animals.single.position.latitude, -25.4);
    expect(reopened.animals.single.lastSeen.toUtc(), draft.lastSeen);
    expect(
      reopened.animals.single.photoUrl,
      'https://example.test/uploads/avistamentos/test.png',
    );
    fail = true;
    await expectLater(reopened.load(), throwsException);
    expect(reopened.animals.single.id, 'sighting-id');
    await auth.signOut();
    expect(first.animals, isEmpty);
    expect(reopened.animals, isEmpty);
  });

  test('resposta de avistamentos após logout não repõe os dados', () async {
    final auth = AuthController(MockAuthService(MemorySessionStore()));
    await auth.signIn(MockAuthService.demoEmail, MockAuthService.demoPassword);
    addTearDown(auth.dispose);
    final response = Completer<http.Response>();
    final requested = Completer<void>();
    final repository = ApiRedePatasRepository(
      baseUrl: 'https://example.test',
      auth: auth,
      client: MockClient((request) async {
        if (request.url.path == '/api/avistamentos') {
          requested.complete();
          return response.future;
        }
        return http.Response('[]', 200);
      }),
    );
    addTearDown(repository.dispose);
    final loading = repository.load();
    await requested.future;
    await auth.signOut();
    response.complete(
      http.Response(
        jsonEncode([
          {
            'id': 'late',
            'name': 'Animal',
            'description': 'Descrição',
            'latitude': 0,
            'longitude': 0,
            'lastSeen': '2026-11-10T12:00:00Z',
          },
        ]),
        200,
      ),
    );
    await loading;
    expect(repository.animals, isEmpty);
  });
}
