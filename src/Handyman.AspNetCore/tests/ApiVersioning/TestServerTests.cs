using Handyman.AspNetCore.ApiVersioning;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Matching;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using Shouldly;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using Xunit;

namespace Handyman.AspNetCore.Tests.ApiVersioning;

[ApiController, Route("api-versioning")]
public class TestServerTests : ControllerBase
{
    [Theory]
    [InlineData("single-endpoint", "1.0", "Get1:1.0")]
    [InlineData("multiple-endpoints", "2.0", "Get2_0")]
    [InlineData("multiple-endpoints", "2.1", "Get2_1")]
    [InlineData("multiple-versions", "3.0", "Get3:3.0")]
    [InlineData("multiple-versions", "3.1", "Get3:3.1")]
    [InlineData("version-selection/latest", "5.0-RC", "GetLatest:5.0-rc")]
    [InlineData("version-selection/unversioned", "5.0-RC", "GetUnversioned:none")]
    [InlineData("version-fallback/abc", "7.0", "GetVersionedWithFallback:7.0")]
    public async Task ShouldInvokeCorrectEndpoint(string path, string apiVersion, string responseContent)
    {
        var client = await CreateTestClient();

        var response = await client.GetAsync($"api-versioning/{path}?api-version={apiVersion}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(responseContent);
    }

    [Theory]
    [InlineData("single-endpoint", "Get1:1.0")]
    [InlineData("multiple-endpoints", "Get2_0")]
    [InlineData("version-selection/latest", "GetLatest:5.0-rc")]
    [InlineData("version-selection/unversioned", "GetUnversioned:none")]
    public async Task ShouldSupportDefaultVersion(string path, string responseContent)
    {
        var client = await CreateTestClient();

        var response = await client.GetAsync($"api-versioning/{path}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(responseContent);
    }

    [Theory]
    [InlineData("")]
    [InlineData("?api-version=4.0")]
    public async Task ShouldNotReenableCandidateRejectedByRouteConstraint(string query)
    {
        var client = await CreateTestClient();

        var response = await client.GetAsync($"api-versioning/constrained/abc{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(nameof(GetAlphabeticId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("?api-version=4.0")]
    [InlineData("?api-version=x")]
    public async Task ShouldLeaveRequestUnmatchedWhenAllRouteConstraintsFail(string query)
    {
        var client = await CreateTestClient();

        var response = await client.GetAsync($"api-versioning/constrained/abc-123{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType.ShouldBeNull();
    }

    [Theory]
    [InlineData("single-endpoint", "api-version=x", "Supported api version is 1.0.")]
    [InlineData("multiple-endpoints", "api-version=x", "Supported api versions are 2.0, 2.1.", "Supported api versions are 2.1, 2.0.")]
    [InlineData("multiple-versions", "", "Supported api versions are 3.0, 3.1.")]
    [InlineData("multiple-versions", "api-version=x", "Supported api versions are 3.0, 3.1.")]
    [InlineData("constrained/abc", "api-version=x", "Supported api version is 4.0.")]
    [InlineData("constrained/abc", "api-version=4.1", "Supported api version is 4.0.")]
    [InlineData("version-fallback/abc", "api-version=x", "Supported api version is 7.0.")]
    [InlineData("version-fallback/abc", "api-version=99.0", "Supported api version is 7.0.")]
    [InlineData("version-fallback/123", "api-version=x", "Supported api version is 7.0.")]
    [InlineData("version-fallback/123", "api-version=99.0", "Supported api version is 7.0.")]
    [InlineData("unversioned-only/abc", "api-version=x", "Invalid api version")]
    [InlineData("unversioned-only/abc", "api-version=99.0", "Invalid api version")]
    [InlineData("constrained-fallback/abc", "api-version=4.1", "Invalid api version")]
    public async Task ShouldHandleUnsupportedApiVersion(string path, string query, params string[] errorDetails)
    {
        var client = await CreateTestClient();

        var response = await client.GetAsync($"api-versioning/{path}?{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType.CharSet.ShouldBe("utf-8");
        response.Content.Headers.ContentType.MediaType.ShouldBe("application/problem+json");

        var json = await response.Content.ReadAsStringAsync();
        var details = JsonConvert.DeserializeObject<ProblemDetails>(json);

        details.Detail.ShouldBeOneOf(errorDetails);
        details.Status.ShouldBe(StatusCodes.Status404NotFound);
        details.Type.ShouldBe("https://httpstatuses.com/404");
    }

    [Fact]
    public async Task ShouldUseInvalidApiVersionStatusCodeConfiguredSeparately()
    {
        using var client = await CreateTestClient(services =>
            services.Configure<ApiVersionOptions>(options => options.InvalidApiVersionStatusCode = StatusCodes.Status400BadRequest));

        using var response = await client.GetAsync("api-versioning/single-endpoint?api-version=x");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(null, HttpStatusCode.BadRequest)]
    [InlineData(101, HttpStatusCode.NotFound)]
    public async Task ShouldRunVersionValidationInConfiguredPolicyOrder(int? matcherPolicyOrder, HttpStatusCode expectedStatusCode)
    {
        using var client = await CreateTestClient(services =>
        {
            services.AddSingleton<MatcherPolicy>(new RejectCandidatesMatcherPolicy());
            services.Configure<ApiVersionOptions>(options =>
            {
                options.InvalidApiVersionStatusCode = StatusCodes.Status400BadRequest;
                if (matcherPolicyOrder.HasValue)
                    options.MatcherPolicyOrder = matcherPolicyOrder.Value;
            });
        });

        using var response = await client.GetAsync("api-versioning/single-endpoint?api-version=99.0");

        response.StatusCode.ShouldBe(expectedStatusCode);
    }

    [Theory]
    [InlineData("multiple-versions", "")]
    [InlineData("multiple-versions", "?api-version=x")]
    [InlineData("multiple-versions", "?api-version=99.0")]
    [InlineData("version-fallback/abc", "?api-version=x")]
    [InlineData("version-fallback/abc", "?api-version=99.0")]
    public async Task ShouldLeaveInvalidApiVersionUnmatchedWhenResponseIsSuppressed(string path, string query)
    {
        using var client = await CreateTestClient(services => services.Configure<ApiVersionOptions>(options =>
        {
            options.SuppressInvalidApiVersionResponse = true;
            options.InvalidApiVersionStatusCode = StatusCodes.Status400BadRequest;
        }));

        using var response = await client.GetAsync($"api-versioning/{path}{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType.ShouldBeNull();
    }

    [Theory]
    [InlineData("x")]
    [InlineData("99.0")]
    public async Task ShouldUseUnversionedFallbackWhenAllowed(string apiVersion)
    {
        using var client = await CreateTestClient(services => services.Configure<ApiVersionOptions>(options =>
            options.UnversionedEndpointFallback = UnversionedEndpointFallbackMode.Allow));

        using var response = await client.GetAsync($"api-versioning/version-fallback/abc?api-version={apiVersion}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(nameof(GetUnversionedFallback));
    }

    [Theory]
    [InlineData("unversioned-only/abc", "x")]
    [InlineData("unversioned-only/abc", "99.0")]
    [InlineData("constrained-fallback/abc", "4.1")]
    public async Task ShouldUseUnversionedFallbackWhenOnlyUnversionedEndpointsAreEligible(string path, string apiVersion)
    {
        using var client = await CreateTestClient(services => services.Configure<ApiVersionOptions>(options =>
            options.UnversionedEndpointFallback = UnversionedEndpointFallbackMode.UnversionedOnly));

        using var response = await client.GetAsync($"api-versioning/{path}?api-version={apiVersion}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(nameof(GetUnversionedFallback));
    }

    [Theory]
    [InlineData("unversioned-only/abc", "", "GetUnversionedFallback")]
    [InlineData("version-fallback/abc", "", "GetUnversionedFallback")]
    [InlineData("version-fallback/abc", "?api-version=7.0", "GetVersionedWithFallback:7.0")]
    [InlineData("version-selection/unversioned", "?api-version=5.0-RC", "GetUnversioned:none")]
    public async Task ShouldPreserveNormalRoutingWhenRequestDoesNotNeedFallback(string path, string query, string responseContent)
    {
        using var client = await CreateTestClient();

        using var response = await client.GetAsync($"api-versioning/{path}{query}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldBe(responseContent);
    }

    [Fact]
    public async Task ShouldPreserveMethodNotAllowedWhenUnversionedFallbackIsDisallowed()
    {
        using var client = await CreateTestClient();

        using var response = await client.PostAsync("api-versioning/unversioned-only/abc?api-version=99.0", null);

        response.StatusCode.ShouldBe(HttpStatusCode.MethodNotAllowed);
    }

    private static async Task<HttpClient> CreateTestClient(Action<IServiceCollection> configureServices = null)
    {
        var builder = new HostBuilder()
            .ConfigureWebHost(webHost =>
            {
                webHost.UseTestServer();
                webHost.UseStartup<Startup>();
                if (configureServices is not null)
                    webHost.ConfigureTestServices(configureServices);
            });

        var host = await builder.StartAsync();

        var client = host.GetTestClient();
        return client;
    }

    private sealed class RejectCandidatesMatcherPolicy : MatcherPolicy, IEndpointSelectorPolicy
    {
        public override int Order => 100;

        public bool AppliesToEndpoints(IReadOnlyList<Endpoint> endpoints) => true;

        public Task ApplyAsync(HttpContext httpContext, CandidateSet candidates)
        {
            for (var i = 0; i < candidates.Count; i++)
                candidates.SetValidity(i, false);

            return Task.CompletedTask;
        }
    }

    public class Startup
    {
        public void ConfigureServices(IServiceCollection services)
        {
            services.AddApiVersioning();
            services.AddControllers();
        }

        public void Configure(IApplicationBuilder app)
        {
            app.UseRouting();
            app.UseEndpoints(endpoints => endpoints.MapControllers());
        }
    }

    [HttpGet("single-endpoint"), ApiVersion("1.0", DefaultVersion = "1.0", Optional = true)]
    public string Get1(string apiVersion)
    {
        return $"Get1:{apiVersion}";
    }

    [HttpGet("multiple-endpoints"), ApiVersion("2.0", DefaultVersion = "2.0", Optional = true)]
    public string Get2_0()
    {
        return "Get2_0";
    }

    [HttpGet("multiple-endpoints"), ApiVersion("2.1")]
    public string Get2_1()
    {
        return "Get2_1";
    }

    [HttpGet("multiple-versions"), ApiVersion(new[] { "3.0", "3.1" })]
    public string Get3(string apiVersion)
    {
        return $"Get3:{apiVersion}";
    }

    [HttpGet("multiple-versions", Order = 1), ApiVersion("3.1")]
    public string Get3Fallback()
    {
        return nameof(Get3Fallback);
    }

    [HttpGet("constrained/{id:int}"), ApiVersion("4.1", Optional = true)]
    [HttpGet("constrained-fallback/{id:int}")]
    public string GetNumericId()
    {
        return nameof(GetNumericId);
    }

    [HttpGet("constrained/{id:alpha}"), ApiVersion("4.0", Optional = true)]
    public string GetAlphabeticId()
    {
        return nameof(GetAlphabeticId);
    }

    [HttpGet("version-selection/latest"), ApiVersion("5.0-rc", DefaultVersion = "5.0-RC", Optional = true)]
    public string GetLatest(string apiVersion)
    {
        return $"GetLatest:{apiVersion}";
    }

    [HttpGet("version-selection/{id}"), ApiVersion(new[] { "5.0-RC", "6.0" }, DefaultVersion = "6.0", Optional = true)]
    public string GetById()
    {
        return nameof(GetById);
    }

    [HttpGet("version-selection/unversioned")]
    public string GetUnversioned(string apiVersion = null)
    {
        return $"GetUnversioned:{apiVersion ?? "none"}";
    }

    [HttpGet("version-fallback/{id}"), ApiVersion("7.0")]
    public string GetVersionedWithFallback(string apiVersion)
    {
        return $"GetVersionedWithFallback:{apiVersion}";
    }

    [HttpGet("version-fallback/{id:alpha}", Order = 1)]
    [HttpGet("unversioned-only/{id:alpha}")]
    [HttpGet("constrained-fallback/{id:alpha}")]
    public string GetUnversionedFallback()
    {
        return nameof(GetUnversionedFallback);
    }
}