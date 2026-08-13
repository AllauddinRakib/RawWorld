using System.Net;
using System.Security.Claims;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using RawWorld.API.Data;
using RawWorld.API.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.ReferenceHandler = ReferenceHandler.IgnoreCycles);
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = Microsoft.OpenApi.Models.ParameterLocation.Header,
        Description = "Enter your JWT token here"
    });
    c.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id   = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// MySQL via EF Core
var conn = builder.Configuration.GetConnectionString("DefaultConnection");
if (string.IsNullOrWhiteSpace(conn))
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection is not configured. Set it in appsettings.json, " +
        "an environment variable (ConnectionStrings__DefaultConnection), or a secret store.");

builder.Services.AddDbContext<AppDbContext>(opt =>
    opt.UseMySql(conn, ServerVersion.AutoDetect(conn)));

// ---------------------------------------------------------------------------
// Startup configuration validation
//
// Everything the app needs to run correctly is checked here, at boot, so a
// misconfigured deployment fails immediately and visibly instead of throwing on
// a user's first login.
// ---------------------------------------------------------------------------
var jwtKey = builder.Configuration["Jwt:Key"];
if (string.IsNullOrWhiteSpace(jwtKey) || Encoding.UTF8.GetByteCount(jwtKey) < 32)
    throw new InvalidOperationException(
        "Jwt:Key is missing or too short. Configure a random secret of at least 32 bytes " +
        "(e.g. via the Jwt__Key environment variable) -- never commit a real signing key to source control.");

if (!int.TryParse(builder.Configuration["Jwt:ExpiryMinutes"], out var jwtExpiryMinutes) ||
    jwtExpiryMinutes is < 1 or > 1440)
    throw new InvalidOperationException(
        "Jwt:ExpiryMinutes must be a whole number of minutes between 1 and 1440.");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            // Default is 5 minutes, which silently extends every token's life.
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        opt.Events = new JwtBearerEvents
        {
            // Controllers read the caller's id from the subject claim. Rejecting a
            // token without a usable one here means no controller can be reached
            // with a principal it cannot identify.
            OnTokenValidated = ctx =>
            {
                var subject = ctx.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!int.TryParse(subject, out var id) || id <= 0)
                    ctx.Fail("Token is missing a valid subject claim.");
                return Task.CompletedTask;
            }
        };
    });

// Deny by default: any endpoint that does not opt out with [AllowAnonymous]
// requires an authenticated caller, so a newly added controller cannot be
// published anonymously by omission.
builder.Services.AddAuthorization(o =>
    o.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build());

builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<ICartService, CartService>();
builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IReviewService, ReviewService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddScoped<ICouponService, CouponService>();
builder.Services.AddScoped<IAdminAnalyticsService, AdminAnalyticsService>();
builder.Services.AddScoped<IAddressService, AddressService>();
builder.Services.AddScoped<IProfileService, ProfileService>();
builder.Services.AddScoped<INotificationService, NotificationService>();

// CORS mainly matters for browser-based clients; the MAUI app talks to the API
// as a native HttpClient and is not subject to CORS at all. Kept permissive in
// Development for Swagger/testing convenience; restrict via config for anything
// fronted by a browser in Production.
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o =>
{
    o.AddPolicy("Default", b =>
    {
        if (builder.Environment.IsDevelopment())
            b.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader();
        else if (allowedOrigins.Length > 0)
            b.WithOrigins(allowedOrigins).AllowAnyMethod().AllowAnyHeader();
        // else: no browser origins are allowed to call the API cross-origin in production
        // until Cors:AllowedOrigins is configured -- native app traffic is unaffected.
    });
});

