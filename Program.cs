using System.Threading.RateLimiting;
using MedicalApi.Data;
using MedicalApi.Models;
using MedicalApi.Security;
using MedicalApi.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

var connection = builder.Configuration.GetConnectionString("MedicalDb")
    ?? "Host=localhost;Database=medical_api;Username=postgres";
builder.Services.AddDbContext<MedicalDbContext>(options => options.UseNpgsql(connection));
builder.Services.AddScoped<IPasswordHasher<Account>, PasswordHasher<Account>>();
builder.Services.AddScoped<LoginAttempts>();
builder.Services.AddDataProtection();
builder.Services.AddSingleton<TotpCodes>();

builder.Services.AddSingleton<JwtTokens>();
builder.Services.AddAuthentication(JwtAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, JwtAuthenticationHandler>(JwtAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("account-entry", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "local",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 30, Window = TimeSpan.FromMinutes(1) }));
});
builder.Services.AddSingleton<IGosReestr, FakeGosReestr>();
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Вставьте токен, полученный при входе. Swagger добавит Bearer автоматически."
    });
    options.OperationFilter<SwaggerBearerFilter>();
});

var app = builder.Build();

if (args.Contains("--migrate") || args.Contains("--bootstrap-account"))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<MedicalDbContext>();
    if (args.Contains("--migrate"))
        await db.Database.MigrateAsync();
    if (args.Contains("--bootstrap-account"))
        await CreateBootstrapAccountAsync(builder.Configuration, scope.ServiceProvider, db);
    return;
}

_ = app.Services.GetRequiredService<JwtTokens>();
app.Use(async (context, next) =>
{
    try
    {
        await next(context);
    }
    catch (Exception ex) when (!context.Response.HasStarted && IsConcurrentChange(ex))
    {
        await Results.Conflict(new { message = "Данные изменились параллельным запросом. Повторите операцию." })
            .ExecuteAsync(context);
    }
});

app.UseSwaggerUI();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapSwagger().AllowAnonymous();
app.MapControllers();

await app.RunAsync();

static bool IsConcurrentChange(Exception ex) => ex is DbUpdateConcurrencyException
    or PostgresException { SqlState: PostgresErrorCodes.SerializationFailure }
    or DbUpdateException { InnerException: PostgresException { SqlState: PostgresErrorCodes.SerializationFailure } };

static async Task CreateBootstrapAccountAsync(IConfiguration config, IServiceProvider services, MedicalDbContext db)
{
    var login = config["Bootstrap:Login"] ?? "";
    var password = config["Bootstrap:Password"] ?? "";
    if (AccountRules.Validate(login, password) is string invalid)
        throw new InvalidOperationException(invalid);

    login = AccountRules.NormalizeLogin(login);
    if (await db.Accounts.AnyAsync(a => a.Role == Roles.ChiefDoctor || a.Login == login))
        throw new InvalidOperationException("Главврач уже назначен или логин занят.");

    // Первый профиль создаётся с ролью Patient без карточки. Главврача назначают в pgAdmin.
    var account = new Account { Login = login };
    account.PasswordHash = services.GetRequiredService<IPasswordHasher<Account>>().HashPassword(account, password);
    db.Accounts.Add(account);
    await db.SaveChangesAsync();
    Console.WriteLine($"Создана начальная учётная запись {login}, ID {account.Id}.");
}
