# Handyman.AspNetCore

This package provides API versioning and ETag support for ASP.NET Core applications targeting .NET 8, 9, or 10.

[changelog](./changelog.md)

## API versioning

Add `ApiVersionAttribute` to controller actions to distinguish endpoints with the same HTTP method and route template by version. By default, the requested version comes from the `api-version` query parameter and uses the built-in `Major.Minor-PreRelease` scheme. You can register a custom reader or parser.

### Usage

Register API versioning and map controller endpoints with `MapControllers()`.

``` csharp
public void ConfigureServices(IServiceCollection services)
{
    services.AddApiVersioning();
}
```

Decorate endpoints with the `ApiVersionAttribute` to enable validation.

``` csharp
[ApiController, Route("api/values")]
public class ValuesController : ControllerBase
{
    [HttpGet, ApiVersion("1.0")]
    public string[] GetValuesV1()
    {
        return new[] { "one", "two" };
    }

    [HttpGet, ApiVersion("2.0")]
    public int[] GetValuesV2()
    {
        return new[] { 1, 2 };
    }
}
```

`GET /api/values?api-version=2.0` selects `GetValuesV2`. Version matching does not restore routes rejected by route constraints.

If version validation rejects all eligible routes, the response is `ProblemDetails` with `404 Not Found` by default. The detail lists distinct version labels from routes that were eligible before version validation. This error can occur if the version is malformed, unsupported, or required but missing.

`ApiVersionOptions` can be configured inline with `services.AddApiVersioning(options => ...)`, or separately before or after registering API versioning:

``` csharp
services.AddApiVersioning();
services.Configure<ApiVersionOptions>(options =>
    options.InvalidApiVersionStatusCode = StatusCodes.Status400BadRequest);
```

### Matcher policy order

`MatcherPolicyOrder` defaults to `0`. Lower values run first. To run version validation after a custom matcher policy that filters candidates at order `100`, configure `MatcherPolicyOrder = 101` at startup. This does not change endpoint priority or the configured fallback mode.

Keep version matching before MVC action constraints (order `100_000`) unless you intentionally want MVC to choose among candidates before checking the requested version. MVC can discard an action that would otherwise match the version.

### Unversioned endpoint fallback

`UnversionedEndpointFallback` controls whether endpoints without version metadata can handle a request that supplies a malformed or unsupported API version. It applies only when no eligible versioned endpoint accepts the supplied version. Eligibility is determined before version validation, so candidates rejected by path, method, or route constraints do not count.

| `UnversionedEndpointFallbackMode` | Only unversioned candidates are eligible | Versioned candidates are also eligible but reject the version |
| --- | --- | --- |
| `Disallow` (`0`, default) | Reject unversioned endpoints | Reject unversioned endpoints |
| `UnversionedOnly` (`1`) | Allow unversioned endpoints | Reject unversioned endpoints |
| `Allow` (`2`) | Allow unversioned endpoints | Allow unversioned endpoints |

For example, opt into `Allow` to let a lower-priority YARP endpoint handle versions not served by local controllers:

``` csharp
services.Configure<ApiVersionOptions>(options =>
    options.UnversionedEndpointFallback = UnversionedEndpointFallbackMode.Allow);
```

The mode does not change routing when the request omits the version or when a versioned candidate accepts it. `SuppressInvalidApiVersionResponse` is independent: set it to `true` to leave the request unmatched instead of returning a version error if version validation rejects all eligible candidates. Rejected endpoints remain ineligible. Fallback middleware can then handle the request; otherwise ASP.NET Core returns its normal `404 Not Found`. Suppression defaults to `false`.

### Versioning schemes

#### Major.Minor-PreRelease (default)

Declared and requested versions use one of these forms: `<major>`, `<major>.<minor>`, `<major>-<prerelease>`, or `<major>.<minor>-<prerelease>`. Major and minor contain digits; prerelease can contain letters, digits, and dots. Matching compares the full version text without regard to case: `1.0-RC` matches `1.0-rc`, but `1` does not match `1.0`.

#### Custom scheme

Register a custom `IApiVersionParser` implementation to use a different version scheme. This example matches literal version strings exactly.

``` csharp
public class LiteralApiVersionParser : IApiVersionParser
{
    public bool TryParse(string candidate, out IApiVersion version)
    {
        if (string.IsNullOrWhiteSpace(candidate))
        {
            version = null;
            return false;
        }

        version = new LiteralApiVersion { Text = candidate };
        return true;
    }
}

public class LiteralApiVersion : IApiVersion
{
    public string Text { get; set; }

    public bool IsMatch(IApiVersion other)
    {
        return other is LiteralApiVersion o && Text == o.Text;
    }
}
```

``` csharp
public void ConfigureServices(IServiceCollection services)
{
    services.AddSingleton<IApiVersionParser, LiteralApiVersionParser>();
    services.AddApiVersioning();
}
```

### Customize where to read requested version

Register a custom `IApiVersionReader` implementation in the service collection to change how to read the requested version.

``` csharp
public class HeaderApiVersionReader : IApiVersionReader
{
    private const string HeaderName = "X-Api-Version";

    public bool TryRead(HttpRequest httpRequest, out StringValues values)
    {
        return httpRequest.Headers.TryGetValue(HeaderName, out values);
    }
}
```

``` csharp
public void ConfigureServices(IServiceCollection services)
{
    services.AddSingleton<IApiVersionReader, HeaderApiVersionReader>();
    services.AddApiVersioning();
}
```

### Multiple versions per endpoint

