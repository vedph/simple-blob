using Fusi.Api.Auth.Controllers;
using Fusi.Api.Auth.Models;
using Fusi.Api.Auth.Services;
using MessagingApi;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Logging;
using Microsoft.OpenApi;
using Npgsql;
using Scalar.AspNetCore;
using Serilog;
using Serilog.Events;
using Serilog.Exceptions;
using Serilog.Formatting.Compact;
using SimpleBlob.Core;
using SimpleBlob.PgSql;
using SimpleBlobApi.Services;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Threading.RateLimiting;
using System.Threading.Tasks;

namespace SimpleBlobApi;

/// <summary>
/// Main program.
/// </summary>
public static class Program
{
    private const string CORS_POLICY = "CorsPolicy";
    private const long DEFAULT_MAX_BODY_SIZE = 100 * 1024 * 1024;

    // the default JWT key and stock user password in the public repository:
    // they must never be used in production
    private const string DEV_STOCK_PASSWORD = "P4ss-W0rd!";

    private static readonly string[] _secretKeyParts =
        ["KEY", "PASSWORD", "PASS", "PWD", "SECRET", "TOKEN",
         "CONNECTIONSTRING"];

    #region Environment
    /// <summary>
    /// Determines whether the environment variable with the specified name
    /// may hold a secret.
    /// </summary>
    /// <param name="name">The variable name.</param>
    /// <returns>True if secret.</returns>
    internal static bool IsSecretVariable(string name) =>
        _secretKeyParts.Any(p => name.Contains(p,
            StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Dumps the environment variables in the log, masking those which may
    /// hold secrets. This helps checking the configuration in Docker.
    /// </summary>
    private static void DumpEnvironmentVars()
    {
        IDictionary dct = Environment.GetEnvironmentVariables();
        foreach (string key in dct.Keys.Cast<object>()
            .Select(k => k.ToString()!).Order(StringComparer.Ordinal))
        {
            Log.Information("ENV {Key} = {Value}", key,
                IsSecretVariable(key) ? "***" : dct[key]);
        }
    }
    #endregion

    #region Logging
    private static void ConfigureLogging(WebApplicationBuilder builder)
    {
        IConfiguration config = builder.Configuration;

        builder.Services.AddSerilog((services, lc) =>
        {
            // minimum levels and overrides from the Serilog section
            lc.ReadFrom.Configuration(config)
              .ReadFrom.Services(services)
              .Enrich.FromLogContext()
              .Enrich.WithExceptionDetails()
              .Enrich.WithProperty("Application", "SimpleBlobApi")
              // default for events logged via the static Log class
              // (added only when absent, so ILogger<T> categories win)
              .Enrich.WithProperty("SourceContext", "SimpleBlobApi");

            if (config.GetValue("Auditing:Console", true))
            {
                // JSON is best when logs are collected by aggregators
                if (string.Equals(config["Auditing:ConsoleFormat"], "json",
                    StringComparison.OrdinalIgnoreCase))
                {
                    lc.WriteTo.Console(new RenderedCompactJsonFormatter());
                }
                else
                {
                    lc.WriteTo.Console(outputTemplate:
                        "[{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} {Level:u3}] " +
                        "{SourceContext}: {Message:lj}{NewLine}{Exception}",
                        formatProvider: CultureInfo.InvariantCulture);
                }
            }

            if (config.GetValue<bool>("Auditing:File"))
            {
                lc.WriteTo.File(
                    new CompactJsonFormatter(),
                    config["Auditing:FilePath"] ?? "logs/blob-.log",
                    rollingInterval: RollingInterval.Day,
                    retainedFileCountLimit:
                        config.GetValue("Auditing:RetainedFileCount", 31));
            }
        });
    }
    #endregion

    #region Services
    private static string[] GetAllowedOrigins(IConfiguration config)
    {
        // origins never end with a slash: an origin like
        // https://www.site.com/ would never match
        string[]? origins = config.GetSection("AllowedOrigins")
            .Get<string[]>()?
            .Where(o => !string.IsNullOrWhiteSpace(o))
            .Select(o => o.Trim().TrimEnd('/'))
            .ToArray();
        return origins?.Length > 0 ? origins : ["http://localhost:4200"];
    }

    private static void ConfigureCorsServices(IServiceCollection services,
        IConfiguration config)
    {
        string[] origins = GetAllowedOrigins(config);
        Log.Information("CORS allowed origins: {Origins}", origins);

        services.AddCors(o => o.AddPolicy(CORS_POLICY, builder =>
        {
            builder.AllowAnyMethod()
                .AllowAnyHeader()
                .AllowCredentials()
                .WithOrigins(origins)
                // let browser clients detect expired tokens
                .WithExposedHeaders("Token-Expired");
        }));
    }

    private static bool ConfigureRateLimiterServices(
        IServiceCollection services, IConfiguration config)
    {
        IConfigurationSection limit = config.GetSection("RateLimit");
        if (limit.GetValue("IsDisabled", false))
        {
            Log.Information("Rate limiter disabled");
            return false;
        }

        int permit = limit.GetValue("PermitLimit", 10);
        if (permit < 1) permit = 10;
        int queue = Math.Max(0, limit.GetValue("QueueLimit", 0));
        TimeSpan window = limit.GetValue("TimeWindow", TimeSpan.FromMinutes(1));
        if (window <= TimeSpan.Zero) window = TimeSpan.FromMinutes(1);

        Log.Information("Rate limiter: {PermitLimit} requests per {Window} " +
            "per user (or IP address), queue {QueueLimit}",
            permit, window, queue);

        services.AddSingleton<RateLimitNotifier>();
        services.AddRateLimiter(options =>
        {
            // partition per authenticated user name, or IP address
            options.GlobalLimiter = PartitionedRateLimiter
                .Create<HttpContext, string>(httpContext =>
                {
                    string key = httpContext.User.Identity?.IsAuthenticated == true
                        ? "user:" + httpContext.User.Identity.Name
                        : "ip:" + (httpContext.Connection.RemoteIpAddress?
                            .ToString() ?? "unknown");

                    return RateLimitPartition.GetFixedWindowLimiter(key,
                        _ => new FixedWindowRateLimiterOptions
                        {
                            AutoReplenishment = true,
                            PermitLimit = permit,
                            QueueLimit = queue,
                            QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                            Window = window
                        });
                });

            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = async (context, token) =>
            {
                HttpContext http = context.HttpContext;
                string client = http.User.Identity?.Name
                    ?? http.Connection.RemoteIpAddress?.ToString()
                    ?? "unknown";
                Log.Warning("Rate limit exceeded by {Client} on {Method} {Path}",
                    client, http.Request.Method, http.Request.Path);

                http.RequestServices.GetRequiredService<RateLimitNotifier>()
                    .Notify(client);

                string detail = "Too many requests. Please try again later.";
                if (context.Lease.TryGetMetadata(MetadataName.RetryAfter,
                    out TimeSpan retryAfter))
                {
                    http.Response.Headers.RetryAfter =
                        ((int)Math.Ceiling(retryAfter.TotalSeconds))
                        .ToString(CultureInfo.InvariantCulture);
                    detail = "Too many requests. Please try again after " +
                        $"{Math.Ceiling(retryAfter.TotalSeconds)} second(s).";
                }

                await Results.Problem(detail: detail,
                    statusCode: StatusCodes.Status429TooManyRequests)
                    .ExecuteAsync(http);
            };
        });
        return true;
    }

    private static string GetConnectionString(IConfiguration config,
        string name, string dbNameKey)
    {
        string template = config.GetConnectionString(name)
            ?? throw new InvalidOperationException(
                $"Missing connection string: {name}");
        string dbName = config.GetValue<string>(dbNameKey)
            ?? throw new InvalidOperationException(
                $"Missing configuration: {dbNameKey}");
        return string.Format(CultureInfo.InvariantCulture, template, dbName);
    }

    private static void ConfigureAuthServices(IServiceCollection services,
        IConfiguration config)
    {
        services.AddDbContext<ApplicationDbContext>(options =>
            options.UseNpgsql(GetConnectionString(config, "Auth",
                "DatabaseNames:Auth")));

        services.AddIdentity<NamedUser, IdentityRole>(options =>
            {
                // failed logins count towards lockout (via the auth controller)
                options.Lockout.MaxFailedAccessAttempts =
                    config.GetValue("Lockout:MaxFailedAccessAttempts", 5);
                options.Lockout.DefaultLockoutTimeSpan =
                    config.GetValue("Lockout:TimeSpan", TimeSpan.FromMinutes(5));
                options.Lockout.AllowedForNewUsers = true;
            })
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        // JWT bearer authentication with the same options used to issue
        // tokens (Jwt section): this fails at startup when the key is missing
        // or too short
        services.AddJwtBearerAuthentication(config);
#if DEBUG
        // show more information when troubleshooting JWT issues
        IdentityModelEventSource.ShowPII = true;
#endif
        services.AddScoped<IUserRepository<NamedUser>,
            UserRepository<NamedUser, IdentityRole>>();
    }

    private static void ConfigureMessagingServices(IServiceCollection services,
        IConfiguration config)
    {
        services.Configure<MessagingOptions>(config.GetSection("Messaging"));
        services.Configure<DotNetMailerOptions>(config.GetSection("Mailer"));
        services.AddSingleton(sp =>
            sp.GetRequiredService<IOptions<MessagingOptions>>().Value);
        services.AddSingleton(sp =>
            sp.GetRequiredService<IOptions<DotNetMailerOptions>>().Value);

        services.AddScoped<IMailerService, DotNetMailerService>();
        services.AddScoped<IMessageBuilderService, FileMessageBuilderService>();
    }

    private static void ConfigureBlobServices(IServiceCollection services,
        IConfiguration config)
    {
        string cs = GetConnectionString(config, "Default",
            "DatabaseNames:Data");

        // the data source pools connections and is shared by the store,
        // which is thread-safe; both are disposed by the container
        services.AddSingleton(sp => new NpgsqlDataSourceBuilder(cs)
            .UseLoggerFactory(sp.GetRequiredService<ILoggerFactory>())
            .Build());
        services.AddSingleton<ISimpleBlobStore>(sp =>
            new PgSqlSimpleBlobStore(sp.GetRequiredService<NpgsqlDataSource>()));

        services.AddHealthChecks()
            .AddCheck<BlobStoreHealthCheck>("blob-store", tags: ["db"]);
    }

    private static void ConfigureRequestLimits(WebApplicationBuilder builder)
    {
        long max = builder.Configuration.GetValue("Server:MaxRequestBodySize",
            DEFAULT_MAX_BODY_SIZE);
        Log.Information("Max request body size: {MaxRequestBodySize} B", max);

        builder.WebHost.ConfigureKestrel(o => o.Limits.MaxRequestBodySize = max);
        builder.Services.Configure<IISServerOptions>(
            o => o.MaxRequestBodySize = max);
        builder.Services.Configure<FormOptions>(
            o => o.MultipartBodyLengthLimit = max);
    }

    private static void ConfigureForwardedHeaders(IServiceCollection services,
        IConfiguration config)
    {
        services.Configure<ForwardedHeadersOptions>(options =>
        {
            options.ForwardedHeaders = ForwardedHeaders.XForwardedFor
                | ForwardedHeaders.XForwardedProto;

            // by default only loopback proxies are trusted: add the
            // reverse proxies in front of this service (e.g. in Docker)
            foreach (string proxy in config
                .GetSection("Server:ForwardedHeaders:KnownProxies")
                .Get<string[]>() ?? [])
            {
                options.KnownProxies.Add(IPAddress.Parse(proxy));
            }
            foreach (string network in config
                .GetSection("Server:ForwardedHeaders:KnownNetworks")
                .Get<string[]>() ?? [])
            {
                options.KnownIPNetworks.Add(System.Net.IPNetwork.Parse(network));
            }
        });
    }

    private static void ConfigureOpenApi(IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer((document, _, _) =>
            {
                document.Info.Title = "SimpleBLOB API";
                document.Components ??= new OpenApiComponents();
                document.Components.SecuritySchemes ??=
                    new Dictionary<string, IOpenApiSecurityScheme>();
                document.Components.SecuritySchemes["Bearer"] =
                    new OpenApiSecurityScheme
                    {
                        Type = SecuritySchemeType.Http,
                        Scheme = "bearer",
                        BearerFormat = "JWT",
                        Description = "JWT from api/auth/login"
                    };
                return Task.CompletedTask;
            });
        });
    }

