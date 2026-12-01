using Microsoft.EntityFrameworkCore;
using Rentify.Api.Data.Entities;

namespace Rentify.Api.Data;

public sealed class RentifyDbContext(DbContextOptions<RentifyDbContext> options) : DbContext(options)
{
    public DbSet<LegacyListing> Listings => Set<LegacyListing>();
    public DbSet<LegacyUser> Users => Set<LegacyUser>();
    public DbSet<CustomerCredential> CustomerCredentials => Set<CustomerCredential>();
    public DbSet<RentalBooking> RentalBookings => Set<RentalBooking>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("rentify_api");

        modelBuilder.Entity<LegacyListing>(entity =>
        {
            entity.ToTable("items", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.OwnerId).HasColumnName("owner_id");
            entity.Property(item => item.Title).HasColumnName("title").HasMaxLength(200).IsRequired();
            entity.Property(item => item.Description).HasColumnName("description");
            entity.Property(item => item.Price).HasColumnName("price").HasPrecision(10, 2);
            entity.Property(item => item.PricePeriod).HasColumnName("price_period").HasMaxLength(10).IsRequired();
            entity.Property(item => item.IsFeatured).HasColumnName("is_featured");
            entity.Property(item => item.IsActive).HasColumnName("is_active");
            entity.Property(item => item.CreatedAt).HasColumnName("created_at");
            entity.Property(item => item.UpdatedAt).HasColumnName("updated_at");
            entity.Property(item => item.CategoryId).HasColumnName("category_id");
        });

        modelBuilder.Entity<LegacyUser>(entity =>
        {
            entity.ToTable("users", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Id).HasColumnName("id");
            entity.Property(user => user.FullName).HasColumnName("full_name").HasMaxLength(200).IsRequired();
            entity.Property(user => user.Email).HasColumnName("email").HasMaxLength(255).IsRequired();
            entity.Property(user => user.Phone).HasColumnName("phone").HasMaxLength(50);
            entity.Property(user => user.PasswordHash).HasColumnName("password_hash").HasMaxLength(255).IsRequired();
            entity.Property(user => user.AvatarUrl).HasColumnName("avatar_url").HasMaxLength(500);
            entity.Property(user => user.Status).HasColumnName("status").HasMaxLength(20).IsRequired();
            entity.Property(user => user.JoinedDate).HasColumnName("joined_date").HasColumnType("date");
            entity.Property(user => user.CreatedAt).HasColumnName("created_at");
            entity.Property(user => user.UpdatedAt).HasColumnName("updated_at");
        });

        modelBuilder.Entity<CustomerCredential>(entity =>
        {
            entity.ToTable("CustomerCredentials");
            entity.HasKey(credential => credential.Id);
            entity.Property(credential => credential.NormalizedEmail).HasMaxLength(256).IsRequired();
            entity.Property(credential => credential.PasswordHash).HasMaxLength(512).IsRequired();
            entity.Property(credential => credential.CreatedAt).HasColumnType("datetime2");
            entity.HasIndex(credential => credential.NormalizedEmail).IsUnique();
            entity.HasIndex(credential => credential.UserId).IsUnique();
            entity.HasOne<LegacyUser>()
                .WithMany()
                .HasForeignKey(credential => credential.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<RentalBooking>(entity =>
        {
            entity.ToTable("RentalBookings");
            entity.HasKey(booking => booking.Id);
            entity.Property(booking => booking.StartDate).HasColumnType("date");
            entity.Property(booking => booking.EndDate).HasColumnType("date");
            entity.Property(booking => booking.Status).HasMaxLength(32).IsRequired();
            entity.Property(booking => booking.PaymentMethod).HasMaxLength(32).IsRequired();
            entity.Property(booking => booking.Subtotal).HasPrecision(18, 2);
            entity.Property(booking => booking.ServiceFee).HasPrecision(18, 2);
            entity.Property(booking => booking.DamageInsurance).HasPrecision(18, 2);
            entity.Property(booking => booking.Total).HasPrecision(18, 2);
            entity.Property(booking => booking.CreatedAt).HasColumnType("datetime2");
            entity.HasIndex(booking => new
            {
                booking.ListingId,
                booking.Status,
                booking.StartDate,
                booking.EndDate
            });
            entity.HasOne<LegacyUser>()
                .WithMany()
                .HasForeignKey(booking => booking.RenterId)
                .OnDelete(DeleteBehavior.Restrict);
            entity.HasOne<LegacyListing>()
                .WithMany()
                .HasForeignKey(booking => booking.ListingId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
