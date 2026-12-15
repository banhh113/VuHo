using CLBVo.Models;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CLBVo.Data;

public class AppDbContext : IdentityDbContext<IdentityUser>, IDataProtectionKeyContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<DataProtectionKey> DataProtectionKeys { get; set; } = null!;

    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<ClubInfo> ClubInfos => Set<ClubInfo>();
    public DbSet<ClubEvent> Events => Set<ClubEvent>();
    public DbSet<GalleryImage> GalleryImages => Set<GalleryImage>();
    public DbSet<Member> Members => Set<Member>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<TimeSlot> TimeSlots => Set<TimeSlot>();
    public DbSet<ClubLocation> ClubLocations => Set<ClubLocation>();
    public DbSet<MartialArt> MartialArts => Set<MartialArt>();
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
    public DbSet<ClassScheduleMonthOverride> ClassScheduleMonthOverrides => Set<ClassScheduleMonthOverride>();
    public DbSet<ClassBooking> ClassBookings => Set<ClassBooking>();
    public DbSet<ClassEnrollment> ClassEnrollments => Set<ClassEnrollment>();
    public DbSet<ClassEnrollmentHistory> ClassEnrollmentHistories => Set<ClassEnrollmentHistory>();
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
    public DbSet<UserActivity> UserActivities => Set<UserActivity>();
    public DbSet<AttendanceQrState> AttendanceQrStates => Set<AttendanceQrState>();
    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();
    public DbSet<InventoryMovement> InventoryMovements => Set<InventoryMovement>();
    public DbSet<FinancialEntry> FinancialEntries => Set<FinancialEntry>();
    public DbSet<DiscountCode> DiscountCodes => Set<DiscountCode>();
    public DbSet<DiscountRedemption> DiscountRedemptions => Set<DiscountRedemption>();
    public DbSet<SubscriptionTransferRequest> SubscriptionTransferRequests => Set<SubscriptionTransferRequest>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiFaq> AiFaqs => Set<AiFaq>();
    public DbSet<AiChatMessage> AiChatMessages => Set<AiChatMessage>();
    public DbSet<AiAuditLog> AiAuditLogs => Set<AiAuditLog>();

    public override int SaveChanges()
    {
        EnsureConsentRecordsAreAppendOnly();
        return base.SaveChanges();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        EnsureConsentRecordsAreAppendOnly();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        EnsureConsentRecordsAreAppendOnly();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        EnsureConsentRecordsAreAppendOnly();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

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
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Order)
            .WithMany(o => o.Items)
            .HasForeignKey(oi => oi.OrderId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<OrderItem>()
            .HasOne(oi => oi.Product)
            .WithMany()
            .HasForeignKey(oi => oi.ProductId)
            .OnDelete(DeleteBehavior.SetNull);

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

        // AUD-01: liên kết gói được sinh từ PackagePayment + unique chống tạo trùng khi retry.
        modelBuilder.Entity<MemberSubscription>()
            .HasOne(ms => ms.SourcePayment)
            .WithMany()
            .HasForeignKey(ms => ms.SourcePaymentId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<MemberSubscription>()
            .HasIndex(ms => ms.SourcePaymentId)
            .IsUnique()
            .HasFilter("[SourcePaymentId] IS NOT NULL");

        // AUD-08: ProgressNote gắn đúng lớp tại thời điểm ghi nhận xét.
        modelBuilder.Entity<ProgressNote>()
            .HasOne(p => p.ClassSchedule)
            .WithMany()
            .HasForeignKey(p => p.ClassId)
            .OnDelete(DeleteBehavior.SetNull);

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
        modelBuilder.Entity<AttendanceRecord>()
            .HasOne(a => a.ClassSchedule)
            .WithMany()
            .HasForeignKey(a => a.ClassId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<AttendanceRecord>().HasIndex(a => a.ClassId);

        // CẤU HÌNH LỚP HỌC + XẾP LỚP VÕ SINH
        modelBuilder.Entity<ClassSchedule>()
            .HasIndex(c => c.ClassCode)
            .IsUnique()
            .HasFilter("[ClassCode] IS NOT NULL");
        modelBuilder.Entity<ClassSchedule>()
            .HasOne(c => c.ClubLocation)
            .WithMany()
            .HasForeignKey(c => c.ClubLocationId)
            .OnDelete(DeleteBehavior.SetNull);

        // Lịch theo ngày: ngoại lệ từng tháng của lớp (mỗi tháng tối đa 1 bản ghi)
        modelBuilder.Entity<ClassScheduleMonthOverride>()
            .HasOne(o => o.ClassSchedule)
            .WithMany(c => c.MonthOverrides)
            .HasForeignKey(o => o.ClassScheduleId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ClassScheduleMonthOverride>()
            .HasIndex(o => new { o.ClassScheduleId, o.MonthStart })
            .IsUnique();

        modelBuilder.Entity<ClassEnrollment>()
            .HasOne(e => e.ClassSchedule)
            .WithMany(c => c.Enrollments)
            .HasForeignKey(e => e.ClassId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ClassEnrollment>()
            .HasOne(e => e.Member)
            .WithMany()
            .HasForeignKey(e => e.MemberId)
            .OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<ClassEnrollment>().HasIndex(e => e.ClassId);
        modelBuilder.Entity<ClassEnrollment>().HasIndex(e => e.MemberId);
        // Một võ sinh chỉ có tối đa 1 enrollment Active — chống xếp trùng ở tầng DB
        modelBuilder.Entity<ClassEnrollment>()
            .HasIndex(e => e.MemberId)
            .IsUnique()
            .HasFilter("[Status] = 'Active'");
        modelBuilder.Entity<ClassEnrollment>()
            .HasIndex(e => new { e.ClassId, e.MemberId })
            .IsUnique()
            .HasFilter("[Status] = 'Active'");

        modelBuilder.Entity<ClassEnrollmentHistory>()
            .HasOne(h => h.Member)
            .WithMany()
            .HasForeignKey(h => h.MemberId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<ClassEnrollmentHistory>()
            .HasOne(h => h.FromClass)
            .WithMany()
            .HasForeignKey(h => h.FromClassId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<ClassEnrollmentHistory>()
            .HasOne(h => h.ToClass)
            .WithMany()
            .HasForeignKey(h => h.ToClassId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<ClassEnrollmentHistory>().HasIndex(h => h.MemberId);
        modelBuilder.Entity<ClassEnrollmentHistory>().HasIndex(h => h.CreatedAt);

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

        modelBuilder.Entity<PackagePayment>()
            .HasOne(p => p.LinkedOrder)
            .WithOne()
            .HasForeignKey<PackagePayment>(p => p.LinkedOrderId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<PackagePayment>()
            .HasIndex(p => p.LinkedOrderId)
            .IsUnique()
            .HasFilter("[LinkedOrderId] IS NOT NULL");

        modelBuilder.Entity<InventoryMovement>()
            .HasOne(movement => movement.Product)
            .WithMany()
            .HasForeignKey(movement => movement.ProductId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<InventoryMovement>().HasIndex(movement => new { movement.ProductId, movement.CreatedAt });
        modelBuilder.Entity<InventoryMovement>()
            .HasIndex(movement => movement.ReferenceKey)
            .IsUnique()
            .HasFilter("[ReferenceKey] IS NOT NULL");

        modelBuilder.Entity<FinancialEntry>().HasIndex(entry => new { entry.Status, entry.Type, entry.OccurredAt });
        modelBuilder.Entity<FinancialEntry>().HasIndex(entry => new { entry.CreatedByUserId, entry.CreatedAt });

        modelBuilder.Entity<DiscountCode>()
            .HasIndex(code => code.Code)
            .IsUnique();
        modelBuilder.Entity<DiscountCode>().HasIndex(code => new { code.IsActive, code.StartsAt, code.EndsAt });
        modelBuilder.Entity<DiscountRedemption>()
            .HasOne(redemption => redemption.DiscountCode)
            .WithMany(code => code.Redemptions)
            .HasForeignKey(redemption => redemption.DiscountCodeId)
            .OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<DiscountRedemption>()
            .HasOne(redemption => redemption.Order)
            .WithMany()
            .HasForeignKey(redemption => redemption.OrderId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<DiscountRedemption>()
            .HasOne(redemption => redemption.Member)
            .WithMany()
            .HasForeignKey(redemption => redemption.MemberId)
            .OnDelete(DeleteBehavior.SetNull);
        modelBuilder.Entity<DiscountRedemption>().HasIndex(redemption => redemption.OrderId).IsUnique();
        modelBuilder.Entity<DiscountRedemption>()
            .HasIndex(redemption => new { redemption.DiscountCodeId, redemption.MemberId, redemption.ReversedAt });

        modelBuilder.Entity<SubscriptionTransferRequest>()
            .HasOne(request => request.Subscription)
            .WithMany()
            .HasForeignKey(request => request.SubscriptionId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<SubscriptionTransferRequest>()
            .HasOne(request => request.FromMember)
            .WithMany()
            .HasForeignKey(request => request.FromMemberId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<SubscriptionTransferRequest>()
            .HasOne(request => request.ToMember)
            .WithMany()
            .HasForeignKey(request => request.ToMemberId)
            .OnDelete(DeleteBehavior.NoAction);
        modelBuilder.Entity<SubscriptionTransferRequest>()
            .HasIndex(request => new { request.SubscriptionId, request.Status });
        modelBuilder.Entity<SubscriptionTransferRequest>()
            .HasIndex(request => new { request.FromMemberId, request.Status });

        modelBuilder.Entity<Order>()
            .HasOne(order => order.DiscountCode)
            .WithMany()
            .HasForeignKey(order => order.DiscountCodeId)
            .OnDelete(DeleteBehavior.SetNull);

        modelBuilder.Entity<RolePermission>()
            .HasKey(permission => new { permission.RoleName, permission.PermissionKey });

        modelBuilder.Entity<Member>()
            .HasQueryFilter(member => !member.IsDeleted);

        modelBuilder.Entity<Product>()
            .HasQueryFilter(product => !product.IsDeleted);

        modelBuilder.Entity<AuditLog>()
            .HasIndex(log => log.CreatedAt);

        modelBuilder.Entity<ConsentRecord>()
            .HasOne(consent => consent.Registration)
            .WithMany()
            .HasForeignKey(consent => consent.RegistrationId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<ConsentRecord>()
            .HasOne(consent => consent.Member)
            .WithMany()
            .HasForeignKey(consent => consent.MemberId)
            .OnDelete(DeleteBehavior.NoAction);

        modelBuilder.Entity<ConsentRecord>()
            .HasIndex(consent => new { consent.MemberId, consent.ConsentType, consent.PolicyVersion });

        modelBuilder.Entity<ConsentRecord>()
            .HasIndex(consent => consent.RegistrationId);

        modelBuilder.Entity<AiConversation>(entity =>
        {
            entity.HasKey(conversation => conversation.Id);
            entity.Property(conversation => conversation.Scope).IsRequired().HasMaxLength(20);
            entity.Property(conversation => conversation.PageContext).HasMaxLength(200);
            entity.Property(conversation => conversation.SessionKey).HasMaxLength(120);
            entity.Property(conversation => conversation.Mode).IsRequired().HasMaxLength(10).HasDefaultValue("ai");
            entity.Property(conversation => conversation.AssignedToUserId).HasMaxLength(450);
            entity.Property(conversation => conversation.AssignedToName).HasMaxLength(200);
            entity.HasIndex(conversation => conversation.UserId);
            entity.HasIndex(conversation => conversation.SessionKey);
            entity.HasIndex(conversation => conversation.UpdatedAt);
            entity.HasIndex(conversation => new { conversation.Mode, conversation.UpdatedAt });
            entity.HasMany(conversation => conversation.Messages)
                .WithOne(message => message.Conversation)
                .HasForeignKey(message => message.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AiChatMessage>(entity =>
        {
            entity.HasKey(message => message.Id);
            entity.Property(message => message.Role).IsRequired().HasMaxLength(20);
            entity.Property(message => message.Text).IsRequired();
            entity.Property(message => message.SenderName).HasMaxLength(200);
            entity.HasIndex(message => new { message.ConversationId, message.CreatedAt });
        });

        modelBuilder.Entity<AiFaq>(entity =>
        {
            entity.HasKey(faq => faq.Id);
            entity.Property(faq => faq.Topic).IsRequired().HasMaxLength(200);
            entity.Property(faq => faq.Keywords).IsRequired();
            entity.Property(faq => faq.Answer).IsRequired();
            entity.Property(faq => faq.CreatedByUserId).HasMaxLength(450);
            entity.Property(faq => faq.UpdatedByUserId).HasMaxLength(450);
            entity.HasIndex(faq => new { faq.IsActive, faq.Priority });
        });
    }

    private void EnsureConsentRecordsAreAppendOnly()
    {
        var changedConsent = ChangeTracker.Entries<ConsentRecord>()
            .FirstOrDefault(entry => entry.State is EntityState.Modified or EntityState.Deleted);

        if (changedConsent != null)
            throw new InvalidOperationException("ConsentRecord chỉ được thêm mới; không được sửa hoặc xóa.");
    }
}
