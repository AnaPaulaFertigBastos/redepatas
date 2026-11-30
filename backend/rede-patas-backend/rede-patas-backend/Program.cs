using Microsoft.EntityFrameworkCore;
using Npgsql;
using Npgsql.EntityFrameworkCore.PostgreSQL;
using rede_patas_backend.Data;
using Microsoft.AspNetCore.Localization;
using System.Globalization;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using rede_patas_backend.Models;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using rede_patas_backend.Configuration;

DotEnv.Load(Directory.GetCurrentDirectory());
var builder = WebApplication.CreateBuilder(args);

if (FirebaseApp.DefaultInstance == null)
{
    var credentialsPath = builder.Configuration["FIREBASE_CREDENTIALS_PATH"]
        ?? builder.Configuration["Firebase:CredentialsPath"];
    if (string.IsNullOrWhiteSpace(credentialsPath)) credentialsPath = null;
    var localCredentialsPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        "Firebase",
        "redepatas-admin.json"
    );

    if (credentialsPath == null && File.Exists(localCredentialsPath))
    {
        credentialsPath = localCredentialsPath;
    }

    FirebaseApp.Create(new AppOptions
    {
        Credential = credentialsPath == null
            ? GoogleCredential.GetApplicationDefault()
            : GoogleCredential.FromFile(
                Path.GetFullPath(credentialsPath, builder.Environment.ContentRootPath)
            ),
        ProjectId = builder.Configuration["FIREBASE_PROJECT_ID"]
            ?? throw new InvalidOperationException("Configure FIREBASE_PROJECT_ID no .env da raiz ou no ambiente.")
    });
}
Console.WriteLine(builder.Environment.EnvironmentName);

var connectionString = builder.Configuration.GetConnectionString("Postgres");

builder.Services.AddDistributedMemoryCache();

builder.Services.AddDbContext<ApiContext>(options =>
{
    options
        .UseNpgsql(
            connectionString
        );
});

// Add services to the container.
// Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
builder.Services.AddOpenApi();

builder.Services
    .AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter()
        );
    });

builder.Services.AddScoped<IPasswordHasher<Usuario>, PasswordHasher<Usuario>>();
builder.Services.AddScoped<rede_patas_backend.Services.PushNotificationService>();
builder.Services
    .AddAuthentication("Bearer")
    .AddBearerToken("Bearer")
    .AddCookie(options =>
    {
        options.Cookie.Name = ".AspNetCore.Cookies";

        options.Cookie.SameSite = SameSiteMode.None;
        //options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

        options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
        options.Cookie.HttpOnly = true;

        options.Events.OnRedirectToLogin = context =>
        {
            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        };

        options.Events.OnRedirectToAccessDenied = context =>
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        };
    });


builder.Services.AddAuthorization();

builder.Services.AddCors(opitions =>
{
    opitions.AddPolicy("AllowAllLocalHost",
        builder => builder.WithOrigins("*")
            .AllowAnyHeader()
            .AllowAnyMethod());
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddFixedWindowLimiter("fixed", opt =>
    {
        opt.PermitLimit = builder.Configuration.GetValue<int?>("RateLimiting:PermitLimit") ?? 20;
        opt.Window = TimeSpan.FromMinutes(1);

        opt.QueueProcessingOrder = QueueProcessingOrder.OldestFirst;
        opt.QueueLimit = 0;
    });
});

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    var supportedCultures = new List<CultureInfo> { new CultureInfo("pt-BR") };

    options.DefaultRequestCulture = new RequestCulture("pt-BR");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

//Configuracao para uso das sessions
builder.Services.AddSession();
builder.Services.AddSingleton<IHttpContextAccessor, HttpContextAccessor>();

var app = builder.Build();

// Apply the reviewed migrations explicitly, without changing the database on every startup.
if (args.Contains("--migrate"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ApiContext>().Database.MigrateAsync();
    return;
}

app.UseCors("AllowAllLocalHost");

var localizationOptions = app.Services
                .GetRequiredService<IOptions<RequestLocalizationOptions>>().Value;

app.UseRequestLocalization(localizationOptions);

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.UseHttpsRedirection();
Directory.CreateDirectory(Path.Combine(app.Environment.ContentRootPath, "wwwroot"));
app.UseStaticFiles();

app.UseRouting();

app.UseRateLimiter();

//Utilizacao de sessao
app.UseSession();

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

app.Run();

