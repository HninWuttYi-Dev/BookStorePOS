using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;

namespace BookStorePOS.Database.AppDbContextModels;

public partial class AppDbContext : DbContext
{
    public AppDbContext()
    {
    }

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    public virtual DbSet<TblAuthor> TblAuthors { get; set; }

    public virtual DbSet<TblBook> TblBooks { get; set; }

    public virtual DbSet<TblBookEdition> TblBookEditions { get; set; }

    public virtual DbSet<TblEdition> TblEditions { get; set; }

    public virtual DbSet<TblGenre> TblGenres { get; set; }

    public virtual DbSet<TblNotification> TblNotifications { get; set; }

    public virtual DbSet<TblOrder> TblOrders { get; set; }

    public virtual DbSet<TblOrderItem> TblOrderItems { get; set; }

    public virtual DbSet<TblPasswordReset> TblPasswordResets { get; set; }

    public virtual DbSet<TblPaymentMethod> TblPaymentMethods { get; set; }

    public virtual DbSet<TblPermission> TblPermissions { get; set; }

    public virtual DbSet<TblRefreshToken> TblRefreshTokens { get; set; }

    public virtual DbSet<TblRole> TblRoles { get; set; }

    public virtual DbSet<TblRolePermission> TblRolePermissions { get; set; }

    public virtual DbSet<TblSystemSetting> TblSystemSettings { get; set; }

