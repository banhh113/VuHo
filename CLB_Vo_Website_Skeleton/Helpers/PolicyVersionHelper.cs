namespace CLBVo.Helpers;

public static class PolicyVersionHelper
{
    public static string GetCurrent(IConfiguration configuration)
    {
        var version = configuration["PolicyVersion"];
        if (string.IsNullOrWhiteSpace(version))
            throw new InvalidOperationException("Cấu hình PolicyVersion chưa được thiết lập.");

        return version.Trim();
    }
}
