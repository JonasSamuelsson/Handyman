using Handyman.AspNetCore.ApiVersioning;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;
using System.Linq;
using Xunit;

namespace Handyman.AspNetCore.Tests.ApiVersioning;

public class ServiceCollectionExtensionsTests
{
    [Fact]
    public void ShouldConfigureDefaultServices()
    {
        var services = new ServiceCollection();

        services.AddApiVersioning();

        var reader = services.Single(x => x.ServiceType == typeof(IApiVersionReader));
        reader.ImplementationType.ShouldBe(typeof(QueryStringApiVersionReader));
        reader.Lifetime.ShouldBe(ServiceLifetime.Singleton);
    }

    [Fact]
    public void ShouldUseOptionsConfiguredBeforeAddingApiVersioning()
    {
        var services = new ServiceCollection();
        services.Configure<ApiVersionOptions>(options => options.InvalidApiVersionStatusCode = StatusCodes.Status400BadRequest);
        services.AddApiVersioning();

        using var provider = services.BuildServiceProvider();

        provider.GetRequiredService<ApiVersionOptions>().InvalidApiVersionStatusCode.ShouldBe(StatusCodes.Status400BadRequest);
    }

    [Fact]
    public void ShouldUseInlineOptionsConfiguration()
    {
        var services = new ServiceCollection();
        services.AddApiVersioning(options => options.InvalidApiVersionStatusCode = StatusCodes.Status400BadRequest);

        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<ApiVersionOptions>>().Value;
        options.InvalidApiVersionStatusCode.ShouldBe(StatusCodes.Status400BadRequest);
        Assert.Same(options, provider.GetRequiredService<ApiVersionOptions>());
    }
}