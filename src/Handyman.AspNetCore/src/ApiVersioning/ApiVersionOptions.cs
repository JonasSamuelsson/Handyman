using Microsoft.AspNetCore.Http;

namespace Handyman.AspNetCore.ApiVersioning;

public class ApiVersionOptions
{
    public int InvalidApiVersionStatusCode { get; set; } = StatusCodes.Status404NotFound;

    /// <summary>
    /// Suppresses the version error response without changing which endpoints match.
    /// </summary>
    public bool SuppressInvalidApiVersionResponse { get; set; }
}