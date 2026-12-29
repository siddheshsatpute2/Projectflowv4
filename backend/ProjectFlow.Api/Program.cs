using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using ProjectFlow.Api.Infrastructure;
using ProjectFlow.Api.Services;
using ProjectFlow.Infrastructure;
using ProjectFlow.Infrastructure.Models;
using ProjectFlow.Infrastructure.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();
builder.Services.AddHttpContextAccessor();

builder.Services.AddScoped<ITenantContext, HttpTenantContext>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<IAuditWriter, AuditWriter>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddScoped<TokenService>();
builder.Services.AddHttpClient("superadmins");
builder.Services.AddSingleton<SuperAdminDirectory>();

builder.Services.AddDbContext<ProjectFlowDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.AddIdentityCore<ApplicationUser>(options =>
    {
        options.Password.RequireDigit = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.User.RequireUniqueEmail = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
        options.Lockout.AllowedForNewUsers = true;
    })
    .AddRoles<ApplicationRole>()
    .AddEntityFrameworkStores<ProjectFlowDbContext>()
    .AddDefaultTokenProviders();

// Fail fast: an API with [Authorize] endpoints must never start without a signing key.
var signingKey = builder.Configuration["Jwt:SigningKey"];
if (string.IsNullOrWhiteSpace(signingKey) || Encoding.UTF8.GetByteCount(signingKey) < 32)
{
    throw new InvalidOperationException(
        "Jwt:SigningKey is missing or shorter than 32 bytes. Set it with " +
        "`dotnet user-secrets set \"Jwt:SigningKey\" \"<64 random characters>\"` or the Jwt__SigningKey environment variable.");
}

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidateAudience = true,
        ValidAudience = builder.Configuration["Jwt:Audience"],
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey)),
        ClockSkew = TimeSpan.FromSeconds(30),
        NameClaimType = JwtClaims.UserName,
        RoleClaimType = JwtClaims.Role
    };
});

builder.Services.AddAuthorization();

var allowedOrigins = builder.Configuration.GetSection("Cors:Origins").Get<string[]>()
                     ?? ["http://localhost:5173"];
builder.Services.AddCors(options => options.AddPolicy("frontend", policy =>
    policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Global per-IP budget for every endpoint.
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(context =>
    {
        var key = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 600,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });

    // Stricter budget for the sign-in endpoints.
    options.AddFixedWindowLimiter("auth", limiter =>
    {
        limiter.PermitLimit = 30;
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.QueueLimit = 0;
    });
});

var app = builder.Build();

// `dotnet run -- --dump-schema` writes schema.sql (the exact EF Core model, Identity tables included) and exits.
if (args.Contains("--dump-schema"))
{
    using var schemaScope = app.Services.CreateScope();
    var schemaDb = schemaScope.ServiceProvider.GetRequiredService<ProjectFlowDbContext>();
    var script = schemaDb.Database.GenerateCreateScript();
    var outputPath = Path.Combine(Directory.GetCurrentDirectory(), "schema.sql");
    await File.WriteAllTextAsync(outputPath, script);
    Console.WriteLine($"Schema written to {outputPath}");
    return;
}

// Behind a reverse proxy (nginx, IIS, Docker) the client IP and scheme arrive in X-Forwarded-* headers.
app.UseForwardedHeaders(new ForwardedHeadersOptions
{
    ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
});

// Security headers on every response.
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "DENY";
    context.Response.Headers["Referrer-Policy"] = "no-referrer";
    context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    await next();
});

// Uniform JSON error responses; never leak stack traces or SQL to the client.
app.Use(async (context, next) =>
{
    try
    {
        await next();
    }
    catch (Exception ex)
    {
        var logger = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("UnhandledException");
        logger.LogError(ex, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
        if (context.Response.HasStarted) throw;
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { message = "An unexpected error occurred." });
    }
});

// Chrome's Private Network Access: a public HTTPS page (GitHub Pages) calling http://localhost
// sends a preflight with Access-Control-Request-Private-Network: true and needs this answer.
app.Use(async (context, next) =>
{
    if (context.Request.Headers.ContainsKey("Access-Control-Request-Private-Network"))
        context.Response.Headers["Access-Control-Allow-Private-Network"] = "true";
    await next();
});

app.UseCors("frontend");
app.UseRateLimiter();

// HTTPS redirect is on outside Development unless Https:Redirect is set to false
// (set it to false when TLS is terminated by the reverse proxy and the API is reached over http).
var redirectToHttps = app.Configuration.GetValue<bool?>("Https:Redirect") ?? !app.Environment.IsDevelopment();
if (redirectToHttps)
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "ok", utc = DateTime.UtcNow }));
app.MapGet("/health/ready", async (ProjectFlowDbContext db, CancellationToken ct) =>
{
    bool ready;
    try { ready = await db.Database.CanConnectAsync(ct); }
    catch { ready = false; }
    return ready
        ? Results.Ok(new { status = "ready", utc = DateTime.UtcNow })
        : Results.Json(new { status = "unavailable" }, statusCode: StatusCodes.Status503ServiceUnavailable);
});
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ProjectFlowDbContext>();
    if (app.Configuration.GetValue<bool>("ApplyMigrationsOnStartup"))
    {
        if (db.Database.GetMigrations().Any())
        {
            await db.Database.MigrateAsync();
        }
        else
        {
            // No migration has been generated yet: create the schema from the model so the app still runs.
            // Run `dotnet ef migrations add InitialCreate` and switch to migrations before production.
            await db.Database.EnsureCreatedAsync();
        }
    }
    if (app.Configuration.GetValue("SeedOnStartup", true))
    {
        await DbSeeder.SeedAsync(scope.ServiceProvider);
    }

    // superadmins.json (local file or SuperAdmins:Url) is the source of truth for Super Admin logins.
    await SuperAdminSync.SyncAsync(scope.ServiceProvider);
}

app.Run();

/// <summary>Exposed so the integration test project can reference the entry point.</summary>
public partial class Program;
