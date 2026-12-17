import 'dart:async';
import 'dart:convert';
import 'dart:io';

import 'package:flutter/foundation.dart';
import 'package:flutter_secure_storage/flutter_secure_storage.dart';

typedef Json = Map<String, dynamic>;

class ApiException implements Exception {
  ApiException(this.status, this.message);
  final int status;
  final String message;
  @override
  String toString() => message;
}

// Talks to the Power Buddy API with its cookie session and antiforgery token, like the browser did.
class Api {
  // Android emulator's address for the PC. A real phone needs the PC's LAN address, set on the sign-in screen.
  static const defaultBaseUrl = 'http://10.0.2.2:5038';
  static const _storage = FlutterSecureStorage();

  String baseUrl = defaultBaseUrl;
  final _client = HttpClient()..connectionTimeout = const Duration(seconds: 10);
  final Map<String, String> _cookies = {};
  String? _csrf;

  // The signed-in user, or null. The app shows the sign-in screen whenever this is null.
  final me = ValueNotifier<Json?>(null);

  bool hasRole(String role) => (me.value?['roles'] as List? ?? const []).contains(role);

  Future<void> restore() async {
    baseUrl = await _storage.read(key: 'baseUrl') ?? defaultBaseUrl;
    final saved = await _storage.read(key: 'cookies');
    if (saved != null) _cookies.addAll(Map<String, String>.from(jsonDecode(saved) as Map));
    if (_cookies.isEmpty) return;
    try {
      me.value = await get('/api/me') as Json;
    } catch (_) {
      // Expired or unreachable: start at sign-in.
    }
  }

  Future<void> login(String server, String email, String password) async {
    final url = server.trim().replaceAll(RegExp(r'/+$'), '');
    if (url != baseUrl) {
      baseUrl = url;
      _cookies.clear();
      _csrf = null;
    }
    await _storage.write(key: 'baseUrl', value: baseUrl);
    final user = await post('/api/auth/login', body: {'email': email.trim(), 'password': password}) as Json;
    _csrf = null; // the token is bound to the user, so fetch a new one after sign-in
    me.value = user;
  }

  Future<void> logout() async {
    try {
      await post('/api/auth/logout');
    } catch (_) {
      // Sign out locally even when the server cannot be reached.
    }
    _cookies.clear();
    _csrf = null;
    await _storage.delete(key: 'cookies');
    me.value = null;
  }

  Future<dynamic> get(String path, [Map<String, String>? query]) => _send('GET', path, query: query);
  Future<dynamic> post(String path, {Object? body, Map<String, String>? query}) =>
      _send('POST', path, body: body, query: query);
  Future<dynamic> put(String path, {Object? body}) => _send('PUT', path, body: body);

  Future<dynamic> _send(String method, String path, {Object? body, Map<String, String>? query}) async {
    final unsafe = method != 'GET';
    if (unsafe && _csrf == null) _csrf = (await get('/api/auth/csrf') as Json)['token'] as String;

    final uri = Uri.parse('$baseUrl$path').replace(queryParameters: query);
    final HttpClientResponse res;
    final String text;
    try {
      final req = await _client.openUrl(method, uri);
      if (_cookies.isNotEmpty) {
        req.headers.set(HttpHeaders.cookieHeader, _cookies.entries.map((e) => '${e.key}=${e.value}').join('; '));
      }
      if (unsafe) req.headers.set('X-CSRF-TOKEN', _csrf!);
      if (body != null) {
        req.headers.contentType = ContentType.json;
        req.write(jsonEncode(body));
      }
      res = await req.close().timeout(const Duration(seconds: 30));
      text = await res.transform(utf8.decoder).join();
    } on SocketException {
      throw ApiException(0, 'Cannot reach the server at $baseUrl.');
    } on TimeoutException {
      throw ApiException(0, 'The server took too long to answer.');
    } on HandshakeException {
      throw ApiException(0, 'Secure connection to $baseUrl failed.');
    }

    if (res.cookies.isNotEmpty) await _keepCookies(res.cookies);

    if (res.statusCode == 401 && path != '/api/auth/login') {
      me.value = null;
      throw ApiException(401, 'Your session has ended. Please sign in again.');
    }
    if (res.statusCode >= 400) throw ApiException(res.statusCode, _problem(res.statusCode, text));
    return text.isEmpty ? null : jsonDecode(text);
  }

  Future<void> _keepCookies(List<Cookie> cookies) async {
    final now = DateTime.now();
    for (final c in cookies) {
      final expired = c.value.isEmpty || (c.expires?.isBefore(now) ?? false) || c.maxAge == 0;
      expired ? _cookies.remove(c.name) : _cookies[c.name] = c.value;
    }
    await _storage.write(key: 'cookies', value: jsonEncode(_cookies));
  }

  // ProblemDetails from the API: prefer field errors, then detail, then title.
  static String _problem(int status, String text) {
    try {
      final json = jsonDecode(text) as Json;
      final errors = json['errors'];
      if (errors is Map && errors.isNotEmpty) {
        return errors.values.expand((v) => v is List ? v : [v]).join('\n');
      }
      final message = json['detail'] ?? json['title'];
      if (message is String && message.isNotEmpty) return message;
    } catch (_) {}
    return switch (status) {
      401 => 'Wrong email or password.',
      403 => 'You do not have access to this.',
      404 => 'Not found.',
      409 => 'This conflicts with the current state. Refresh and try again.',
      _ => 'Something went wrong ($status).',
    };
  }
}

// Not final so tests can put a fake in its place.
Api api = Api();
