using Microsoft.AspNetCore.Http;

namespace Handyman.AspNetCore.ApiVersioning;

public class ApiVersionOptions
{
    public int InvalidApiVersionStatusCode { get; set; } = StatusCodes.Status404NotFound;
}