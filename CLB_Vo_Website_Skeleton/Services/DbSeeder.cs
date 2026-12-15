using CLBVo.Data;
using CLBVo.Helpers;
using CLBVo.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Services;

public static class DbSeeder
{
    public static async Task SeedAsync(IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var configuration = scope.ServiceProvider.GetRequiredService<IConfiguration>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        // 1. Seed Roles
        string[] roles = { "Admin", "Staff", "Coach", "Member" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        foreach (var roleName in roles.Where(roleName => roleName != "Admin"))
        {
            var defaultPermissions = RolePermissionCatalog.DefaultPermissionsFor(roleName);
            var configured = await context.RolePermissions
                .Where(permission => permission.RoleName == roleName)
                .ToListAsync();
            var configuredKeys = configured.Select(permission => permission.PermissionKey).ToList();
            var missingPermissions = RolePermissionCatalog.All
                .GroupBy(permission => permission.Key, StringComparer.Ordinal)
                .Select(group => group.First())
                .Where(permission => !configuredKeys.Contains(permission.Key, StringComparer.Ordinal))
                .Select(permission => new RolePermission
            {
                RoleName = roleName,
                PermissionKey = permission.Key,
                IsEnabled = defaultPermissions.Contains(permission.Key, StringComparer.Ordinal)
            })
                .ToList();
            context.RolePermissions.AddRange(missingPermissions);

            // Bảo vệ nâng cấp DB cũ: các quyền Legacy đã bỏ khỏi mặc định Coach
            // (dashboard, class-management) được thu hồi trên mọi deploy, kể cả
            // khi Admin từng bật lại trước đó trong AdminRolePermissions —
            // HLV chỉ dùng /coach, không lọt vào /admin/*.
            if (roleName == "Coach")
            {
                // Mọi quyền quản trị /admin/* (dashboard, registrations, ...)
                // đều thu hồi: Coach chỉ dùng /coach + quyền người dùng thường.
                // Nhờ vậy thông báo quyền (vd đăng ký tập thử) không còn gửi
                // cho HLV rồi bấm vào bị AccessDenied.
                var revokedPermissionKeys = RolePermissionCatalog.All
                    .Select(permission => permission.Key)
                    .Except(RolePermissionCatalog.PermissionsForRole("Coach").Select(permission => permission.Key),
                        StringComparer.Ordinal)
                    .ToArray();
                foreach (var permission in configured.Where(p =>
                    revokedPermissionKeys.Contains(p.PermissionKey, StringComparer.Ordinal) && p.IsEnabled))
                {
                    permission.IsEnabled = false;
                }

                // HLV xem web + mua hàng như người dùng thường: ép bật các
                // quyền cơ bản này trên DB cũ (kể cả khi từng bị tắt tay).
                var ensuredPermissionKeys = new[] { "coach-schedule", "check-in", "shop-use", "member-payments", "member-feedback" };
                foreach (var permission in configured.Where(p =>
                    ensuredPermissionKeys.Contains(p.PermissionKey, StringComparer.Ordinal) && !p.IsEnabled))
                {
                    permission.IsEnabled = true;
                }
            }
        }
        await context.SaveChangesAsync();

        // 2. Seed Accounts
        await CreateUserIfNotExists(userManager, "admin@vuhoclb.vn", configuration["Seed:AdminPassword"], "Admin", logger);
        await CreateUserIfNotExists(userManager, "staff@vuhoclb.vn", configuration["Seed:StaffPassword"], "Staff", logger);
        var memberUser = await CreateUserIfNotExists(
            userManager, "member@vuhoclb.vn", configuration["Seed:MemberPassword"], "Member", logger);

        // 3. Seed Member profile
        if (memberUser != null && !await context.Members.AnyAsync(m => m.UserId == memberUser.Id))
        {
            context.Members.Add(new Member
            {
                FullName = "Nguyễn Văn Võ Sinh",
                UserId = memberUser.Id,
                Category = "Boxing",
                Role = "Võ sinh",
                Level = "Cơ bản",
                Description = "Thành viên mẫu của CLB."
            });
            await context.SaveChangesAsync();
        }

        // 4. Seed Gói tập (Training Packages)
        if (!await context.TrainingPackages.AnyAsync())
        {
            context.TrainingPackages.AddRange(
                new TrainingPackage
                {
                    Name = "Gói Cơ Bản",
                    SessionsPerWeek = "3 buổi/tuần",
                    PricePerMonth = 399000,
                    Benefits = "Tập luyện bài bản\nHướng dẫn kỹ thuật cơ bản\nCải thiện thể lực, sức khỏe",
                    Bonus3Months = "Bộ đồng phục CLB (trị giá 180K)",
                    Bonus6Months = "Tặng găng tập (trị giá 320K)",
                    Bonus12Months = "Đồng phục + găng tập (trị giá 500K)",
                    SortOrder = 1
                },
                new TrainingPackage
                {
                    Name = "Gói Nâng Cao",
                    SessionsPerWeek = "4 buổi/tuần",
                    PricePerMonth = 499000,
                    Benefits = "Tập luyện bài bản\nHướng dẫn kỹ thuật cao\nCải thiện thể lực, sức khỏe",
                    Bonus3Months = "Bộ đồng phục CLB (trị giá 180K)",
                    Bonus6Months = "Tặng găng tập (trị giá 320K)",
                    Bonus12Months = "Đồng phục + găng tập (trị giá 500K)",
                    SortOrder = 2
                }
            );
            await context.SaveChangesAsync();
        }

        if (!await context.BankAccounts.AnyAsync())
        {
            var bankCode = configuration["BankSettings:BankId"];
            var bankName = configuration["BankSettings:BankName"];
            var accountNumber = configuration["BankSettings:AccountNo"];
            var accountName = configuration["BankSettings:AccountName"];

            if (!string.IsNullOrWhiteSpace(bankCode)
                && !bankCode.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(accountNumber)
                && !accountNumber.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(accountName)
                && !accountName.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
            {
                context.BankAccounts.Add(new BankAccount
                {
                    BankCode = bankCode,
                    BankName = string.IsNullOrWhiteSpace(bankName) || bankName.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase)
                        ? $"Ngân hàng {bankCode}"
                        : bankName,
                    AccountNumber = accountNumber,
                    AccountName = accountName,
                    IsActive = true
                });
                await context.SaveChangesAsync();
            }
        }

        // 5. Seed Sản phẩm (Products)
        if (!await context.ProductCategories.AnyAsync())
        {
            var cat1 = new ProductCategory { Name = "Găng tay", SortOrder = 1 };
            var cat2 = new ProductCategory { Name = "Đồ tập", SortOrder = 2 };
            context.ProductCategories.AddRange(cat1, cat2);
            await context.SaveChangesAsync();

            context.Products.AddRange(
                new Product { CategoryId = cat1.Id, Name = "Găng Boxing Everlast", Price = 850000, Stock = 10, IsActive = true, Description = "Găng tập luyện chính hãng." },
                new Product { CategoryId = cat2.Id, Name = "Áo thun CLB Vũ Hổ", Price = 200000, Stock = 50, IsActive = true, Description = "Áo cotton thoáng mát." }
            );
            await context.SaveChangesAsync();
        }

        var productsWithoutOpeningMovement = await context.Products
            .Where(product => !context.InventoryMovements.Any(movement => movement.ProductId == product.Id
                && movement.Type == InventoryMovementType.Opening))
            .ToListAsync();
        if (productsWithoutOpeningMovement.Count > 0)
        {
            context.InventoryMovements.AddRange(productsWithoutOpeningMovement
                .Select(product => new InventoryMovement
                {
                    ProductId = product.Id,
                    ProductName = product.Name,
                    Type = InventoryMovementType.Opening,
                    QuantityDelta = product.Stock,
                    QuantityBefore = 0,
                    QuantityAfter = product.Stock,
                    Reason = "Số tồn ban đầu khi khởi tạo dữ liệu cửa hàng.",
                    ReferenceKey = $"seed:opening:{product.Id}",
                    CreatedAt = DateTime.UtcNow
                }));
            await context.SaveChangesAsync();
        }
    }

    private static async Task<IdentityUser?> CreateUserIfNotExists(
        UserManager<IdentityUser> userManager,
        string email,
        string? configuredPassword,
        string role,
        ILogger logger)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            var password = string.IsNullOrWhiteSpace(configuredPassword)
                ? PasswordHelper.GenerateRandomPassword()
                : configuredPassword;
            var generatedPassword = string.IsNullOrWhiteSpace(configuredPassword);
            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var result = await userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                logger.LogError("Không thể tạo tài khoản seed {Email}: {Errors}",
                    email, string.Join("; ", result.Errors.Select(error => error.Description)));
                return null;
            }

            var roleResult = await userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded)
                logger.LogError("Không thể gán role {Role} cho tài khoản seed {Email}: {Errors}",
                    role, email, string.Join("; ", roleResult.Errors.Select(error => error.Description)));

            if (generatedPassword)
                logger.LogWarning("Tài khoản seed {Email} đã được tạo với mật khẩu ngẫu nhiên.", email);
            else
                logger.LogInformation("Đã tạo tài khoản seed {Email}.", email);
        }
        else if (!await userManager.IsInRoleAsync(user, role))
        {
            var roleResult = await userManager.AddToRoleAsync(user, role);
            if (!roleResult.Succeeded)
                logger.LogError("Không thể gán role {Role} cho tài khoản seed {Email}: {Errors}",
                    role, email, string.Join("; ", roleResult.Errors.Select(error => error.Description)));
        }
        return user;
    }
}