It is possible to have a single endpoint support multiple versions by passing an array of strings to the `ApiVersionAttribute` constructor.

``` csharp
[HttpGet, ApiVersion(new[] { "1.0", "1.1" })]
public IEnumerable<string> GetValues()
{
    ...
}
```

### Model binding

Add a `string` parameter named `apiVersion` to receive the matched version text declared by the selected endpoint, not the raw request value. If the request omits the version, the binder supplies the selected endpoint's default, if any. Without a matched or default version, the binder leaves the parameter unset.

Registering API versioning reserves this parameter name case-insensitively for `string` parameters, even on unversioned actions. Use a different parameter name for normal MVC route or query binding.

``` csharp
[HttpGet, ApiVersion(new[] { "1.0", "1.1" })]
public IEnumerable<string> GetValues(string apiVersion)
{
    ...
}
```

### Optional versioning

Set `Optional = true` to let an endpoint match a request that omits its version. An explicit version must still match a declaration.

``` csharp
[HttpGet, ApiVersion("1.0", Optional = true)]
public IEnumerable<string> GetValues()
{
    ...
}
```

Endpoints with optional versioning can specify a default that matches a declared version under the configured version scheme. Model binding uses the matching declared version's text when the request omits the version.

``` csharp
[HttpGet, ApiVersion(new[] { "1.0", "1.1" }, Optional = true, DefaultVersion = "1.1")]
public IEnumerable<string> GetValues(string apiVersion)
{
    ...
}
```

### Known limitations

* **Dynamic controller routing:** Actions reached through `MapDynamicControllerRoute` can bypass API version validation because their version metadata may not be available when ASP.NET Core builds the route matcher. In that case, the `apiVersion` parameter is also left unset. Use attribute routing for actions that require version validation.
* **CORS preflight with header-based versioning:** Browsers list custom headers such as `X-Api-Version` in `Access-Control-Request-Headers` but do not send their values on preflight `OPTIONS` requests. An endpoint that requires a version can reject the preflight before its CORS policy is applied, preventing the browser from sending the actual request. The default `api-version` query parameter avoids this missing-header issue because it is part of the preflight URL.

## ETags

ETag support binds `If-Match` and `If-None-Match` request headers, compares tags with values such as SQL Server row versions, and writes the `ETag` response header.

### Setup

Register services with `AddETags()`. Place `UseETags()` after routing and before controller endpoints execute so it can validate headers for the selected endpoint.

``` csharp
var builder = WebApplication.CreateBuilder(args);
builder.Services.AddETags();

var app = builder.Build();
app.UseRouting();
app.UseETags();
app.MapControllers();
app.Run();
```

### Bind and validate request ETags

Use `ifMatch` or `ifMatchETag` to bind `If-Match`, or `ifNoneMatch` or `ifNoneMatchETag` to bind `If-None-Match`. Names are case-insensitive. To use a different parameter name, apply `[FromIfMatchHeader]` or `[FromIfNoneMatchHeader]` to a `string` parameter.

Middleware validates only headers bound by the selected action. It accepts a single weak tag such as `W/"abc"` or the wildcard `*`; strong tags and tag lists are not supported. An invalid bound header returns `400 Bad Request`. A missing bound `If-Match` returns `428 Precondition Required`; `If-None-Match` is optional.

``` csharp
[HttpPut]
public void Store(Payload payload, string ifMatchETag)
{
    ...
}

[HttpGet]
public Item Get([FromIfNoneMatchHeader] string? eTag)
{
    ...
}
```

### Compare ETags

Use `ETagUtility.Equals(...)` to compare tag values or `ETagUtility.EnsureEquals(...)` to reject a mismatch. `EnsureEquals` throws `PreconditionFailedException`, which `UseETags()` converts to `412 Precondition Failed`. Wildcard `*` matches any value. Middleware does not compare tags to the current resource or automatically return `304 Not Modified` for `If-None-Match`; handle that logic in your action.

``` csharp
public async Task UpdateItem(Item item, string eTag, CancellationToken cancellationToken)
{
   var dbItem = await _dbContext.Items.SingleAsync(x => x.Id == item.Id, cancellationToken);

   ETagUtility.EnsureEquals(eTag, item.RowVersion);

   dbItem.Name = item.Name;

   await _dbContext.SaveChangesAsync(cancellationToken);
}
```

### Generate ETags

Use `ETagUtility.ToETagValue(...)` to convert a byte array, such as a SQL Server row version, to an unquoted lowercase hexadecimal value. Use `ETagUtility.ToETag(...)` to include the weak tag wrapper. For example, bytes `{ 0, 1, 12, 123 }` produce `010c7b` or `W/"010c7b"`, respectively.

``` csharp
public async Task<Item> GetItem(int itemId, CancellationToken cancellationToken)
{
   var dbItem = await _dbContext.Items.SingleAsync(x => x.Id == itemId, cancellationToken);

   return new Item
   {
       Id = dbItem.Id,
       Name = dbItem.Name,
       ETag = ETagUtility.ToETagValue(dbItem.RowVersion)
   };
}
```

### Write the ETag response header

Use `Response.SetETagHeader(...)` to set the `ETag` header. It accepts a bare tag value or an already formatted weak tag and validates the resulting header.

``` csharp
[HttpGet("{id:int}")]
public async Task<Item> GetItem(int id)
{
    var item = await LoadItem(id);
    Response.SetETagHeader(item.ETag);
    return item;
}
```

### Backwards compatibility

Use the static `ETagUtility` class for conversions and comparisons. `AddETags()` still registers `IETagUtilities` for backwards compatibility.