    private static void ConfigureServices(WebApplicationBuilder builder,
        out bool rateLimiting)
    {
        IServiceCollection services = builder.Services;
        IConfiguration config = builder.Configuration;

        ConfigureRequestLimits(builder);
        ConfigureForwardedHeaders(services, config);
        ConfigureCorsServices(services, config);
        rateLimiting = ConfigureRateLimiterServices(services, config);
        ConfigureAuthServices(services, config);
        ConfigureMessagingServices(services, config);
        ConfigureBlobServices(services, config);

        services.AddControllers();
        services.AddProblemDetails();
        services.AddMemoryCache();
        ConfigureOpenApi(services);

        // non-generic logger, used by some library components
        services.AddSingleton(sp => sp.GetRequiredService<ILoggerFactory>()
            .CreateLogger("Logger"));
    }

    private static void WarnAboutUnsafeSettings(WebApplication app)
    {
        if (app.Environment.IsDevelopment()) return;

        IConfiguration config = app.Configuration;
        if (config.GetSection("StockUsers").GetChildren()
            .Any(u => u["Password"] == DEV_STOCK_PASSWORD))
        {
            Log.Warning("SECURITY: a stock user has the default password " +
                "published in the repository: set a different one " +
                "(e.g. env STOCKUSERS__0__PASSWORD)");
        }
    }
    #endregion

