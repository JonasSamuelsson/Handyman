namespace Handyman.AspNetCore.ApiVersioning;

/// <summary>
/// Controls fallback when a request supplies a version and no eligible versioned endpoint accepts it.
/// </summary>
public enum UnversionedEndpointFallbackMode
{
    /// <summary>Disallow fallback even if only unversioned endpoints were eligible.</summary>
    Disallow = 0,

    /// <summary>Allow fallback only if no versioned endpoint was eligible before version validation.</summary>
    UnversionedOnly = 1,

    /// <summary>Allow fallback even if eligible versioned endpoints rejected the supplied version.</summary>
    Allow = 2
}
