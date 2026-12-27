using Bastilia.Rating.Portal.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Bastilia.Rating.Tests;

/// <summary>Временный флаг отказа от Bootstrap, удаляется вместе с ним в #357.</summary>
public class UiStylesOptionsTests
{
    [Fact]
    public void DefaultAppSettings_KeepBootstrap()
        => GetOptions(TelegramTransportConfigurationTests.LoadDefaultAppSettings())
            .WithoutBootstrap.ShouldBeFalse();

    [Fact]
    public void FlagInConfiguration_DisablesBootstrap()
        => GetOptions(new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?> { ["UiStyles:WithoutBootstrap"] = "true" })
                .Build())
            .WithoutBootstrap.ShouldBeTrue();

    private static UiStylesOptions GetOptions(IConfiguration configuration)
    {
        var services = new ServiceCollection();
        services.AddSingleton(configuration);
        services.AddUiStyles();
        using var provider = services.BuildServiceProvider();
        return provider.GetRequiredService<IOptions<UiStylesOptions>>().Value;
    }
}