    public virtual DbSet<TblUser> TblUsers { get; set; }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
#warning To protect potentially sensitive information in your connection string, you should move it out of source code. You can avoid scaffolding the connection string by using the Name= syntax to read it from configuration - see https://go.microsoft.com/fwlink/?linkid=2131148. For more guidance on storing connection strings, see https://go.microsoft.com/fwlink/?LinkId=723263.
        => optionsBuilder.UseSqlServer("Server=.;Database=BookStore;User ID=sa;Password=sasa@123;TrustServerCertificate=True;");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<TblAuthor>(entity =>
        {
            entity.HasKey(e => e.AuthorId);

            entity.ToTable("TblAuthor");

            entity.HasIndex(e => e.AuthorName, "UIX_AuthorName")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.AuthorName).HasMaxLength(150);
            entity.Property(e => e.CreateAt)
                .HasDefaultValueSql("(getdate())", "DF_TblAuthor_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");
        });

        modelBuilder.Entity<TblBook>(entity =>
        {
            entity.HasKey(e => e.BookId);

            entity.ToTable("TblBook");

            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblBook_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.Title).HasMaxLength(255);
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblBook_UpdatedAt")
                .HasColumnType("datetime");

            entity.HasOne(d => d.Author).WithMany(p => p.TblBooks)
                .HasForeignKey(d => d.AuthorId)
                .HasConstraintName("Fk_Author");

            entity.HasOne(d => d.Genre).WithMany(p => p.TblBooks)
                .HasForeignKey(d => d.GenreId)
                .HasConstraintName("Fk_Genre");
        });

        modelBuilder.Entity<TblBookEdition>(entity =>
        {
            entity.HasKey(e => e.BookEditionId);

            entity.ToTable("TblBookEdition");

            entity.HasIndex(e => e.Isbn, "Idx_TblEdition_ISBN")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0) AND [ISBN] IS NOT NULL)");

            entity.Property(e => e.CoverImageUrl).HasMaxLength(500);
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblBookEdition_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.Isbn)
                .HasMaxLength(20)
                .HasColumnName("ISBN");
            entity.Property(e => e.Price).HasColumnType("decimal(18, 2)");
            entity.Property(e => e.PublishDate)
                .HasDefaultValueSql("(getdate())", "DF_TblBookEdition_PublishDate")
                .HasColumnType("datetime");
            entity.Property(e => e.Publisher).HasMaxLength(200);
            entity.Property(e => e.ReorderLevel).HasDefaultValue(5, "DF_TblBookEdition_ReorderLevel");
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblBookEdition_UpdatedAt")
                .HasColumnType("datetime");

            entity.HasOne(d => d.Book).WithMany(p => p.TblBookEditions)
                .HasForeignKey(d => d.BookId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookEdition_Book");

            entity.HasOne(d => d.Edition).WithMany(p => p.TblBookEditions)
                .HasForeignKey(d => d.EditionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_BookEdition_Edition");
        });

        modelBuilder.Entity<TblEdition>(entity =>
        {
            entity.HasKey(e => e.EditionId);

            entity.ToTable("TblEdition");

            entity.HasIndex(e => e.EditionName, "Idx_EditionName_Active")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblEdition_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.EditionName).HasMaxLength(50);
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");
        });

        modelBuilder.Entity<TblGenre>(entity =>
        {
            entity.HasKey(e => e.GenreId);

            entity.ToTable("TblGenre");

            entity.HasIndex(e => e.GenreName, "uidx_genrename")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblGenre_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.GenreName).HasMaxLength(50);
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");
        });

        modelBuilder.Entity<TblNotification>(entity =>
        {
            entity.HasKey(e => e.NotificationId).HasName("PK__TblNotif__20CF2E12D45EC6B7");

            entity.ToTable("TblNotification");

            entity.HasIndex(e => new { e.UserId, e.IsRead }, "IX_TblNotification_UserId_IsRead").HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_TblNotification_CreatedAt");
            entity.Property(e => e.Message).HasMaxLength(1000);
            entity.Property(e => e.TargetUrl).HasMaxLength(500);
            entity.Property(e => e.Title).HasMaxLength(200);
            entity.Property(e => e.Type).HasMaxLength(50);

            entity.HasOne(d => d.User).WithMany(p => p.TblNotifications)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TblNotification_User");
        });

        modelBuilder.Entity<TblOrder>(entity =>
        {
            entity.HasKey(e => e.OrderId);

            entity.ToTable("TblOrder");

            entity.HasIndex(e => e.CustomerId, "Idx_TblOrder_CustomerId");

            entity.HasIndex(e => e.OrderStatus, "Idx_TblOrder_OrderStatus");

            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblOrder_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.CustomerName).HasMaxLength(100);
            entity.Property(e => e.CustomerPhone).HasMaxLength(20);
            entity.Property(e => e.Notes).HasMaxLength(500);
            entity.Property(e => e.OrderDate)
                .HasDefaultValueSql("(getdate())", "DF_TblOrder_OrderDate")
                .HasColumnType("datetime");
            entity.Property(e => e.OrderSource)
                .HasMaxLength(20)
                .HasDefaultValue("POS", "DF_TblOrder_OrderSource");
            entity.Property(e => e.OrderStatus).HasDefaultValue((byte)2, "DF_TblOrder_OrderStatus");
            entity.Property(e => e.PaymentMethod).HasMaxLength(30);
            entity.Property(e => e.PaymentScreenshotUrl).HasMaxLength(500);
            entity.Property(e => e.RejectReason).HasMaxLength(500);
            entity.Property(e => e.ShippingAddress).HasMaxLength(500);
            entity.Property(e => e.TotalPrice).HasColumnType("decimal(10, 2)");
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");

            entity.HasOne(d => d.Customer).WithMany(p => p.TblOrders)
                .HasForeignKey(d => d.CustomerId)
                .HasConstraintName("FK_TblOrder_TblUser");
        });

        modelBuilder.Entity<TblOrderItem>(entity =>
        {
            entity.HasKey(e => e.OrderItemId);

            entity.ToTable("TblOrderItem");

            entity.HasIndex(e => e.BookEditionId, "IX_TblOrderItem_BookEditionId");

            entity.Property(e => e.Subtotal)
                .HasComputedColumnSql("(CONVERT([decimal](21,2),[Quantity]*[UnitPrice]))", true)
                .HasColumnType("decimal(21, 2)");
            entity.Property(e => e.UnitPrice).HasColumnType("decimal(10, 2)");

            entity.HasOne(d => d.BookEdition).WithMany(p => p.TblOrderItems)
                .HasForeignKey(d => d.BookEditionId)
                .HasConstraintName("FK_TblOrderItem_BookEditionId");

            entity.HasOne(d => d.Order).WithMany(p => p.TblOrderItems)
                .HasForeignKey(d => d.OrderId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_OrderItems_Orders");
        });

        modelBuilder.Entity<TblPasswordReset>(entity =>
        {
            entity.HasKey(e => e.PasswordResetId);

            entity.ToTable("TblPasswordReset");

            entity.Property(e => e.CreatedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_TblPasswordReset_CreatedAt");
            entity.Property(e => e.OtpCodeHash).HasMaxLength(255);

            entity.HasOne(d => d.User).WithMany(p => p.TblPasswordResets)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TblPasswordReset_User");
        });

        modelBuilder.Entity<TblPaymentMethod>(entity =>
        {
            entity.HasKey(e => e.PaymentMethodId);

            entity.ToTable("TblPaymentMethod");

            entity.HasIndex(e => e.PaymentCode, "UQ_TblPaymentMethod_PaymentCode").IsUnique();

            entity.Property(e => e.AccountName).HasMaxLength(100);
            entity.Property(e => e.AccountNumber).HasMaxLength(50);
            entity.Property(e => e.BadgeBg).HasMaxLength(30);
            entity.Property(e => e.BadgeCode).HasMaxLength(10);
            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblPaymentMethod_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.Description).HasMaxLength(255);
            entity.Property(e => e.IsActive).HasDefaultValue(true, "DF_TblPaymentMethod_IsActive");
            entity.Property(e => e.IsSlipRequired).HasDefaultValue(true, "DF_TblPaymentMethod_IsSlipRequired");
            entity.Property(e => e.PaymentCode).HasMaxLength(50);
            entity.Property(e => e.PaymentName).HasMaxLength(100);
            entity.Property(e => e.UpdatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblPaymentMethod_UpdatedAt")
                .HasColumnType("datetime");
        });

        modelBuilder.Entity<TblPermission>(entity =>
        {
            entity.HasKey(e => e.PermissionId);

            entity.ToTable("TblPermission");

            entity.HasIndex(e => e.PermissionName, "Idx_TblPermission_Name")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreateAt)
                .HasDefaultValueSql("(getdate())", "DF_TblPermission_CreateAt")
                .HasColumnType("datetime");
            entity.Property(e => e.Description).HasMaxLength(200);
            entity.Property(e => e.PermissionName).HasMaxLength(100);
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");
        });

        modelBuilder.Entity<TblRefreshToken>(entity =>
        {
            entity.HasKey(e => e.RefreshTokenId);

            entity.ToTable("TblRefreshToken");

            entity.HasIndex(e => e.Token, "Idx_TblRefreshToken_RefreshToken").IsUnique();

            entity.HasIndex(e => e.UserId, "Idx_TblRefreshToken_UserId");

            entity.Property(e => e.CreateAt)
                .HasDefaultValueSql("(getdate())", "DF_TblRefreshToken_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.RevokeAt).HasColumnType("datetime");
            entity.Property(e => e.Token).HasMaxLength(512);

            entity.HasOne(d => d.User).WithMany(p => p.TblRefreshTokens)
                .HasForeignKey(d => d.UserId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_TblRefreshToken_TblUser");
        });

        modelBuilder.Entity<TblRole>(entity =>
        {
            entity.HasKey(e => e.RoleId);

            entity.ToTable("TblRole");

            entity.HasIndex(e => e.RoleName, "Idx_TblRole_RoleName")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreateAt)
                .HasDefaultValueSql("(getdate())", "DF_TblRole_CreateAt")
                .HasColumnType("datetime");
            entity.Property(e => e.RoleName).HasMaxLength(50);
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");
        });

        modelBuilder.Entity<TblRolePermission>(entity =>
        {
            entity.HasKey(e => e.RolePermissionId);

            entity.ToTable("TblRolePermission");

            entity.HasIndex(e => new { e.RoleId, e.PermissionId }, "Idx_TblRolePermission_Role_Permission").IsUnique();

            entity.HasOne(d => d.Permission).WithMany(p => p.TblRolePermissions)
                .HasForeignKey(d => d.PermissionId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RolePermission_Permission");

            entity.HasOne(d => d.Role).WithMany(p => p.TblRolePermissions)
                .HasForeignKey(d => d.RoleId)
                .OnDelete(DeleteBehavior.ClientSetNull)
                .HasConstraintName("FK_RolePermission_Role");
        });

        modelBuilder.Entity<TblSystemSetting>(entity =>
        {
            entity.HasKey(e => e.SettingKey).HasName("PK__TblSyste__01E719AC30C6ACB6");

            entity.ToTable("TblSystemSetting");

            entity.Property(e => e.SettingKey).HasMaxLength(100);
            entity.Property(e => e.Description).HasMaxLength(255);
            entity.Property(e => e.UpdatedAt).HasDefaultValueSql("(sysutcdatetime())", "DF_TblSystemSetting_UpdatedAt");
        });

        modelBuilder.Entity<TblUser>(entity =>
        {
            entity.HasKey(e => e.UserId);

            entity.ToTable("TblUser");

            entity.HasIndex(e => e.Email, "Idx_TblUser_Email")
                .IsUnique()
                .HasFilter("([Email] IS NOT NULL AND [IsDeleted]=(0))");

            entity.HasIndex(e => e.Phone, "Idx_TblUser_Phone")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.HasIndex(e => e.Username, "Idx_TblUser_Username")
                .IsUnique()
                .HasFilter("([IsDeleted]=(0))");

            entity.Property(e => e.CreatedAt)
                .HasDefaultValueSql("(getdate())", "DF_TblUser_CreatedAt")
                .HasColumnType("datetime");
            entity.Property(e => e.Email).HasMaxLength(100);
            entity.Property(e => e.FullName).HasMaxLength(100);
            entity.Property(e => e.PasswordHash).HasMaxLength(255);
            entity.Property(e => e.Phone).HasMaxLength(20);
            entity.Property(e => e.UpdatedAt).HasColumnType("datetime");
            entity.Property(e => e.Username).HasMaxLength(20);

            entity.HasOne(d => d.Role).WithMany(p => p.TblUsers)
                .HasForeignKey(d => d.RoleId)
                .HasConstraintName("FK_TblUser_TblRole");
        });

        OnModelCreatingPartial(modelBuilder);
    }

    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);
}
