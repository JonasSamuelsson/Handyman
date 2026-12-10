using Microsoft.AspNetCore.Http;

namespace Handyman.AspNetCore.ApiVersioning;

public class ApiVersionOptions
{
    public int InvalidApiVersionStatusCode { get; set; } = StatusCodes.Status404NotFound;

    /// <summary>
    /// Controls fallback to endpoints without version metadata for unsupported or malformed versions.
    /// Does not affect requests that omit the version. Defaults to <see cref="UnversionedEndpointFallbackMode.Disallow"/>.
    /// </summary>
    public UnversionedEndpointFallbackMode UnversionedEndpointFallback { get; set; } = UnversionedEndpointFallbackMode.Disallow;

    /// <summary>
    /// Suppresses the version error response without changing which endpoints match.
    /// </summary>
    public bool SuppressInvalidApiVersionResponse { get; set; }
}