    #region Pipeline
    private static void ConfigurePipeline(WebApplication app,
        bool rateLimiting)
    {
        IConfiguration config = app.Configuration;

        app.UseForwardedHeaders();

        // one structured log entry for each request
        app.UseSerilogRequestLogging(options =>
        {
            options.MessageTemplate = "HTTP {RequestMethod} {RequestPath} " +
                "by {UserName} from {ClientIp} responded {StatusCode} " +
                "in {Elapsed:0.0} ms";
            options.EnrichDiagnosticContext = (diag, http) =>
            {
                diag.Set("UserName", http.User.Identity?.Name ?? "-");
                diag.Set("ClientIp",
                    http.Connection.RemoteIpAddress?.ToString() ?? "-");
                diag.Set("UserAgent", http.Request.Headers.UserAgent.ToString());
                diag.Set("RequestContentLength", http.Request.ContentLength);
            };
            options.GetLevel = (http, _, ex) =>
                ex != null || http.Response.StatusCode >= 500
                    ? LogEventLevel.Error
                    : http.Request.Path.StartsWithSegments("/healthz")
                        ? LogEventLevel.Verbose
                        : LogEventLevel.Information;
        });

        if (app.Environment.IsDevelopment())
        {
            app.UseDeveloperExceptionPage();
        }
        else
        {
            // unhandled exceptions become problem details (500)
            app.UseExceptionHandler();
            if (config.GetValue<bool>("Server:UseHSTS")) app.UseHsts();
        }

        if (config.GetValue<bool>("Server:UseHttpsRedirection"))
            app.UseHttpsRedirection();

        app.UseCors(CORS_POLICY);
        app.UseAuthentication();
        // after authentication, so that requests are partitioned by user
        if (rateLimiting) app.UseRateLimiter();
        app.UseAuthorization();

        app.MapControllers();
        app.MapHealthChecks("/healthz").DisableRateLimiting();
        app.MapOpenApi();
        app.MapScalarApiReference(options =>
        {
            options.WithTitle("SimpleBLOB API")
                   .AddPreferredSecuritySchemes("Bearer");
        });
    }
    #endregion

