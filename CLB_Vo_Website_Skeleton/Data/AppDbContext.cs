using CLBVo.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Data;

public class AppDbContext : IdentityDbContext<IdentityUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<ClubInfo> ClubInfos => Set<ClubInfo>();
    public DbSet<ClubEvent> Events => Set<ClubEvent>();
    public DbSet<GalleryImage> GalleryImages => Set<GalleryImage>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<ClubLocation> ClubLocations => Set<ClubLocation>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<TournamentResult> TournamentResults => Set<TournamentResult>();
    public DbSet<SocialLink> SocialLinks => Set<SocialLink>();

    // CỬA HÀNG
    public DbSet<ProductCategory> ProductCategories => Set<ProductCategory>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();

    // GÓI TẬP
    public DbSet<TrainingPackage> TrainingPackages => Set<TrainingPackage>();

    // THÔNG BÁO
    public DbSet<Notification> Notifications => Set<Notification>();

    // ĐẶT CHỖ & ĐIỂM DANH
    public DbSet<ClassSchedule> ClassSchedules => Set<ClassSchedule>();
    public DbSet<ClassBooking> ClassBookings => Set<ClassBooking>();
    public DbSet<AttendanceRecord> AttendanceRecords => Set<AttendanceRecord>();

    // ĐÁNH GIÁ & TIẾN BỘ
    public DbSet<Feedback> Feedbacks => Set<Feedback>();
    public DbSet<ProgressNote> ProgressNotes => Set<ProgressNote>();
    public DbSet<MemberSubscription> MemberSubscriptions => Set<MemberSubscription>();
    public DbSet<PauseRequest> PauseRequests => Set<PauseRequest>();
    public DbSet<BankAccount> BankAccounts => Set<BankAccount>();
    public DbSet<PackagePayment> PackagePayments => Set<PackagePayment>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<AttendanceQrState> AttendanceQrStates => Set<AttendanceQrState>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<TournamentResult>()
            .HasOne(r => r.Tournament)
            .WithMany(t => t.Results)
            .HasForeignKey(r => r.TournamentId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TournamentResult>()
            .HasOne(r => r.Member)
            .WithMany()
            .HasForeignKey(r => r.MemberId)
            .OnDelete(DeleteBehavior.SetNull);

        // CẤU HÌNH CỬA HÀNG
        modelBuilder.Entity<Product>()
            .HasOne(p => p.Category)
            .WithMany(c => c.Products)
            .HasForeignKey(p => p.CategoryId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Order>()
            .HasOne(o => o.Member)
            .WithMany()
            .HasForeignKey(o => o.MemberId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Order)
            .WithMany(o => o.Items)
            .HasForeignKey(oi => oi.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Product)
            .WithMany()
            .HasForeignKey(oi => oi.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        // CẤU HÌNH GÓI TẬP
        modelBuilder.Entity<MemberSubscription>()
            .HasOne(ms => ms.Member)
            .WithMany()
            .HasForeignKey(ms => ms.MemberId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MemberSubscription>()
            .HasOne(ms => ms.Package)
            .WithMany()
            .HasForeignKey(ms => ms.PackageId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<PauseRequest>()
            .HasOne(request => request.Member)
            .WithMany()
            .HasForeignKey(request => request.MemberId)
            .OnDelete(DeleteBehavior.NoAction);

        // CẤU HÌNH ĐIỂM DANH (ĐÃ SỬA THÀNH NoAction)
        modelBuilder.Entity<AttendanceRecord>()
            .HasOne(a => a.MemberSubscription)
            .WithMany()
            .HasForeignKey(a => a.MemberSubscriptionId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<BankAccount>()
            .HasIndex(b => b.IsActive)
            .IsUnique()
            .HasFilter("[IsActive] = 1");

        modelBuilder.Entity<PackagePayment>()
            .HasIndex(p => p.ReferenceCode)
            .IsUnique();

        modelBuilder.Entity<PackagePayment>()
            .HasOne(p => p.Member)
            .WithMany()
            .HasForeignKey(p => p.MemberId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<PackagePayment>()
            .HasOne(p => p.Package)
            .WithMany()
            .HasForeignKey(p => p.PackageId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<RolePermission>()
            .HasKey(permission => new { permission.RoleName, permission.PermissionKey });

        modelBuilder.Entity<Member>()
            .HasQueryFilter(member => !member.IsDeleted);

        modelBuilder.Entity<Product>()
            .HasQueryFilter(product => !product.IsDeleted);

        modelBuilder.Entity<AuditLog>()
            .HasIndex(log => log.CreatedAt);
    }
}