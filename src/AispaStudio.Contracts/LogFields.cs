namespace AispaStudio.Contracts;

/// <summary>Field names of the JSON log files, the same in every program that writes or reads them.</summary>
public static class LogFields
{
    public const string Source = "Source";
    public const string Version = "Version";
    public const string Device = "Device";
    public const string TenantId = "TenantId";
    public const string UserId = "UserId";
    public const string CorrelationId = "CorrelationId";

    /// <summary>Request header that carries <see cref="CorrelationId"/> from a client to the API.</summary>
    public const string CorrelationIdHeader = "X-Correlation-Id";
}
