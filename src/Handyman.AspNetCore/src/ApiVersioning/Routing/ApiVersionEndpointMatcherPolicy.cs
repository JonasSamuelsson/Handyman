using Handyman.AspNetCore.ApiVersioning.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Matching;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Handyman.AspNetCore.ApiVersioning.Routing;

internal class ApiVersionEndpointMatcherPolicy : MatcherPolicy, IEndpointSelectorPolicy
{
    private static readonly ActionDescriptor EmptyActionDescriptor = new ActionDescriptor();
    private static readonly RouteData EmptyRouteData = new RouteData();

    private readonly IApiVersionReader _apiVersionReader;
    private readonly IApiVersionParser _apiVersionParser;
    private readonly ApiVersionOptions _apiVersionOptions;

    public ApiVersionEndpointMatcherPolicy(IApiVersionReader apiVersionReader, IApiVersionParser apiVersionParser, IOptions<ApiVersionOptions> apiVersionOptions)
    {
        _apiVersionReader = apiVersionReader;
        _apiVersionParser = apiVersionParser;
        _apiVersionOptions = apiVersionOptions.Value;
        Order = _apiVersionOptions.MatcherPolicyOrder;
    }

    public override int Order { get; }

    public bool AppliesToEndpoints(IReadOnlyList<Endpoint> endpoints)
    {
        foreach (var endpoint in endpoints)
        {
            // Strict mode also applies to unversioned routes, not framework-generated rejection endpoints.
            if (_apiVersionOptions.UnversionedEndpointFallback == UnversionedEndpointFallbackMode.Disallow && endpoint is RouteEndpoint)
                return true;

            var descriptor = endpoint.Metadata.GetMetadata<ApiVersionDescriptor>();

            if (descriptor is not null)
            {
                return true;
            }
        }

        return false;
    }

    public Task ApplyAsync(HttpContext httpContext, CandidateSet candidates)
    {
        var fallbackMode = _apiVersionOptions.UnversionedEndpointFallback;
        if (fallbackMode != UnversionedEndpointFallbackMode.Disallow && !HasValidVersionedCandidate(candidates))
            return Task.CompletedTask;

        IApiVersion requestedApiVersion = null;
        var hasRequestedApiVersion = _apiVersionReader.TryRead(httpContext.Request, out var values);
        var hasInvalidApiVersion = hasRequestedApiVersion && !_apiVersionParser.TryParse(values, out requestedApiVersion);
        var allowUnversioned = !hasRequestedApiVersion || fallbackMode == UnversionedEndpointFallbackMode.Allow;

        var shouldWriteErrorResponse = !_apiVersionOptions.SuppressInvalidApiVersionResponse;
        var hasUnversionedCandidate = false;
        var hasVersionMatch = false;
        ApiVersionFeature feature = null;
        List<ApiVersionDescriptor> rejectedDescriptors = null;

        for (var i = 0; i < candidates.Count; i++)
        {
            if (!candidates.IsValidCandidate(i))
                continue;

            var candidate = candidates[i];

            var descriptor = candidate.Endpoint.Metadata.GetMetadata<ApiVersionDescriptor>();

            if (descriptor is null)
            {
                hasUnversionedCandidate = true;
                continue;
            }

            if (hasInvalidApiVersion || !TryMatchVersion(descriptor, requestedApiVersion, out var matchedVersion))
            {
                candidates.SetValidity(i, false);
                if (shouldWriteErrorResponse && !hasVersionMatch)
                    (rejectedDescriptors ??= new List<ApiVersionDescriptor>()).Add(descriptor);
                continue;
            }

            hasVersionMatch = true;
            if (matchedVersion is not null)
                (feature ??= new ApiVersionFeature()).SetMatchedVersion(candidate.Endpoint, matchedVersion.Text);
        }

        httpContext.Features.Set(feature);

        if (hasVersionMatch || (hasUnversionedCandidate && allowUnversioned))
            return Task.CompletedTask;

        if (hasUnversionedCandidate)
        {
            // Only unversioned candidates can still be valid here.
            for (var i = 0; i < candidates.Count; i++)
                candidates.SetValidity(i, false);
        }

        if (shouldWriteErrorResponse && (rejectedDescriptors is not null || hasUnversionedCandidate))
        {
            IReadOnlyList<ApiVersionDescriptor> descriptors = rejectedDescriptors is null ? Array.Empty<ApiVersionDescriptor>() : rejectedDescriptors;
            WriteErrorResponse(httpContext, descriptors, _apiVersionOptions.InvalidApiVersionStatusCode);
        }

        return Task.CompletedTask;
    }

    private static bool TryMatchVersion(ApiVersionDescriptor descriptor, IApiVersion requestedApiVersion, out IApiVersion matchedVersion)
    {
        if (requestedApiVersion is null)
        {
            matchedVersion = descriptor.DefaultVersion;
            return descriptor.IsOptional;
        }

        foreach (var version in descriptor.Versions)
        {
            if (version.IsMatch(requestedApiVersion))
            {
                matchedVersion = version;
                return true;
            }
        }

        matchedVersion = null;
        return false;
    }

    private static bool HasValidVersionedCandidate(CandidateSet candidates)
    {
        for (var i = 0; i < candidates.Count; i++)
        {
            if (candidates.IsValidCandidate(i) && candidates[i].Endpoint.Metadata.GetMetadata<ApiVersionDescriptor>() is not null)
                return true;
        }

        return false;
    }

    private static void WriteErrorResponse(HttpContext httpContext, IReadOnlyList<ApiVersionDescriptor> rejectedDescriptors, int statusCode)
    {
        var actionResultExecutor = httpContext.RequestServices.GetRequiredService<IActionResultExecutor<ObjectResult>>();

        var routeData = httpContext.GetRouteData() ?? EmptyRouteData;
        var actionContext = new ActionContext(httpContext, routeData, EmptyActionDescriptor);

        var problemDetails = GetProblemDetails(rejectedDescriptors, statusCode);
        var result = new ObjectResult(problemDetails) { StatusCode = statusCode };

        var requestDelegate = new RequestDelegate(ctx => actionResultExecutor.ExecuteAsync(actionContext, result));

        var endpoint = new Endpoint(requestDelegate, EndpointMetadataCollection.Empty, default);

        httpContext.SetEndpoint(endpoint);
    }

    private static ProblemDetails GetProblemDetails(IReadOnlyList<ApiVersionDescriptor> rejectedDescriptors, int statusCode)
    {
        var versions = rejectedDescriptors
            .SelectMany(descriptor => descriptor.Versions)
            .Select(version => version.Text)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        var detail = versions.Length == 0
            ? "Invalid api version"
            : versions.Length == 1
                ? $"Supported api version is {versions[0]}."
                : $"Supported api versions are {string.Join(", ", versions)}.";

        return new ProblemDetails
        {
            Detail = detail,
            Status = statusCode,
            Title = ReasonPhrases.GetReasonPhrase(statusCode),
            Type = $"https://httpstatuses.com/{statusCode}"
        };
    }
}