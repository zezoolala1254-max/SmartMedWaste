using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Smart_MedWaste.Data;
using Smart_MedWaste.Models;

namespace Smart_MedWaste.Tests;

// Starts the real application (the real Program, controllers, validation, filters and EF Core)
// against a throwaway SQLite file, so tests exercise the wiring and not only single classes.
public class TestWebAppFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@smartmedwaste.local";
    public const string AdminPassword = "Test12345!";

    private readonly string _dbPath = Path.Combine(Path.GetTempPath(), $"smartmedwaste-tests-{Guid.NewGuid():N}.db");

    public string ConnectionString => $"Data Source={_dbPath}";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Program seeds the roles and the admin account while starting up,
        // so the schema has to exist before the host is built.
        using(var schema = new ApplicationDbContext(
            new DbContextOptionsBuilder<ApplicationDbContext>().UseSqlite(ConnectionString).Options))
        {
            schema.Database.EnsureCreated();
        }

        builder.ConfigureAppConfiguration((_, configuration) =>
        {
            configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                ["AdminSettings:Email"] = AdminEmail,
                ["AdminSettings:Password"] = AdminPassword
            });
        });

        builder.ConfigureServices(services =>
        {
            // The application registers SQL Server. Remove every EF registration (the options,
            // the context and the SQL Server provider services) before adding SQLite, because a
            // service provider may only contain one database provider.
            foreach(var descriptor in services
                .Where(d => d.ServiceType == typeof(ApplicationDbContext)
                         || d.ServiceType.Namespace?.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal) == true)
                .ToList())
            {
                services.Remove(descriptor);
            }

            services.AddDbContext<ApplicationDbContext>(options => options.UseSqlite(ConnectionString));

            // Replace the cookie sign-in with the header driven test scheme.
            services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });

            // PostConfigure runs after Identity's own configuration, so the test scheme really is
            // the default one for every request and every [Authorize] check.
            services.PostConfigure<AuthenticationOptions>(options =>
            {
                options.DefaultScheme = TestAuthHandler.SchemeName;
                options.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                options.DefaultChallengeScheme = TestAuthHandler.SchemeName;
            });
        });
    }
}

// Signs a request in from the X-Test-User header, using a real account from the database.
// Controllers call UserManager.GetUserAsync(User), so the test user has to be a real user row:
// this gives the same behaviour as a signed-in cookie without posting the login form.
public class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string UserHeader = "X-Test-User";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var email = Request.Headers[UserHeader].FirstOrDefault();
        if(string.IsNullOrWhiteSpace(email))
            return AuthenticateResult.NoResult();

        var userManager = Context.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user = await userManager.FindByEmailAsync(email);
        if(user is null)
            return AuthenticateResult.Fail($"The test user {email} does not exist.");

        var roles = await userManager.GetRolesAsync(user);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id),
            new(ClaimTypes.Name, user.Email ?? email)
        };
        claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var identity = new ClaimsIdentity(claims, SchemeName);
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName));
    }
}
