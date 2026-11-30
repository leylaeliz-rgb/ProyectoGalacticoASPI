using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ProyectoGalactico.Auth;
using ProyectoGalactico.Data;
using ProyectoGalactico.Logging;
using ProyectoGalactico.Models;
using ProyectoGalactico.OpenApi;
using ProyectoGalactico.Services;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using IPNetwork = System.Net.IPNetwork;

var builder = WebApplication.CreateBuilder(args);
var origenPermitido = builder.Configuration["Cors:Origen"]
    ?? throw new InvalidOperationException("Falta la configuración Cors:Origen.");
builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy
        .WithOrigins(origenPermitido)
        .AllowAnyHeader()
        .AllowAnyMethod()));
builder.AddGalacticLogging();

var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Falta la cadena de conexión ConnectionStrings:DefaultConnection.");

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(
        connectionString,
        new MySqlServerVersion(new Version(8, 0, 46)),
        mysqlOptions => mysqlOptions.EnableRetryOnFailure()));

builder.Services.ConfigureHttpJsonOptions(options =>
    options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));

builder.Services.AddControllers()
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.Converters.Add(
            new JsonStringEnumConverter(allowIntegerValues: false)));

builder.Services.AddGalacticOpenApi();

builder.Services.AddScoped<ICharacterService, CharacterService>();
builder.Services.AddScoped<IEventService, EventService>();
builder.Services.AddScoped<ICardService, CardService>();
builder.Services.AddScoped<IBattleService, BattleService>();
builder.Services.AddScoped<RankingService>();
builder.Services.AddScoped<IEncryptionService, EncryptionService>();
builder.Services.AddScoped<IPasswordHasher<Event>, PasswordHasher<Event>>();

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var client = context.Connection.RemoteIpAddress?.ToString() ?? "desconocido";

        return RateLimitPartition.GetFixedWindowLimiter(client, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 60,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });

    options.AddPolicy(AuthSetup.RateLimitPolicy, context =>
    {
        var client = context.Connection.RemoteIpAddress?.ToString() ?? "desconocido";

        return RateLimitPartition.GetFixedWindowLimiter(client, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 5,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
});

builder.Services.AddEventAuthorization(builder.Configuration);
builder.Services.AddGalacticErrorHandling();

builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    opciones.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // Solo se confía en X-Forwarded-For si la petición viene de un proxy en estas redes.
    // Por defecto solo el loopback: así nadie puede falsificar su IP para saltarse el rate limit.
    // Detrás de un proxy real (Nginx, nube) se configura, p. ej.: ProxyConfiable__Redes__0=10.0.0.0/8
    var redes = builder.Configuration.GetSection("ProxyConfiable:Redes").Get<string[]>() ?? [];
    foreach (var red in redes)
    {
        opciones.KnownIPNetworks.Add(IPNetwork.Parse(red));
    }
});

builder.Services.AddHealthChecks();
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // Solo se confía en X-Forwarded-For si viene de un proxy en estas redes.
    var redes = builder.Configuration.GetSection("ProxyConfiable:Redes").Get<string[]>() ?? [];
    foreach (var red in redes)
        options.KnownIPNetworks.Add(IPNetwork.Parse(red));
});


var app = builder.Build();


using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();
} 
app.UseForwardedHeaders();
app.UseGalacticLogging();

if (app.Environment.IsDevelopment())
    app.UseGalacticSwagger();

if (app.Environment.IsDevelopment() || !string.IsNullOrEmpty(app.Configuration["https_port"]))
{
    app.UseHttpsRedirection();
}

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").DisableRateLimiting();
app.Run();
