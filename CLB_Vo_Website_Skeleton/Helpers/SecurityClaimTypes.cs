namespace CLBVo.Helpers;

public static class SecurityClaimTypes
{
    public const string MustChangePassword = "must_change_password";
    public const string AdminFirstLoginUtc = "admin_first_login_utc";
    public const string StaffTwoFactorPrompted = "staff_two_factor_prompted";
}
