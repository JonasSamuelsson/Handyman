using Handyman.AspNetCore.ApiVersioning.Abstractions;
using Handyman.AspNetCore.ApiVersioning.MajorMinorPreReleaseVersionScheme;
using Handyman.AspNetCore.ApiVersioning.ModelBinding;
using Handyman.AspNetCore.ApiVersioning.Routing;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using System;
using System.Linq;

namespace Handyman.AspNetCore.ApiVersioning;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddApiVersioning(this IServiceCollection services)
    {
        if (services.Any(x => x.ServiceType == typeof(Sentinel)))
        {
            throw new InvalidOperationException("Api versioning has already been added.");
        }

        services.AddTransient<Sentinel>();

        services.AddOptions<ApiVersionOptions>()
            .Validate(options => Enum.IsDefined(options.UnversionedEndpointFallback), "UnversionedEndpointFallback must be a defined mode.");
        services.AddSingleton(sp => sp.GetRequiredService<IOptions<ApiVersionOptions>>().Value); // drop this on the next major version, it's only here for backwards compatibility with the old way of doing things
        services.AddSingleton<IActionDescriptorProvider, ApiVersionDescriptorProvider>();
        services.TryAddSingleton<IApiVersionParser, MajorMinorPreReleaseApiVersionParser>();
        services.TryAddSingleton<IApiVersionReader, QueryStringApiVersionReader>();
        services.AddSingleton<ApiVersionModelBinder>();
        services.AddControllers(mvcOptions => mvcOptions.ModelBinderProviders.Insert(0, new ApiVersionModelBinderProvider()));
        services.AddSingleton<MatcherPolicy, ApiVersionEndpointMatcherPolicy>();

        return services;
    }

    public static IServiceCollection AddApiVersioning(this IServiceCollection services, Action<ApiVersionOptions> configureOptions)
    {
        ArgumentNullException.ThrowIfNull(configureOptions);
        return services.AddApiVersioning().Configure(configureOptions);
    }

    private class Sentinel
    {
    }
}