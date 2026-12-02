using Microsoft.EntityFrameworkCore;
using Rentify.Api.Data.Entities;

namespace Rentify.Api.Data;

public sealed class RentifyDbContext(DbContextOptions<RentifyDbContext> options) : DbContext(options)
{
    public DbSet<LegacyUser> Users => Set<LegacyUser>();
    public DbSet<LegacyAdminUser> AdminUsers => Set<LegacyAdminUser>();
    public DbSet<LegacyListing> Listings => Set<LegacyListing>();
    public DbSet<LegacyCategory> Categories => Set<LegacyCategory>();
    public DbSet<LegacyItemImage> ItemImages => Set<LegacyItemImage>();
    public DbSet<LegacyLocation> Locations => Set<LegacyLocation>();
    public DbSet<LegacyItemLocation> ItemLocations => Set<LegacyItemLocation>();
    public DbSet<LegacyItemReview> ItemReviews => Set<LegacyItemReview>();
    public DbSet<LegacyFeature> Features => Set<LegacyFeature>();
    public DbSet<LegacyItemFeature> ItemFeatures => Set<LegacyItemFeature>();
    public DbSet<LegacyUserAddress> UserAddresses => Set<LegacyUserAddress>();
    public DbSet<RentalBooking> RentalBookings => Set<RentalBooking>();
    public DbSet<CustomerCredential> CustomerCredentials => Set<CustomerCredential>();
    public DbSet<OwnerCredential> OwnerCredentials => Set<OwnerCredential>();
    public DbSet<MessageConversation> MessageConversations => Set<MessageConversation>();
    public DbSet<DirectMessage> DirectMessages => Set<DirectMessage>();
    public DbSet<OwnerPresence> OwnerPresences => Set<OwnerPresence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<LegacyUser>(entity =>
        {
            entity.ToTable("users", "dbo");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.FullName).HasColumnName("full_name");
            entity.Property(item => item.Email).HasColumnName("email");
            entity.Property(item => item.PasswordHash).HasColumnName("password_hash");
            entity.Property(item => item.Status).HasColumnName("status");
            entity.Property(item => item.JoinedDate).HasColumnName("joined_date");
            entity.Property(item => item.CreatedAt).HasColumnName("created_at");
            entity.Property(item => item.UpdatedAt).HasColumnName("updated_at");
            entity.Property(item => item.AvatarUrl).HasColumnName("avatar_url");
        });
        modelBuilder.Entity<LegacyAdminUser>(entity =>
        {
            entity.ToTable("admin_users", "dbo");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.FullName).HasColumnName("full_name");
            entity.Property(item => item.AvatarUrl).HasColumnName("avatar_url");
            entity.Property(item => item.Email).HasColumnName("email");
        });
        modelBuilder.Entity<LegacyListing>(entity =>
        {
            entity.ToTable("items", "dbo");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.OwnerId).HasColumnName("owner_id");
            entity.Property(item => item.CategoryId).HasColumnName("category_id");
            entity.Property(item => item.Title).HasColumnName("title");
            entity.Property(item => item.Description).HasColumnName("description");
            entity.Property(item => item.Price).HasColumnName("price").HasPrecision(18, 2);
            entity.Property(item => item.PricePeriod).HasColumnName("price_period");
            entity.Property(item => item.IsFeatured).HasColumnName("is_featured");
            entity.Property(item => item.IsActive).HasColumnName("is_active");
            entity.Property(item => item.CreatedAt).HasColumnName("created_at");
            entity.Property(item => item.UpdatedAt).HasColumnName("updated_at");
        });
        MapSimple<LegacyCategory>(modelBuilder, "categories", item => item.Id, (entity) =>
        {
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.Name).HasColumnName("name");
            entity.Property(item => item.Slug).HasColumnName("slug");
        });
        MapSimple<LegacyItemImage>(modelBuilder, "item_images", item => item.Id, entity =>
        {
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.ItemId).HasColumnName("item_id");
            entity.Property(item => item.ImageUrl).HasColumnName("image_url");
            entity.Property(item => item.IsPrimary).HasColumnName("is_primary");
            entity.Property(item => item.SortOrder).HasColumnName("sort_order");
        });
        MapSimple<LegacyLocation>(modelBuilder, "locations", item => item.Id, entity =>
        {
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.City).HasColumnName("city");
            entity.Property(item => item.State).HasColumnName("state");
        });
        modelBuilder.Entity<LegacyItemLocation>(entity =>
        {
            entity.ToTable("item_locations", "dbo");
            entity.HasKey(item => new { item.ItemId, item.LocationId });
            entity.Property(item => item.ItemId).HasColumnName("item_id");
            entity.Property(item => item.LocationId).HasColumnName("location_id");
        });
        MapSimple<LegacyItemReview>(modelBuilder, "item_reviews", item => item.Id, entity =>
        {
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.ItemId).HasColumnName("item_id");
            entity.Property(item => item.ReviewerName).HasColumnName("reviewer_name");
            entity.Property(item => item.Rating).HasColumnName("rating");
            entity.Property(item => item.Comment).HasColumnName("comment");
            entity.Property(item => item.CreatedAt).HasColumnName("created_at");
        });
        MapSimple<LegacyFeature>(modelBuilder, "features", item => item.Id, entity =>
        {
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.Name).HasColumnName("name");
        });
        modelBuilder.Entity<LegacyItemFeature>(entity =>
        {
            entity.ToTable("item_features", "dbo");
            entity.HasKey(item => new { item.ItemId, item.FeatureId });
            entity.Property(item => item.ItemId).HasColumnName("item_id");
            entity.Property(item => item.FeatureId).HasColumnName("feature_id");
        });
        MapSimple<LegacyUserAddress>(modelBuilder, "user_addresses", item => item.Id, entity =>
        {
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.UserId).HasColumnName("user_id");
            entity.Property(item => item.City).HasColumnName("city");
            entity.Property(item => item.CreatedAt).HasColumnName("created_at");
        });
        modelBuilder.Entity<RentalBooking>(entity =>
        {
            entity.ToTable("rental_orders", "dbo");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.Id).HasColumnName("id");
            entity.Property(item => item.RenterId).HasColumnName("user_id");
            entity.Property(item => item.ListingId).HasColumnName("item_id");
            entity.Property(item => item.StartDate).HasColumnName("start_date");
            entity.Property(item => item.EndDate).HasColumnName("end_date");
            entity.Property(item => item.Status).HasColumnName("status");
            entity.Property(item => item.PaymentMethod).HasColumnName("payment_method");
            entity.Property(item => item.Subtotal).HasColumnName("subtotal").HasPrecision(18, 2);
            entity.Property(item => item.ServiceFee).HasColumnName("service_fee").HasPrecision(18, 2);
            entity.Property(item => item.DamageInsurance).HasColumnName("damage_insurance").HasPrecision(18, 2);
            entity.Property(item => item.Total).HasColumnName("total_amount").HasPrecision(18, 2);
            entity.Property(item => item.CreatedAt).HasColumnName("created_at");
        });
        modelBuilder.Entity<CustomerCredential>(entity =>
        {
            entity.ToTable("CustomerCredentials", "rentify_api");
            entity.HasKey(item => item.UserId);
            entity.Property(item => item.UserId).HasColumnName("UserId");
            entity.Property(item => item.NormalizedEmail).HasColumnName("NormalizedEmail").HasMaxLength(255);
            entity.Property(item => item.PasswordHash).HasColumnName("PasswordHash");
            entity.Property(item => item.CreatedAt).HasColumnName("CreatedAt");
            entity.HasIndex(item => item.NormalizedEmail).IsUnique();
        });
        modelBuilder.Entity<OwnerCredential>(entity =>
        {
            entity.ToTable("OwnerCredentials", "rentify_api");
            entity.HasKey(item => item.OwnerId);
            entity.Property(item => item.OwnerId).HasColumnName("OwnerId");
            entity.Property(item => item.NormalizedEmail).HasColumnName("NormalizedEmail").HasMaxLength(255);
            entity.Property(item => item.PasswordHash).HasColumnName("PasswordHash");
            entity.Property(item => item.CreatedAt).HasColumnName("CreatedAt");
            entity.HasIndex(item => item.NormalizedEmail).IsUnique();
        });
        modelBuilder.Entity<MessageConversation>(entity =>
        {
            entity.ToTable("MessageConversations", "rentify_api");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.OwnerId).HasColumnName("OwnerId");
            entity.Property(item => item.CustomerId).HasColumnName("CustomerId");
            entity.Property(item => item.CreatedAt).HasColumnName("CreatedAt");
            entity.Property(item => item.LastMessageAt).HasColumnName("LastMessageAt");
            entity.HasIndex(item => item.CustomerId).IsUnique();
            entity.HasIndex(item => new { item.CustomerId, item.LastMessageAt });
            entity.HasIndex(item => new { item.OwnerId, item.LastMessageAt });
        });
        modelBuilder.Entity<DirectMessage>(entity =>
        {
            entity.ToTable("DirectMessages", "rentify_api");
            entity.HasKey(item => item.Id);
            entity.Property(item => item.ConversationId).HasColumnName("ConversationId");
            entity.Property(item => item.SenderRole).HasColumnName("SenderRole").HasMaxLength(16);
            entity.Property(item => item.SenderCustomerId).HasColumnName("SenderCustomerId");
            entity.Property(item => item.SenderOwnerId).HasColumnName("SenderOwnerId");
            entity.Property(item => item.Text).HasColumnName("Text").HasMaxLength(4000);
            entity.Property(item => item.SentAt).HasColumnName("SentAt");
            entity.Property(item => item.ReadAt).HasColumnName("ReadAt");
            entity.Property(item => item.AttachmentStorageKey).HasColumnName("AttachmentStorageKey").HasMaxLength(100);
            entity.Property(item => item.AttachmentFileName).HasColumnName("AttachmentFileName").HasMaxLength(255);
            entity.Property(item => item.AttachmentContentType).HasColumnName("AttachmentContentType").HasMaxLength(100);
            entity.Property(item => item.AttachmentSizeBytes).HasColumnName("AttachmentSizeBytes");
            entity.HasIndex(item => new { item.ConversationId, item.Id });
        });
        modelBuilder.Entity<OwnerPresence>(entity =>
        {
            entity.ToTable("OwnerPresence", "rentify_api");
            entity.HasKey(item => item.OwnerId);
            entity.Property(item => item.OwnerId).HasColumnName("OwnerId");
            entity.Property(item => item.LastSeenAt).HasColumnName("LastSeenAt");
        });
    }

    private static void MapSimple<TEntity>(
        ModelBuilder modelBuilder,
        string table,
        System.Linq.Expressions.Expression<Func<TEntity, object?>> key,
        Action<Microsoft.EntityFrameworkCore.Metadata.Builders.EntityTypeBuilder<TEntity>> configure)
        where TEntity : class
    {
        var entity = modelBuilder.Entity<TEntity>();
        entity.ToTable(table, "dbo");
        entity.HasKey(key);
        configure(entity);
    }
}
