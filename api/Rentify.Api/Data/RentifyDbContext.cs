using Microsoft.EntityFrameworkCore;
using Rentify.Api.Data.Entities;

namespace Rentify.Api.Data;

public sealed class RentifyDbContext(DbContextOptions<RentifyDbContext> options) : DbContext(options)
{
    public DbSet<LegacyListing> Listings => Set<LegacyListing>();
    public DbSet<LegacyUser> Users => Set<LegacyUser>();
    public DbSet<LegacyAdminUser> AdminUsers => Set<LegacyAdminUser>();
    public DbSet<LegacyCategory> Categories => Set<LegacyCategory>();
    public DbSet<LegacyFeature> Features => Set<LegacyFeature>();
    public DbSet<LegacyItemFeature> ItemFeatures => Set<LegacyItemFeature>();
    public DbSet<LegacyItemImage> ItemImages => Set<LegacyItemImage>();
    public DbSet<LegacyItemLocation> ItemLocations => Set<LegacyItemLocation>();
    public DbSet<LegacyItemReview> ItemReviews => Set<LegacyItemReview>();
    public DbSet<LegacyLocation> Locations => Set<LegacyLocation>();
    public DbSet<LegacyUserAddress> UserAddresses => Set<LegacyUserAddress>();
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

        modelBuilder.Entity<LegacyAdminUser>(entity =>
        {
            entity.ToTable("admin_users", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(user => user.Id);
            entity.Property(user => user.Id).HasColumnName("id");
            entity.Property(user => user.FullName).HasColumnName("full_name").HasMaxLength(200).IsRequired();
            entity.Property(user => user.AvatarUrl).HasColumnName("avatar_url").HasMaxLength(500);
        });

        modelBuilder.Entity<LegacyCategory>(entity =>
        {
            entity.ToTable("categories", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(category => category.Id);
            entity.Property(category => category.Id).HasColumnName("id");
            entity.Property(category => category.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            entity.Property(category => category.Slug).HasColumnName("slug").HasMaxLength(100).IsRequired();
            entity.Property(category => category.Icon).HasColumnName("icon").HasMaxLength(50);
        });

        modelBuilder.Entity<LegacyFeature>(entity =>
        {
            entity.ToTable("features", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(feature => feature.Id);
            entity.Property(feature => feature.Id).HasColumnName("id");
            entity.Property(feature => feature.Name).HasColumnName("name").HasMaxLength(150).IsRequired();
        });

        modelBuilder.Entity<LegacyItemFeature>(entity =>
        {
            entity.ToTable("item_features", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(feature => new { feature.ItemId, feature.FeatureId });
            entity.Property(feature => feature.ItemId).HasColumnName("item_id");
            entity.Property(feature => feature.FeatureId).HasColumnName("feature_id");
        });

        modelBuilder.Entity<LegacyItemImage>(entity =>
        {
            entity.ToTable("item_images", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(image => image.Id);
            entity.Property(image => image.Id).HasColumnName("id");
            entity.Property(image => image.ItemId).HasColumnName("item_id");
            entity.Property(image => image.ImageUrl).HasColumnName("image_url").HasMaxLength(500).IsRequired();
            entity.Property(image => image.IsPrimary).HasColumnName("is_primary");
            entity.Property(image => image.SortOrder).HasColumnName("sort_order");
        });

        modelBuilder.Entity<LegacyItemLocation>(entity =>
        {
            entity.ToTable("item_locations", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(location => new { location.ItemId, location.LocationId });
            entity.Property(location => location.ItemId).HasColumnName("item_id");
            entity.Property(location => location.LocationId).HasColumnName("location_id");
        });

        modelBuilder.Entity<LegacyItemReview>(entity =>
        {
            entity.ToTable("item_reviews", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(review => review.Id);
            entity.Property(review => review.Id).HasColumnName("id");
            entity.Property(review => review.ItemId).HasColumnName("item_id");
            entity.Property(review => review.ReviewerName).HasColumnName("reviewer_name").HasMaxLength(150);
            entity.Property(review => review.Rating).HasColumnName("rating");
            entity.Property(review => review.Comment).HasColumnName("comment").HasMaxLength(1000);
            entity.Property(review => review.CreatedAt).HasColumnName("created_at");
        });

        modelBuilder.Entity<LegacyLocation>(entity =>
        {
            entity.ToTable("locations", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(location => location.Id);
            entity.Property(location => location.Id).HasColumnName("id");
            entity.Property(location => location.City).HasColumnName("city").HasMaxLength(100).IsRequired();
            entity.Property(location => location.State).HasColumnName("state").HasMaxLength(100);
        });

        modelBuilder.Entity<LegacyUserAddress>(entity =>
        {
            entity.ToTable("user_addresses", "dbo", table => table.ExcludeFromMigrations());
            entity.HasKey(address => address.Id);
            entity.Property(address => address.Id).HasColumnName("id");
            entity.Property(address => address.UserId).HasColumnName("user_id");
            entity.Property(address => address.City).HasColumnName("city").HasMaxLength(100).IsRequired();
            entity.Property(address => address.CreatedAt).HasColumnName("created_at");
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