// ---------------------------------------------------------------------------
// Client identity for rate limiting
//
// Rate limits partition on the caller's IP. Behind a proxy every request arrives
// from the proxy's address, which would collapse all users into one bucket --
// making the limiter both useless as brute-force protection and usable as a
// denial-of-service against every other user.
//
// X-Forwarded-For fixes that, but only when the hop that set it is trusted:
// otherwise a client can spoof the header and mint itself unlimited buckets. So
// the headers are honoured only for proxies the operator has explicitly listed.
// ---------------------------------------------------------------------------
var trustedProxies = builder.Configuration.GetSection("Network:TrustedProxies").Get<string[]>() ?? [];
if (trustedProxies.Length > 0)
{
    builder.Services.Configure<ForwardedHeadersOptions>(o =>
    {
        o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
        o.KnownProxies.Clear();
        o.KnownNetworks.Clear();
        o.ForwardLimit = 1;
        foreach (var proxy in trustedProxies)
        {
            if (IPAddress.TryParse(proxy, out var ip)) o.KnownProxies.Add(ip);
            else throw new InvalidOperationException($"Network:TrustedProxies contains '{proxy}', which is not a valid IP address.");
        }
    });
}

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Credential endpoints: tight, per-client.
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: ClientKey(ctx),
        factory: _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 10,
            QueueLimit = 0
        }));

    // Endpoints whose responses confirm whether a secret value exists -- coupon
    // codes today. Without a limit these can be enumerated at full speed.
    o.AddPolicy("sensitive", ctx => RateLimitPartition.GetFixedWindowLimiter(
        partitionKey: ClientKey(ctx),
        factory: _ => new FixedWindowRateLimiterOptions
        {
            Window = TimeSpan.FromMinutes(1),
            PermitLimit = 20,
            QueueLimit = 0
        }));

    // Generous catch-all so no single client can trivially scrape or flood the API.
    o.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: ClientKey(ctx),
            factory: _ => new FixedWindowRateLimiterOptions
            {
                Window = TimeSpan.FromMinutes(1),
                PermitLimit = 300,
                QueueLimit = 0
            }));
});

// Authenticated callers are keyed by user id so that several people behind one
// NAT address do not share a bucket; everyone else falls back to remote IP.
static string ClientKey(HttpContext ctx)
{
    var userId = ctx.User.FindFirstValue(ClaimTypes.NameIdentifier);
    if (!string.IsNullOrEmpty(userId)) return $"u:{userId}";
    return $"ip:{ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
}

builder.Services.AddHealthChecks();

var app = builder.Build();

if (trustedProxies.Length > 0) app.UseForwardedHeaders();

// Auto-migrate on startup. EF Core takes a DB-level advisory lock during
// migration, so this is safe even if multiple instances start concurrently.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await db.Database.MigrateAsync();

    // Catalogue sample data and demo logins are development conveniences. Seeding
    // them in Production would publish a known-password administrator on any empty
    // database, so the reference data and the accounts are seeded separately and
    // the accounts require credentials the operator supplies explicitly.
    await DbSeeder.SeedReferenceDataAsync(db, includeSampleCatalogue: app.Environment.IsDevelopment());
    await DbSeeder.SeedAccountsAsync(db, app.Configuration, app.Environment.IsDevelopment(),
        app.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Seed"));
}

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseExceptionHandler(errApp => errApp.Run(async context =>
    {
        context.Response.StatusCode = StatusCodes.Status500InternalServerError;
        await context.Response.WriteAsJsonAsync(new { error = "An unexpected error occurred." });
    }));
    app.UseHsts();
    app.UseHttpsRedirection();
}

// Response hardening. The native client ignores most of these, but they cost
// nothing and matter the moment any of this is rendered in a browser.
app.Use(async (context, next) =>
{
    var headers = context.Response.Headers;
    headers["X-Content-Type-Options"] = "nosniff";
    headers["X-Frame-Options"] = "DENY";
    headers["Referrer-Policy"] = "no-referrer";
    headers["Permissions-Policy"] = "geolocation=(), microphone=(), camera=()";
    headers["Cache-Control"] = "no-store";
    await next();
});

app.UseCors("Default");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();
app.MapHealthChecks("/health").AllowAnonymous();
app.Run();

// Exposed so integration tests can spin the real pipeline up with WebApplicationFactory.
public partial class Program;
