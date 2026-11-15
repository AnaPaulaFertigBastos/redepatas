using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using rede_patas_backend.Data;
using rede_patas_backend.Models;

// Integration test: creates an isolated database and removes only that database afterwards.
var apiDirectory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../rede-patas-backend"));
var connectionString = Environment.GetEnvironmentVariable("REDEPATAS_TEST_POSTGRES");
if (string.IsNullOrEmpty(connectionString))
{
    using var settings = JsonDocument.Parse(File.ReadAllText(Path.Combine(apiDirectory, "appsettings.Development.json")));
    connectionString = settings.RootElement.GetProperty("ConnectionStrings").GetProperty("Postgres").GetString()!;
}
var database = "redepatas_test_" + Guid.NewGuid().ToString("N");
var testContentRoot = Path.Combine(Path.GetTempPath(), database);
var adminSettings = new NpgsqlConnectionStringBuilder(connectionString) { Database = "postgres", Pooling = false };
await using var admin = new NpgsqlConnection(adminSettings.ConnectionString);
await admin.OpenAsync();
await using (var create = new NpgsqlCommand($"CREATE DATABASE \"{database}\"", admin))
    await create.ExecuteNonQueryAsync();
var testSettings = new NpgsqlConnectionStringBuilder(connectionString) { Database = database };
Process? server = null;
try
{
    var options = new DbContextOptionsBuilder<ApiContext>().UseNpgsql(testSettings.ConnectionString).Options;
    await using var db = new ApiContext(options);
    Check(!db.Database.HasPendingModelChanges(), "migration snapshot matches the model");
    await db.Database.MigrateAsync();
    Directory.CreateDirectory(testContentRoot);

    // Port zero lets the OS allocate an unused local port.
    var listener = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((System.Net.IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    var start = new ProcessStartInfo("dotnet") {
        WorkingDirectory = apiDirectory, UseShellExecute = false, CreateNoWindow = true,
        RedirectStandardOutput = true, RedirectStandardError = true
    };
    start.ArgumentList.Add(Path.Combine(apiDirectory, "bin/Debug/net10.0/rede-patas-backend.dll"));
    start.ArgumentList.Add("--urls");
    start.ArgumentList.Add($"http://127.0.0.1:{port}");
    start.ArgumentList.Add("--contentRoot");
    start.ArgumentList.Add(testContentRoot);
    start.Environment["ConnectionStrings__Postgres"] = testSettings.ConnectionString;
    start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
    start.Environment["RateLimiting__PermitLimit"] = "200";
    server = Process.Start(start)!;
    var output = server.StandardOutput.ReadToEndAsync();
    var errors = server.StandardError.ReadToEndAsync();
    using var http = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}"), Timeout = TimeSpan.FromSeconds(5) };
    var ready = false;
    for (var attempt = 0; attempt < 60; attempt++)
    {
        if (server.HasExited) throw new Exception(await errors + await output);
        try { await http.GetAsync("/api/auth/me"); ready = true; break; }
        catch (HttpRequestException) { await Task.Delay(250); }
    }
    if (!ready)
    {
        server.Kill(entireProcessTree: true);
        await server.WaitForExitAsync();
        var log = await output + await errors;
        throw new Exception("API did not become ready: " + log[..Math.Min(log.Length, 8000)]);
    }
    Check(ready, "API starts");
    var invalid = await http.PostAsJsonAsync("/api/auth/register", new { name = " ", email = "invalid", password = "123" });
    Check(invalid.StatusCode == HttpStatusCode.BadRequest, "invalid registration rejected");
    var registered = await http.PostAsJsonAsync("/api/auth/register", new { name = " Ana Silva ", email = "ANA@example.com", password = "senha1234" });
    Check(registered.StatusCode == HttpStatusCode.Created, "registration succeeds");
    var session = (await registered.Content.ReadFromJsonAsync<JsonElement>());
    var user = await db.Usuarios.SingleAsync();
    Check(user.Nome == "Ana Silva" && user.Email == "ana@example.com" && user.Status == "ativo", "user fields persisted and normalized");
    Check(user.SenhaHash != "senha1234" && new PasswordHasher<Usuario>().VerifyHashedPassword(user, user.SenhaHash, "senha1234") != PasswordVerificationResult.Failed, "password stored as a valid hash");
    var refresh = session.GetProperty("refreshToken").GetString()!;
    Check((await db.TokensRenovacao.SingleAsync()).TokenHash != refresh, "refresh token stored as a hash");
    Check(!session.ToString().Contains(user.SenhaHash), "password hash is absent from response");
    var duplicate = await http.PostAsJsonAsync("/api/auth/register", new { name = "Ana", email = "ana@example.com", password = "senha1234" });
    Check(duplicate.StatusCode == HttpStatusCode.Conflict, "duplicate email rejected");
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
    Check((await http.GetAsync("/api/auth/me")).StatusCode == HttpStatusCode.OK, "registration access token authenticates");
    http.DefaultRequestHeaders.Authorization = null;
    var pointBody = new { name = "Ponto Central", description = "Água e ração disponíveis",
        latitude = -25.4304m, longitude = -49.2713m, address = "Praça Central",
        schedule = "Diariamente", maintainer = "Comunidade", animalCount = 3,
        resources = new[] { "water", "food" } };
    Check((await http.PostAsJsonAsync("/api/pontos", pointBody)).StatusCode == HttpStatusCode.Unauthorized,
        "point creation requires authentication");
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
    var invalidPoint = await http.PostAsJsonAsync("/api/pontos", new { name = "X", description = "Local",
        latitude = 91, longitude = 0, animalCount = -1, resources = new[] { "water" } });
    Check(invalidPoint.StatusCode == HttpStatusCode.BadRequest, "invalid point rejected");
    var createdPoint = await http.PostAsJsonAsync("/api/pontos", pointBody);
    Check(createdPoint.StatusCode == HttpStatusCode.Created, "point creation succeeds");
    var pointId = (await createdPoint.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    var persistedPoint = await db.PontosApoio.Include(p => p.Recursos).SingleAsync(p => p.Id == pointId);
    Check(persistedPoint.CriadoPorUsuarioId == user.Id && persistedPoint.Recursos.Count == 2 &&
          persistedPoint.Latitude == pointBody.latitude && persistedPoint.QuantidadeAnimaisEstimada == 3,
        "point and resources persisted with authenticated author");
    var listedPoints = await http.GetFromJsonAsync<JsonElement>("/api/pontos");
    Check(listedPoints.GetArrayLength() == 1 && listedPoints[0].GetProperty("id").GetGuid() == pointId,
        "saved point is returned by list endpoint");
    http.DefaultRequestHeaders.Authorization = null;
    Check((await http.PutAsync($"/api/me/followed-points/{pointId}", null)).StatusCode == HttpStatusCode.Unauthorized, "following requires login");
    Check((await http.PostAsJsonAsync($"/api/pontos/{pointId}/maintenance", new { status = "supplied" })).StatusCode == HttpStatusCode.Unauthorized, "maintenance requires login");
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
    Check((await http.PutAsync($"/api/me/followed-points/{pointId}", null)).StatusCode == HttpStatusCode.NoContent, "follow succeeds");
    Check((await http.PutAsync($"/api/me/followed-points/{pointId}", null)).StatusCode == HttpStatusCode.NoContent && await db.Acompanhamentos.CountAsync() == 1, "following is idempotent");
    var secondRegistration = await http.PostAsJsonAsync("/api/auth/register", new { name = "Bruno", email = "bruno@example.com", password = "senha1234" });
    var secondSession = await secondRegistration.Content.ReadFromJsonAsync<JsonElement>();
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", secondSession.GetProperty("accessToken").GetString());
    Check((await http.GetFromJsonAsync<JsonElement>("/api/me/followed-points")).GetArrayLength() == 0, "following is private to each user");
    await http.DeleteAsync($"/api/me/followed-points/{pointId}");
    Check(await db.Acompanhamentos.CountAsync() == 1, "another user cannot remove the original follow");
    Check((await http.PostAsJsonAsync($"/api/pontos/{pointId}/maintenance", new { status = "inactive" })).StatusCode == HttpStatusCode.BadRequest, "maintenance cannot inactivate points");
    var maintained = await http.PostAsJsonAsync($"/api/pontos/{pointId}/maintenance", new { status = "needsWater" });
    Check(maintained.StatusCode == HttpStatusCode.OK, "another authenticated user can register maintenance");
    await db.Entry(persistedPoint).ReloadAsync();
    var eventRecord = await db.Manutencoes.SingleAsync();
    Check(persistedPoint.SituacaoGeral == "needsWater" && eventRecord.UsuarioId != user.Id &&
        eventRecord.CriadaEm == persistedPoint.AtualizadoEm, "status and history persisted with actual author and server date");
    var history = await http.GetFromJsonAsync<JsonElement>("/api/manutencoes");
    Check(history[0].GetProperty("author").GetString() == "Bruno", "history returns real author");
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
    Check((await http.GetFromJsonAsync<JsonElement>("/api/me/followed-points"))[0].GetGuid() == pointId, "follow survives a new request");
    await http.DeleteAsync($"/api/me/followed-points/{pointId}");
    await http.DeleteAsync($"/api/me/followed-points/{pointId}");
    Check(await db.Acompanhamentos.CountAsync() == 0, "unfollow is persistent and idempotent");
    var photoPoint = await http.PostAsJsonAsync("/api/pontos", new {
        pointBody.name, pointBody.description, pointBody.latitude, pointBody.longitude,
        pointBody.address, pointBody.schedule, pointBody.maintainer, pointBody.animalCount,
        pointBody.resources,
        photoBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Y9Yt3sAAAAASUVORK5CYII="
    });
    Check(photoPoint.StatusCode == HttpStatusCode.Created, "point with photo succeeds");
    var photoPath = (await photoPoint.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("photoUrl").GetString()!;
    try {
        Check((await http.GetAsync(photoPath)).StatusCode == HttpStatusCode.OK, "saved photo is served");
        Check(await db.FotosPonto.CountAsync() == 1, "photo metadata persisted");
    }
    finally {
        File.Delete(Path.Combine(testContentRoot, "wwwroot", photoPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
    }

    var sightingDate = DateTimeOffset.UtcNow.AddDays(-2);
    var imageBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Y9Yt3sAAAAASUVORK5CYII=";
    var sightingBody = new { name = " Cão caramelo ", description = " Sem coleira, perto da praça ",
        latitude = -25.4304m, longitude = -49.2713m, lastSeen = sightingDate, photoBase64 = imageBase64 };
    http.DefaultRequestHeaders.Authorization = null;
    Check((await http.PostAsJsonAsync("/api/avistamentos", sightingBody)).StatusCode == HttpStatusCode.Unauthorized,
        "sighting creation requires authentication");
    Check((await http.GetFromJsonAsync<JsonElement>("/api/avistamentos")).GetArrayLength() == 0, "sightings start empty without demo data");
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
    foreach (var invalidBody in new object[] {
        new { name = " ", description = "Animal", latitude = 0, longitude = 0, lastSeen = sightingDate },
        new { name = "Animal", description = " ", latitude = 0, longitude = 0, lastSeen = sightingDate },
        new { name = "Animal", description = "Animal", latitude = 91, longitude = 0, lastSeen = sightingDate },
        new { name = "Animal", description = "Animal", latitude = 0, longitude = -181, lastSeen = sightingDate },
        new { name = "Animal", description = "Animal", lastSeen = sightingDate },
        new { name = "Animal", description = "Animal", latitude = 0, longitude = 0 },
        new { name = "Animal", description = "Animal", latitude = 0, longitude = 0, lastSeen = DateTimeOffset.UtcNow.AddDays(1) }
    }) {
        Check((await http.PostAsJsonAsync("/api/avistamentos", invalidBody)).StatusCode == HttpStatusCode.BadRequest,
            "invalid sighting fields rejected");
    }
    foreach (var invalidPhoto in new[] { "not base64!", "", Convert.ToBase64String(new byte[10]), Convert.ToBase64String(new byte[5_000_001]) }) {
        Check((await http.PostAsJsonAsync("/api/avistamentos", new {
            sightingBody.name, sightingBody.description, sightingBody.latitude, sightingBody.longitude,
            sightingBody.lastSeen, photoBase64 = invalidPhoto
        })).StatusCode == HttpStatusCode.BadRequest, "invalid or oversized sighting photo rejected");
        Check((await http.PostAsJsonAsync("/api/pontos", new {
            pointBody.name, pointBody.description, pointBody.latitude, pointBody.longitude,
            pointBody.resources, photoBase64 = invalidPhoto
        })).StatusCode == HttpStatusCode.BadRequest, "invalid or oversized point photo rejected");
    }
    Check(await db.Avistamentos.CountAsync() == 0 && await db.FotosAvistamento.CountAsync() == 0,
        "rejected sightings leave no database records");
    var createdSighting = await http.PostAsJsonAsync("/api/avistamentos", sightingBody);
    Check(createdSighting.StatusCode == HttpStatusCode.Created, "sighting with photo succeeds");
    var sightingResponse = await createdSighting.Content.ReadFromJsonAsync<JsonElement>();
    var sightingId = sightingResponse.GetProperty("id").GetGuid();
    var sightingPhoto = sightingResponse.GetProperty("photoUrl").GetString()!;
    try {
        await using var reloadedDb = new ApiContext(options);
        var persisted = await reloadedDb.Avistamentos.Include(a => a.Fotos).SingleAsync(a => a.Id == sightingId);
        Check(persisted.Nome == "Cão caramelo" && persisted.Descricao == "Sem coleira, perto da praça" &&
            persisted.CriadoPorUsuarioId == user.Id && persisted.Latitude == sightingBody.latitude &&
            persisted.Longitude == sightingBody.longitude &&
            Math.Abs((persisted.VistoEm - sightingDate.UtcDateTime).TotalMilliseconds) < 1,
            "sighting fields and authenticated author survive a new database context");
        Check(persisted.Fotos.Single().EnviadoPorUsuarioId == user.Id && persisted.CriadoEm > persisted.VistoEm,
            "photo ownership and registration date are server assigned");
        http.DefaultRequestHeaders.Authorization = null;
        Check((await http.GetByteArrayAsync(sightingPhoto)).SequenceEqual(Convert.FromBase64String(imageBase64)),
            "sighting photo is served with original bytes");
        var detail = await http.GetFromJsonAsync<JsonElement>(createdSighting.Headers.Location);
        Check(detail.GetProperty("id").GetGuid() == sightingId && detail.GetProperty("photoUrl").GetString() == sightingPhoto,
            "created Location resolves to persisted sighting with photo");
        var listed = await http.GetFromJsonAsync<JsonElement>("/api/avistamentos");
        Check(listed.GetArrayLength() == 1 && listed[0].GetProperty("id").GetGuid() == sightingId,
            "sighting is publicly listed for map and list");
        Check((await http.GetAsync($"/api/avistamentos/{Guid.NewGuid()}")).StatusCode == HttpStatusCode.NotFound,
            "unknown sighting returns not found");
    } finally {
        File.Delete(Path.Combine(testContentRoot, "wwwroot", sightingPhoto.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
    }
    http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
    Check((await http.PostAsJsonAsync("/api/avistamentos", new {
        name = "Gato preto", description = "Perto da escola", latitude = 0, longitude = 0,
        lastSeen = sightingDate.AddHours(-1)
    })).StatusCode == HttpStatusCode.Created, "sighting without optional photo succeeds");
    var orderedSightings = await http.GetFromJsonAsync<JsonElement>("/api/avistamentos");
    Check(orderedSightings[0].GetProperty("id").GetGuid() == sightingId &&
        orderedSightings[1].GetProperty("photoUrl").ValueKind == JsonValueKind.Null,
        "list is ordered by observation date and handles absent photos");
    user.Status = "inativo";
    await db.SaveChangesAsync();
    Check((await http.PostAsJsonAsync("/api/avistamentos", sightingBody)).StatusCode == HttpStatusCode.Unauthorized,
        "inactive user cannot create sightings");
    user.Status = "ativo";
    await db.SaveChangesAsync();
    var badLogin = await http.PostAsJsonAsync("/api/auth/login", new { email = user.Email, password = "wrong" });
    Check(badLogin.StatusCode == HttpStatusCode.Unauthorized, "wrong password rejected");
    var login = await http.PostAsJsonAsync("/api/auth/login", new { email = "ANA@example.com", password = "senha1234" });
    Check(login.IsSuccessStatusCode, "registered user can log in again");
    var renewed = await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
    Check(renewed.IsSuccessStatusCode, "session refresh succeeds");
    var replay = await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = refresh });
    Check(replay.StatusCode == HttpStatusCode.Unauthorized, "consumed refresh token rejected");
    var newSession = await renewed.Content.ReadFromJsonAsync<JsonElement>();
    var newRefresh = newSession.GetProperty("refreshToken").GetString();
    Check((await http.PostAsJsonAsync("/api/auth/logout", new { refreshToken = newRefresh })).StatusCode == HttpStatusCode.NoContent, "logout succeeds");
    Check((await http.PostAsJsonAsync("/api/auth/refresh", new { refreshToken = newRefresh })).StatusCode == HttpStatusCode.Unauthorized, "logout revokes refresh token");
    Console.WriteLine("All authentication, point and sighting integration checks passed.");
}
catch (Exception error)
{
    Console.Error.WriteLine(error);
    Environment.ExitCode = 1;
}
finally
{
    if (server is not null) { if (!server.HasExited) server.Kill(entireProcessTree: true); await server.WaitForExitAsync(); server.Dispose(); }
    if (Directory.Exists(testContentRoot)) Directory.Delete(testContentRoot, recursive: true);
    NpgsqlConnection.ClearAllPools();
    await using var drop = new NpgsqlCommand($"DROP DATABASE \"{database}\" WITH (FORCE)", admin);
    await drop.ExecuteNonQueryAsync();
}

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception("FAIL: " + message);
    Console.WriteLine("PASS: " + message);
}
