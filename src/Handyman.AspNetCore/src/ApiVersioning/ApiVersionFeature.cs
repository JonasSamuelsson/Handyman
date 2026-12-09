using Microsoft.AspNetCore.Http;
using System.Collections.Generic;

namespace Handyman.AspNetCore.ApiVersioning;

internal class ApiVersionFeature
{
    private readonly Dictionary<Endpoint, string> _matchedVersions = new Dictionary<Endpoint, string>(ReferenceEqualityComparer.Instance);

    internal void SetMatchedVersion(Endpoint endpoint, string version)
    {
        _matchedVersions[endpoint] = version;
    }

    internal bool TryGetMatchedVersion(Endpoint endpoint, out string version)
    {
        return _matchedVersions.TryGetValue(endpoint, out version);
    }
}