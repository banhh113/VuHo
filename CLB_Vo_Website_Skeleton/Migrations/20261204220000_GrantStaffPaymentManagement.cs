using CLBVo.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CLBVo.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261204220000_GrantStaffPaymentManagement")]
public partial class GrantStaffPaymentManagement : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            IF NOT EXISTS (
                SELECT 1
                FROM [RolePermissions]
                WHERE [RoleName] = N'Staff'
                  AND [PermissionKey] = N'payment-management'
            )
            BEGIN
                INSERT INTO [RolePermissions] ([RoleName], [PermissionKey], [IsEnabled])
                VALUES (N'Staff', N'payment-management', 1);
            END
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DELETE FROM [RolePermissions]
            WHERE [RoleName] = N'Staff'
              AND [PermissionKey] = N'payment-management';
            """);
    }

    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
        modelBuilder
            .HasAnnotation("ProductVersion", "10.0.12")
            .HasAnnotation("Relational:MaxIdentifierLength", 128);

        SqlServerModelBuilderExtensions.UseIdentityColumns(modelBuilder);
    }
}