    /// <summary>
    /// Entry point.
    /// </summary>
    /// <param name="args">The arguments.</param>
    /// <returns>0 on success, 1 on fatal error.</returns>
    public static async Task<int> Main(string[] args)
    {
        // bootstrap logger, replaced by the configured one once built
        Log.Logger = new LoggerConfiguration()
            .MinimumLevel.Information()
            .Enrich.FromLogContext()
            .WriteTo.Console(formatProvider: CultureInfo.InvariantCulture)
            .CreateBootstrapLogger();

        try
        {
            WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
            Log.Information("Starting SimpleBLOB API {Version} " +
                "({Environment})",
                typeof(Program).Assembly.GetName().Version,
                builder.Environment.EnvironmentName);
            if (builder.Configuration.GetValue<bool>("DumpEnvironment"))
                DumpEnvironmentVars();

            ConfigureLogging(builder);
            ConfigureServices(builder, out bool rateLimiting);

            WebApplication app = builder.Build();
            WarnAboutUnsafeSettings(app);

            // create databases and seed accounts
            await app.SeedAsync(app.Lifetime.ApplicationStopping);

            ConfigurePipeline(app, rateLimiting);

            Log.Information("Running SimpleBLOB API");
            await app.RunAsync();
            return 0;
        }
        catch (Exception ex) when (ex is not HostAbortedException)
        {
            Log.Fatal(ex, "SimpleBLOB API host terminated unexpectedly");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
