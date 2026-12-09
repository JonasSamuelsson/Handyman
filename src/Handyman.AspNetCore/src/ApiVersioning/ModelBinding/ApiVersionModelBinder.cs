using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using System.Threading.Tasks;

namespace Handyman.AspNetCore.ApiVersioning.ModelBinding;

internal class ApiVersionModelBinder : IModelBinder
{
    public Task BindModelAsync(ModelBindingContext bindingContext)
    {
        var httpContext = bindingContext.HttpContext;
        var endpoint = httpContext.GetEndpoint();
        var feature = httpContext.Features.Get<ApiVersionFeature>();

        if (endpoint is not null && feature is not null && feature.TryGetMatchedVersion(endpoint, out var version))
        {
            bindingContext.Result = ModelBindingResult.Success(version);
        }

        return Task.CompletedTask;
    }
}