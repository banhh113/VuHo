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

        // 1. Seed Roles
        string[] roles = { "Admin", "Staff", "HLV", "Member" };
        foreach (var role in roles)
        {
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
        }

        foreach (var roleName in roles.Where(roleName => roleName != "Admin"))
        {
            if (await context.RolePermissions.AnyAsync(permission => permission.RoleName == roleName))
                continue;

            var defaultPermissions = RolePermissionCatalog.DefaultPermissionsFor(roleName);
            context.RolePermissions.AddRange(RolePermissionCatalog.All.Select(permission => new RolePermission
            {
                RoleName = roleName,
                PermissionKey = permission.Key,
                IsEnabled = defaultPermissions.Contains(permission.Key, StringComparer.Ordinal)
            }));
        }
        await context.SaveChangesAsync();

        // 2. Seed Accounts
        await CreateUserIfNotExists(userManager, "admin@vuhoclb.vn", "Admin@123", "Admin");
        await CreateUserIfNotExists(userManager, "staff@vuhoclb.vn", "Staff@123", "Staff");
        var memberUser = await CreateUserIfNotExists(userManager, "member@vuhoclb.vn", "Member@123", "Member");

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
            var accountNumber = configuration["BankSettings:AccountNo"];
            var accountName = configuration["BankSettings:AccountName"];

            if (!string.IsNullOrWhiteSpace(bankCode)
                && !string.IsNullOrWhiteSpace(accountNumber)
                && !string.IsNullOrWhiteSpace(accountName))
            {
                context.BankAccounts.Add(new BankAccount
                {
                    BankCode = bankCode,
                    BankName = configuration["BankSettings:BankName"] ?? $"Ngân hàng {bankCode}",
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
    }

    private static async Task<IdentityUser?> CreateUserIfNotExists(UserManager<IdentityUser> userManager, string email, string password, string role)
    {
        var user = await userManager.FindByEmailAsync(email);
        if (user == null)
        {
            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var result = await userManager.CreateAsync(user, password);
            if (result.Succeeded)
            {
                await userManager.AddToRoleAsync(user, role);
                Console.WriteLine($"[SEED] Đã tạo tài khoản {email} | Pass: {password}");
            }
        }
        return user;
    }
}