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
var testConnectionString = Environment.GetEnvironmentVariable("REDEPATAS_TEST_POSTGRES");
var settingsPath = Path.Combine(apiDirectory, "appsettings.Development.json");
var connectionString = testConnectionString
    ?? (File.Exists(settingsPath)
        ? JsonDocument.Parse(File.ReadAllText(settingsPath))
            .RootElement.GetProperty("ConnectionStrings")
            .GetProperty("Postgres")
            .GetString()
        : null)
    ?? Environment.GetEnvironmentVariable("ConnectionStrings__Postgres")
    ?? throw new InvalidOperationException(
        "Configure REDEPATAS_TEST_POSTGRES ou ConnectionStrings__Postgres.");
var database = "redepatas_test_" + Guid.NewGuid().ToString("N");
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
        File.Delete(Path.Combine(apiDirectory, "wwwroot", photoPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)));
    }

    // Animal creation and sighting integration tests.
    http.DefaultRequestHeaders.Authorization = null;

    var animalBody = new
    {
        name = "Cachorro caramelo",
        description = "Cachorro de porte médio, pelagem caramelo.",
        latitude = -27.2145m,
        longitude = -49.6432m,
        observation = "Visto próximo à praça.",
        photoBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mP8/x8AAusB9Y9Yt3sAAAAASUVORK5CYII="
    };

    var unauthorizedAnimal = await http.PostAsJsonAsync("/api/animais", animalBody);
    Check(unauthorizedAnimal.StatusCode == HttpStatusCode.Unauthorized,
        "animal creation requires authentication");

    http.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());

    var invalidAnimal = await http.PostAsJsonAsync("/api/animais", new
    {
        name = "X",
        description = "Animal",
        latitude = 91,
        longitude = 0,
        observation = "Inválido"
    });

    Check(invalidAnimal.StatusCode == HttpStatusCode.BadRequest,
        "invalid animal rejected");

    var createdAnimal = await http.PostAsJsonAsync("/api/animais", animalBody);
    Check(createdAnimal.StatusCode == HttpStatusCode.Created,
        "animal creation succeeds");

    var animalResponse = await createdAnimal.Content.ReadFromJsonAsync<JsonElement>();
    var animalId = animalResponse.GetProperty("id").GetGuid();
    var sighting = await db.Avistamentos.SingleAsync(a => a.AnimalId == animalId);

    var persistedAnimal = await db.Animais
        .SingleAsync(a => a.Id == animalId);

    Check(
        persistedAnimal.CadastradoPorUsuarioId == user.Id &&
        persistedAnimal.Identificacao == animalBody.name &&
        sighting.Latitude == animalBody.latitude &&
        sighting.Longitude == animalBody.longitude &&
        sighting.UsuarioId == user.Id,
        "animal and first sighting persisted with authenticated author");

    var animalPhoto = await db.FotosPonto
        .SingleAsync(f => f.AvistamentoId == sighting.Id);

    Check(animalPhoto.EnviadoPorUsuarioId == user.Id,
        "animal photo metadata linked to sighting");

    var animalPhotoPath = animalPhoto.UrlArquivo;

    try
    {
        Check((await http.GetAsync(animalPhotoPath)).StatusCode == HttpStatusCode.OK,
            "animal photo is served");

        var listedAnimals = await http.GetFromJsonAsync<JsonElement>("/api/animais");

        Check(
            listedAnimals.GetArrayLength() == 1 &&
            listedAnimals[0].GetProperty("id").GetGuid() == animalId,
            "saved animal is returned by list endpoint");

        Check(
            listedAnimals[0].GetProperty("photoUrl").GetString() == animalPhotoPath,
            "animal list includes its photo URL");

    // Independent sighting integration tests.
    var unknownSightingBody = new
    {
        latitude = -27.2150m,
        longitude = -49.6440m,
        observation = "Gato visto próximo à praça."
    };

    http.DefaultRequestHeaders.Authorization = null;

    var unauthorizedSighting = await http.PostAsJsonAsync(
        "/api/avistamentos", unknownSightingBody);

    Check(unauthorizedSighting.StatusCode == HttpStatusCode.Unauthorized,
        "sighting creation requires authentication");

    http.DefaultRequestHeaders.Authorization =
        new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());

    var invalidSighting = await http.PostAsJsonAsync("/api/avistamentos", new
    {
        latitude = 91,
        longitude = 0,
        observation = "Coordenada inválida"
    });

    Check(invalidSighting.StatusCode == HttpStatusCode.BadRequest,
        "invalid sighting rejected");

    var createdSighting = await http.PostAsJsonAsync(
        "/api/avistamentos", unknownSightingBody);

    Check(createdSighting.StatusCode == HttpStatusCode.Created,
        "independent sighting creation succeeds");

    var sightingResponse =
        await createdSighting.Content.ReadFromJsonAsync<JsonElement>();

    var independentSightingId =
        sightingResponse.GetProperty("id").GetGuid();

    var persistedIndependentSighting = await db.Avistamentos
        .SingleAsync(s => s.Id == independentSightingId);

    Check(
        persistedIndependentSighting.AnimalId is null &&
        persistedIndependentSighting.UsuarioId == user.Id &&
        persistedIndependentSighting.Latitude == unknownSightingBody.latitude &&
        persistedIndependentSighting.Longitude == unknownSightingBody.longitude,
        "unknown animal sighting persisted without animal link");

    var linkedSighting = await http.PostAsJsonAsync("/api/avistamentos", new
    {
        animalId,
        latitude = -27.2160m,
        longitude = -49.6450m,
        observation = "Animal identificado novamente."
    });

    Check(linkedSighting.StatusCode == HttpStatusCode.Created,
        "sighting linked to existing animal succeeds");

    var linkedSightingResponse =
        await linkedSighting.Content.ReadFromJsonAsync<JsonElement>();

    var linkedSightingId =
        linkedSightingResponse.GetProperty("id").GetGuid();

    Check(
        (await db.Avistamentos.SingleAsync(s => s.Id == linkedSightingId)).AnimalId == animalId,
        "sighting linked to correct animal");

    var nonexistentAnimalSighting = await http.PostAsJsonAsync("/api/avistamentos", new
    {
        animalId = Guid.NewGuid(),
        latitude = -27.2160m,
        longitude = -49.6450m,
        observation = "Animal inexistente."
    });

    Check(nonexistentAnimalSighting.StatusCode == HttpStatusCode.BadRequest,
        "sighting rejects nonexistent animal");

    }
    finally
    {
        File.Delete(Path.Combine(
            apiDirectory,
            "wwwroot",
            animalPhotoPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar)
        ));
    }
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
    Console.WriteLine("All authentication and point integration checks passed.");
}
finally
{
    if (server is not null) { if (!server.HasExited) server.Kill(entireProcessTree: true); await server.WaitForExitAsync(); server.Dispose(); }
    NpgsqlConnection.ClearAllPools();
    await using var drop = new NpgsqlCommand($"DROP DATABASE \"{database}\" WITH (FORCE)", admin);
    await drop.ExecuteNonQueryAsync();
}

static void Check(bool condition, string message)
{
    if (!condition) throw new Exception("FAIL: " + message);
    Console.WriteLine("PASS: " + message);
}
