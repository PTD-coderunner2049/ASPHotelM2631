using ASPHotelM2631.Domain.Entities;
using ASPHotelM2631.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace ASPHotelM2631.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options)
    : IdentityDbContext<ApplicationUser>(options)
{
    public DbSet<EmailOtp> EmailOtps => Set<EmailOtp>();
    public DbSet<Guest> Guests => Set<Guest>();
    public DbSet<RoomType> RoomTypes => Set<RoomType>();
    public DbSet<SeasonalRate> SeasonalRates => Set<SeasonalRate>();
    public DbSet<Room> Rooms => Set<Room>();
    public DbSet<RoomIncident> RoomIncidents => Set<RoomIncident>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServiceUsage> ServiceUsages => Set<ServiceUsage>();
    public DbSet<Invoice> Invoices => Set<Invoice>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Keep this call so ASP.NET Identity tables are included in the model.
        base.OnModelCreating(builder);

        builder.Entity<ActivityLog>(entity =>
        {
            entity.HasKey(log => log.ActivityLogId);
            entity.Property(log => log.UserId).HasMaxLength(450);
            entity.Property(log => log.ActivityType).HasMaxLength(32).IsRequired();
            entity.Property(log => log.ActionName).HasMaxLength(256).IsRequired();
            entity.Property(log => log.HttpMethod).HasMaxLength(16).IsRequired();
            entity.Property(log => log.RequestPath).HasMaxLength(2048).IsRequired();
            entity.Property(log => log.IpAddress).HasMaxLength(64);
            entity.Property(log => log.UserAgent).HasMaxLength(1024);
            entity.HasIndex(log => new { log.UserId, log.CreatedAtUtc });
            entity.HasIndex(log => log.CreatedAtUtc);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(log => log.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<EmailOtp>(entity =>
        {
            entity.HasKey(otp => otp.Id);
            entity.Property(otp => otp.CodeHash).HasMaxLength(64).IsRequired();
            entity.HasIndex(otp => otp.UserId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(otp => otp.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Guest>(entity =>
        {
            entity.HasKey(guest => guest.GuestId);
            entity.Property(guest => guest.FullName).HasMaxLength(150).IsRequired();
            entity.Property(guest => guest.Phone).HasMaxLength(20);
            entity.Property(guest => guest.Email).HasMaxLength(256);
            entity.Property(guest => guest.IdNumber).HasMaxLength(50);
            entity.Property(guest => guest.UserId).HasMaxLength(450);
            entity.HasIndex(guest => guest.UserId)
                .IsUnique()
                .HasFilter("[UserId] IS NOT NULL");
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(guest => guest.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RoomType>(entity =>
        {
            entity.Property(roomType => roomType.Id).HasColumnName("RoomTypeId");
            entity.Property(roomType => roomType.Name).HasMaxLength(100).IsRequired();
            entity.Property(roomType => roomType.Description).HasMaxLength(1000);
            entity.Property(roomType => roomType.Amenities).HasMaxLength(1000).IsRequired();
            entity.Property(roomType => roomType.ImageUrl).HasMaxLength(2048);
            entity.Property(roomType => roomType.BasePrice).HasPrecision(18, 2);
        });

        builder.Entity<SeasonalRate>(entity =>
        {
            entity.Property(rate => rate.NightlyRate).HasPrecision(18, 2);
            entity.HasIndex(rate => new { rate.RoomTypeId, rate.Start, rate.End });
            entity.HasOne<RoomType>().WithMany().HasForeignKey(rate => rate.RoomTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_SeasonalRate_Dates", "[End] >= [Start]");
                table.HasCheckConstraint("CK_SeasonalRate_Price", "[NightlyRate] >= 0");
            });
        });

        builder.Entity<Room>(entity =>
        {
            entity.Property(room => room.Id).HasColumnName("RoomId");
            entity.Property(room => room.RoomNumber).HasMaxLength(20).IsRequired();
            entity.HasIndex(room => room.RoomNumber).IsUnique();
            entity.Property(room => room.Status).HasConversion<string>().HasMaxLength(20);
            entity.HasOne(room => room.RoomType)
                .WithMany(roomType => roomType.Rooms)
                .HasForeignKey(room => room.RoomTypeId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<RoomIncident>(entity =>
        {
            entity.Property(incident => incident.Id).HasColumnName("RoomIncidentId");
            entity.Property(incident => incident.Description).HasMaxLength(500).IsRequired();
            entity.Property(incident => incident.ReportedByUserId).HasMaxLength(450).IsRequired();
            entity.Property(incident => incident.Resolution).HasMaxLength(500);
            entity.HasIndex(incident => new { incident.RoomId, incident.ResolvedAt });
            entity.HasOne(incident => incident.Room)
                .WithMany()
                .HasForeignKey(incident => incident.RoomId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Booking>(entity =>
        {
            entity.Property(booking => booking.Id).HasColumnName("BookingId");
            entity.Property(booking => booking.Code).HasMaxLength(12).IsRequired();
            entity.HasIndex(booking => booking.Code).IsUnique();
            entity.Property(booking => booking.Status)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();
            entity.Property(booking => booking.Source).HasMaxLength(20).IsRequired();
            entity.Property(booking => booking.CancelReason).HasMaxLength(200);
            entity.Property(booking => booking.CounterCreatedByUserId).HasMaxLength(450);
            entity.Property(booking => booking.NightlyRate).HasPrecision(18, 2);
            entity.Property(booking => booking.TotalAmount).HasPrecision(18, 2);
            entity.Property(booking => booking.RowVersion).IsRowVersion();
            entity.HasIndex(booking => new { booking.RoomId, booking.CheckInDate, booking.CheckOutDate });
            entity.HasIndex(booking => new { booking.RoomTypeId, booking.CheckInDate, booking.CheckOutDate });
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_Booking_Dates", "[CheckOutDate] > [CheckInDate]");
                table.HasCheckConstraint("CK_Booking_Guests", "[GuestCount] >= 1");
            });

            entity.HasOne(booking => booking.Guest)
                .WithMany(guest => guest.Bookings)
                .HasForeignKey(booking => booking.GuestId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(booking => booking.RoomType)
                .WithMany(roomType => roomType.Bookings)
                .HasForeignKey(booking => booking.RoomTypeId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(booking => booking.Room)
                .WithMany()
                .HasForeignKey(booking => booking.RoomId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Payment>(entity =>
        {
            entity.HasKey(payment => payment.PaymentId);
            entity.Property(payment => payment.Type).HasMaxLength(20).IsRequired();
            entity.Property(payment => payment.Method).HasMaxLength(20).IsRequired();
            entity.Property(payment => payment.Status).HasMaxLength(20).IsRequired();
            entity.Property(payment => payment.Amount).HasPrecision(18, 2);
            entity.Property(payment => payment.GatewayRef).HasMaxLength(50);
            entity.Property(payment => payment.TxnRef).HasMaxLength(50).IsRequired();
            entity.Property(payment => payment.ResponseCode).HasMaxLength(10);
            entity.HasIndex(payment => payment.TxnRef).IsUnique();
            entity.HasIndex(payment => payment.GatewayRef)
                .IsUnique()
                .HasFilter("[GatewayRef] IS NOT NULL");
            entity.HasIndex(payment => payment.BookingId);
            entity.HasOne(payment => payment.Booking)
                .WithMany()
                .HasForeignKey(payment => payment.BookingId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table =>
                table.HasCheckConstraint("CK_Payment_Amount", "[Amount] > 0"));
        });

        builder.Entity<Service>(entity =>
        {
            entity.HasKey(service => service.ServiceId);
            entity.Property(service => service.Name).HasMaxLength(100).IsRequired();
            entity.Property(service => service.Description).HasMaxLength(500);
            entity.Property(service => service.UnitPrice).HasPrecision(18, 2);
            entity.ToTable(table =>
                table.HasCheckConstraint("CK_Service_UnitPrice", "[UnitPrice] >= 0"));
        });

        builder.Entity<ServiceUsage>(entity =>
        {
            entity.HasKey(usage => usage.ServiceUsageId);
            entity.HasOne(usage => usage.Room).WithMany().HasForeignKey(usage => usage.RoomId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.Property(usage => usage.UnitPrice).HasPrecision(18, 2);
            entity.HasIndex(usage => usage.BookingId);
            entity.HasIndex(usage => usage.ServiceId);
            entity.HasOne(usage => usage.Booking)
                .WithMany()
                .HasForeignKey(usage => usage.BookingId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(usage => usage.Service)
                .WithMany()
                .HasForeignKey(usage => usage.ServiceId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table =>
            {
                table.HasCheckConstraint("CK_ServiceUsage_Quantity", "[Quantity] > 0");
                table.HasCheckConstraint("CK_ServiceUsage_UnitPrice", "[UnitPrice] >= 0");
            });
        });

        builder.Entity<Invoice>(entity =>
        {
            entity.HasKey(invoice => invoice.InvoiceId);
            entity.Property(invoice => invoice.RoomAmount).HasPrecision(18, 2);
            entity.Property(invoice => invoice.ServiceAmount).HasPrecision(18, 2);
            entity.Property(invoice => invoice.TotalAmount).HasPrecision(18, 2);
            entity.Property(invoice => invoice.Status)
                .HasConversion<string>()
                .HasMaxLength(20)
                .IsRequired();
            // Một booking chỉ có tối đa một hóa đơn: WithOne tạo unique index trên BookingId
            entity.HasOne(invoice => invoice.Booking)
                .WithOne()
                .HasForeignKey<Invoice>(invoice => invoice.BookingId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.ToTable(table =>
                table.HasCheckConstraint(
                    "CK_Invoice_Amounts",
                    "[RoomAmount] >= 0 AND [ServiceAmount] >= 0 AND [TotalAmount] >= 0"));
        });

        builder.Entity<AuditLog>(entity =>
        {
            entity.HasKey(log => log.AuditLogId);
            entity.Property(log => log.UserId).HasMaxLength(450);
            entity.Property(log => log.Action).HasMaxLength(50).IsRequired();
            entity.Property(log => log.EntityName).HasMaxLength(100).IsRequired();
            entity.Property(log => log.EntityId).HasMaxLength(50).IsRequired();
            entity.HasIndex(log => new { log.EntityName, log.EntityId });
            entity.HasIndex(log => log.CreatedAt);
            entity.HasIndex(log => log.UserId);
            entity.HasOne<ApplicationUser>()
                .WithMany()
                .HasForeignKey(log => log.UserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
