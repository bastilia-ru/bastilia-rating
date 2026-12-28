using System.Net;
using Bastilia.Rating.Portal.Components;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Testcontainers.PostgreSql;

namespace Bastilia.Rating.UiTests.Hosting;

/// <summary>
/// Портал на настоящем Kestrel со своей базой PostgreSQL и вымышленными данными. Код портала тот же, что на проде;
/// подменены вход (<see cref="TestLogin"/>), внешние HTTP-вызовы (<see cref="ExternalServicesStub"/>) и выключены фоновые службы.
/// Адрес и база у каждого экземпляра свои, поэтому несколько копий друг другу не мешают.
/// </summary>
public sealed class PortalHost : IAsyncDisposable
{
    private readonly PostgreSqlContainer database;
    private readonly PortalFactory factory;

    private PortalHost(PostgreSqlContainer database, PortalFactory factory)
    {
        this.database = database;
        this.factory = factory;
    }

    public Uri BaseAddress { get; private set; } = null!;

    public IServiceProvider Services => factory.Services;

    /// <param name="port">0 — любой свободный.</param>
    /// <param name="settings">Настройки портала поверх appsettings.json.</param>
    public static async Task<PortalHost> Start(int port = 0, IReadOnlyDictionary<string, string>? settings = null)
    {
        // Версия — как в docker-compose.yml. База временная: держим в памяти и не ждём записи на диск.
        var database = new PostgreSqlBuilder("postgres:14.2")
            .WithTmpfsMount("/var/lib/postgresql/data")
            .WithCommand("-c", "fsync=off")
            .WithLogger(NullLogger.Instance)
            .Build();
        var factory = new PortalFactory(database, settings ?? new Dictionary<string, string>());
        var host = new PortalHost(database, factory);
        try
        {
            await database.StartAsync();

            factory.UseKestrel(options => options.Listen(IPAddress.Loopback, port));
            factory.StartServer();
            string address = factory.Services.GetRequiredService<IServer>().Features.GetRequiredFeature<IServerAddressesFeature>().Addresses.Single();
            host.BaseAddress = new Uri(address);

            await using var scope = factory.Services.CreateAsyncScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await context.Database.MigrateAsync();
            await SeedData.Fill(context);
            return host;
        }
        catch
        {
            await host.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await factory.DisposeAsync();
        await database.DisposeAsync();
    }

    private sealed class PortalFactory(PostgreSqlContainer database, IReadOnlyDictionary<string, string> settings) : WebApplicationFactory<App>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            // Не Development: иначе подхватятся user-secrets разработчика — настоящие база и бот.
            builder.UseEnvironment("UiTests");
            builder.UseStaticWebAssets();

            builder.UseSetting("Logging:Structured", "false");
            builder.UseSetting("Logging:LogLevel:Default", "Warning");
            builder.UseSetting("Logging:LogLevel:Microsoft", "Warning");
            builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore", "Error");
            // Kestrel слушает только http, а вне Development портал переводит всех на https
            builder.UseSetting("HttpsRedirection:Enabled", "false");
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }

            // После пользовательских настроек: наружу портал не ходит в любом случае.
            builder.UseSetting("ConnectionStrings:BastiliaRating", $"{database.GetConnectionString()};Include Error Detail=True");
            builder.UseSetting("SiteAdmin:AdminUserIds:0", SeedData.SiteAdminId.ToString());
            builder.UseSetting("JoinConnectOptions:UserName", "stub");
            builder.UseSetting("JoinConnectOptions:Password", "stub");
            builder.UseSetting("Telegram:Enabled", "false");

            builder.ConfigureTestServices(services =>
            {
                // Ночные задания, опрос Telegram, регистрация webhook. Остаётся только сам веб-сервер.
                foreach (var service in services
                    .Where(s => s.ServiceType == typeof(IHostedService) && s.ImplementationType?.Name != "GenericWebHostService")
                    .ToList())
                {
                    services.Remove(service);
                }

                services.AddSingleton<IHttpMessageHandlerBuilderFilter, ExternalServicesStub>();
                services.AddSingleton<IStartupFilter, TestLogin>();
                services.AddSingleton<IStartupFilter, HotReloadStub>();
            });
        }
    }
}
