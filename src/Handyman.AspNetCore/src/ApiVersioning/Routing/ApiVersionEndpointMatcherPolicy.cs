using Handyman.AspNetCore.ApiVersioning.Abstractions;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Matching;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Handyman.AspNetCore.ApiVersioning.Routing;

internal class ApiVersionEndpointMatcherPolicy : MatcherPolicy, IEndpointSelectorPolicy
{
    private static readonly ActionDescriptor EmptyActionDescriptor = new ActionDescriptor();
    private static readonly RouteData EmptyRouteData = new RouteData();

    private readonly IApiVersionReader _apiVersionReader;
    private readonly IApiVersionParser _apiVersionParser;
    private readonly ApiVersionOptions _apiVersionOptions;

    public ApiVersionEndpointMatcherPolicy(IApiVersionReader apiVersionReader, IApiVersionParser apiVersionParser, ApiVersionOptions apiVersionOptions)
    {
        _apiVersionReader = apiVersionReader;
        _apiVersionParser = apiVersionParser;
        _apiVersionOptions = apiVersionOptions;
    }

    public override int Order { get; } = 0;

    public bool AppliesToEndpoints(IReadOnlyList<Endpoint> endpoints)
    {
        foreach (var endpoint in endpoints)
        {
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
        if (!HasValidVersionedCandidate(candidates))
            return Task.CompletedTask;

        IApiVersion requestedApiVersion = null;

        if (_apiVersionReader.TryRead(httpContext.Request, out var values))
        {
            if (!_apiVersionParser.TryParse(values, out requestedApiVersion))
            {
                WriteErrorResponse(httpContext, candidates, _apiVersionOptions.InvalidApiVersionStatusCode);
                return Task.CompletedTask;
            }
        }

        var endpointFound = false;

        for (var i = 0; i < candidates.Count; i++)
        {
            if (!candidates.IsValidCandidate(i))
                continue;

            var candidate = candidates[i];

            var descriptor = candidate.Endpoint.Metadata.GetMetadata<ApiVersionDescriptor>();

            if (requestedApiVersion is null)
            {
                if (descriptor is null)
                {
                    endpointFound = true;
                }
                else if (descriptor.IsOptional)
                {
                    endpointFound = true;

                    if (descriptor.DefaultVersion is not null)
                    {
                        AddApiVersionFeature(httpContext, descriptor.DefaultVersion.Text);
                    }
                }
                else
                {
                    candidates.SetValidity(i, false);
                }

                continue;
            }

            if (descriptor is null)
                continue;

            IApiVersion matchedVersion = null;

            foreach (var version in descriptor.Versions)
            {
                if (!version.IsMatch(requestedApiVersion))
                    continue;

                matchedVersion = version;
                break;
            }

            if (matchedVersion is null)
            {
                candidates.SetValidity(i, false);
                continue;
            }

            endpointFound = true;
            AddApiVersionFeature(httpContext, matchedVersion.Text);
        }

        if (!endpointFound)
        {
            WriteErrorResponse(httpContext, candidates, _apiVersionOptions.InvalidApiVersionStatusCode);
        }

        return Task.CompletedTask;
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

    private static void WriteErrorResponse(HttpContext httpContext, CandidateSet candidates, int statusCode)
    {
        var actionResultExecutor = httpContext.RequestServices.GetRequiredService<IActionResultExecutor<ObjectResult>>();

        var routeData = httpContext.GetRouteData() ?? EmptyRouteData;
        var actionContext = new ActionContext(httpContext, routeData, EmptyActionDescriptor);

        var problemDetails = GetProblemDetails(candidates, statusCode);
        var result = new ObjectResult(problemDetails) { StatusCode = statusCode };

        var requestDelegate = new RequestDelegate(ctx => actionResultExecutor.ExecuteAsync(actionContext, result));

        var endpoint = new Endpoint(requestDelegate, EndpointMetadataCollection.Empty, default);

        httpContext.SetEndpoint(endpoint);
    }

    private static ProblemDetails GetProblemDetails(CandidateSet candidates, int statusCode)
    {
        var versions = new List<string>();

        for (var i = 0; i < candidates.Count; i++)
        {
            var descriptor = candidates[i].Endpoint.Metadata.GetMetadata<ApiVersionDescriptor>();

            if (descriptor is null)
                continue;

            foreach (var version in descriptor.Versions)
            {
                versions.Add(version.Text);
            }
        }

        var detail = versions.Count == 0
            ? "Invalid api version" // this should never happen but just in case...
            : versions.Count == 1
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

    private static void AddApiVersionFeature(HttpContext httpContext, string version)
    {
        httpContext.Features.Set(new ApiVersionFeature { MatchedVersion = version });
    }
}