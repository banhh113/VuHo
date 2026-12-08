namespace CLBVo.Helpers;

public static class PolicyVersionHelper
{
    public const string DefaultVersion = "1.0";

    public static string GetCurrent(IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(configuration);

        var version = configuration["PolicyVersion"]?.Trim();
        return string.IsNullOrWhiteSpace(version) ? DefaultVersion : version;
    }

    /// <summary>
    /// Policy versions are immutable identifiers. A consent is current only when
    /// its version exactly matches the configured version.
    /// </summary>
    public static bool IsLatestVersion(string? userVersion, string? currentVersion) =>
        !string.IsNullOrWhiteSpace(userVersion)
        && !string.IsNullOrWhiteSpace(currentVersion)
        && string.Equals(userVersion.Trim(), currentVersion.Trim(), StringComparison.Ordinal);
}
