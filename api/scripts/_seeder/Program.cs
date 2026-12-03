using System;
using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;

class Program
{
    static void Main()
    {
        var hasher = new PasswordHasher<object>();
        string connStr = "Server=YURICHIEE;Database=RentifyDB;Trusted_Connection=True;Encrypt=False;";

        using (var conn = new SqlConnection(connStr))
        {
            conn.Open();

            // Seed categories (idempotent via existing check)
            SeedCategories(conn);

            // Seed features (idempotent via existing check)
            SeedFeatures(conn);

            // Seed locations (idempotent via existing check)
            SeedLocations(conn);

            // 4. Seed a demo user (owner) - checks if already exists
            int ownerId = SeedDemoUser(conn, hasher);

            // 5. Seed sample listings + images + reviews + item-features
            SeedListings(conn, ownerId);

            Console.WriteLine("Seeding completed successfully.");
        }
    }

    static void ExecuteCmd(Microsoft.Data.SqlClient.SqlConnection conn, string sql, Action<SqlParameterCollection>? paramAction = null)
    {
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand(sql, conn);
        if (paramAction != null) paramAction(cmd.Parameters);
        cmd.ExecuteNonQuery();
    }

    static int? ScalarInt(Microsoft.Data.SqlClient.SqlConnection conn, string sql, Action<SqlParameterCollection>? paramAction = null)
    {
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand(sql, conn);
        if (paramAction != null) paramAction(cmd.Parameters);
        var result = cmd.ExecuteScalar();
        return result == null ? (int?)null : Convert.ToInt32(result);
    }

    static int FindFeatId(Microsoft.Data.SqlClient.SqlConnection conn, string name)
    {
        var id = ScalarInt(conn, "SELECT TOP 1 [id] FROM [dbo].[features] WHERE [name] = @n", p => p.AddWithValue("@n", name));
        return id.HasValue ? id.Value : 0;
    }

    #region Categories

    static void SeedCategories(Microsoft.Data.SqlClient.SqlConnection conn)
    {
        var cats = new[]
        {
            ("Electronics", "electronics", "smartphone"),
            ("Cameras", "cameras", "camera"),
            ("Gaming", "gaming", "gamepad"),
            ("Tools", "tools", "hammer"),
            ("Sports", "sports", "activity"),
            ("Fashion", "fashion", "shirt"),
            ("Outdoor", "outdoor", "tent"),
            ("Home & Kitchen", "home-kitchen", "home"),
            ("Music", "music", "headphones"),
            ("Photography", "photography", "aperture"),
        };

        foreach (var (name, slug, icon) in cats)
        {
            // Use the slug from the tuple for the existence check
            var existing = ScalarInt(conn, "SELECT COUNT(1) FROM [dbo].[categories] WHERE [slug] = @s", p =>
                p.AddWithValue("@s", slug));
            if ((int)existing! > 0) continue;
            ExecuteCmd(conn, @"
INSERT INTO [dbo].[categories] ([name],[slug],[icon]) VALUES (@n,@s,@i)", p =>
            {
                p.AddWithValue("@n", name);
                p.AddWithValue("@s", slug);
                p.AddWithValue("@i", icon);
            });
            Console.WriteLine($"  Category: {name}");
        }
    }

    #endregion

    #region Features

    static void SeedFeatures(Microsoft.Data.SqlClient.SqlConnection conn)
    {
        var features = new[]
        {
            "WiFi", "Bluetooth", "HD Camera", "4K Video", "Waterproof",
            "Noise Cancellation", "Long Battery Life", "Portable",
            "Lightweight", "Adjustable", "Rechargeable", "Anti-Shake",
            "Touchscreen", "GPS", "Weather Resistant", "Compact"
        };

        foreach (var f in features)
        {
            var existing = ScalarInt(conn, "SELECT COUNT(1) FROM [dbo].[features] WHERE [name] = @n", p =>
                p.AddWithValue("@n", f));
            if ((int)existing! > 0) continue;
            ExecuteCmd(conn, "INSERT INTO [dbo].[features] ([name]) VALUES (@n)", p =>
                p.AddWithValue("@n", f));
            Console.WriteLine($"  Feature: {f}");
        }
    }

    #endregion

    #region Locations

    static void SeedLocations(Microsoft.Data.SqlClient.SqlConnection conn)
    {
        var locs = new[]
        {
            ("Quezon City", "Metro Manila"),
            ("Makati", "Metro Manila"),
            ("Manila", "Metro Manila"),
            ("Taguig", "Metro Manila"),
            ("Cebu City", "Cebu"),
            ("Davao City", "Davao"),
            ("Pasig", "Metro Manila"),
            ("Antipolo", "Rizal"),
        };

        foreach (var (city, state) in locs)
        {
            var existing = ScalarInt(conn, "SELECT COUNT(1) FROM [dbo].[locations] WHERE [city] = @c AND [state] = @s", p =>
            {
                p.AddWithValue("@c", city);
                p.AddWithValue("@s", state);
            });
            if ((int)existing! > 0) continue;
            ExecuteCmd(conn, "INSERT INTO [dbo].[locations] ([city],[state]) VALUES (@c,@s)", p =>
            {
                p.AddWithValue("@c", city);
                p.AddWithValue("@s", state);
            });
            Console.WriteLine($"  Location: {city}, {state}");
        }
    }

    #endregion

    #region Demo User

    static int SeedDemoUser(Microsoft.Data.SqlClient.SqlConnection conn, PasswordHasher<object> hasher)
    {
        // Check existing
        var uid = ScalarInt(conn, "SELECT TOP 1 [id] FROM [dbo].[users] WHERE [role] = 'user' AND [status] = 'active' ORDER BY [joined_date]", p => { });
        if (uid.HasValue) return uid.Value;

        string hash = hasher.HashPassword(null!, "DemoUser@123");
        int? id = ScalarInt(conn, @"
INSERT INTO [dbo].[users] ([full_name],[email],[phone],[password_hash],[avatar_url],[status],[role],[joined_date],[created_at],[updated_at])
VALUES ('Demo Owner','demo.owner@rentify.com',NULL,@ph,NULL,'active','user',CAST(SYSUTCDATETIME() AS DATE),SYSUTCDATETIME(),SYSUTCDATETIME());
SELECT CAST(SCOPE_IDENTITY() AS int);", p => p.AddWithValue("@ph", hash));

        // Also insert credential row
        if (id.HasValue)
        {
            ExecuteCmd(conn, @"
INSERT INTO [rentify_api].[CustomerCredentials] ([user_id],[normalized_email],[password_hash],[created_at])
VALUES (@uid,'DEMO.OWNER@RENTIFY.COM',@ph,SYSUTCDATETIME())", p =>
            {
                p.AddWithValue("@uid", id.Value);
                p.AddWithValue("@ph", hash);
            });
        }

        return id ?? 1;
    }

    #endregion

    #region Listings

    static void SeedListings(Microsoft.Data.SqlClient.SqlConnection conn, int ownerId)
    {
        // Get category IDs
        var catIds = GetCategoryIds(conn, new[] { "Electronics", "Cameras", "Gaming", "Tools", "Sports", "Fashion", "Outdoor", "Home & Kitchen", "Music", "Photography" });
        // Get location IDs
        var locIds = GetAllLocationIds(conn);

        if (!catIds.TryGetValue("Electronics", out var catElectronicsId)) catElectronicsId = 1;
        if (!catIds.TryGetValue("Cameras", out var catCamerasId)) catCamerasId = 2;
        if (!catIds.TryGetValue("Gaming", out var catGamingId)) catGamingId = 3;
        if (!catIds.TryGetValue("Tools", out var catToolsId)) catToolsId = 4;
        if (!catIds.TryGetValue("Sports", out var catSportsId)) catSportsId = 5;
        if (!catIds.TryGetValue("Fashion", out var catFashionId)) catFashionId = 6;
        if (!catIds.TryGetValue("Outdoor", out var catOutdoorId)) catOutdoorId = 7;
        if (!catIds.TryGetValue("Home & Kitchen", out var catHomeId)) catHomeId = 8;
        if (!catIds.TryGetValue("Music", out var catMusicId)) catMusicId = 9;
        if (!catIds.TryGetValue("Photography", out var catPhotoId)) catPhotoId = 10;

        if (locIds.Count == 0) locIds.Add(1);

        // Sample listings data
        var listings = new (string title, string desc, decimal price, string period, int catId, bool featured, List<string> featureNames, int locId, List<(string reviewer, byte rating, string comment)> reviews, List<string> imageUrls)[]
        {
            (
                "Canon EOS R5 Mirrorless Camera",
                "Professional-grade mirrorless camera with 45MP sensor, 8K video recording, and advanced autofocus. Perfect for content creators and photographers.",
                2500m, "/day",
                catCamerasId, true,
                new List<string> { "HD Camera", "4K Video", "WiFi" },
                locIds[0],
                new List<(string, byte, string)> { ("Maria S.", 5, "Absolutely stunning quality! Made my wedding videos pop."), ("Jake T.", 4, "Great camera but a bit heavy for travel.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1516035069371-29a1b244cc32?w=600&h=400&fit=crop",
                    "https://images.unsplash.com/photo-1502920917128-1aa500764cbd?w=600&h=400&fit=crop",
                }
            ),
            (
                "PlayStation 5 Console Bundle",
                "Brand new PS5 Digital Edition with extra DualSense controller and popular games bundle. Includes 6 months of PS Plus.",
                800m, "/day",
                catGamingId, true,
                new List<string> { "4K Video", "WiFi" },
                locIds.Count > 1 ? locIds[1] : locIds[0],
                new List<(string, byte, string)> { ("Benedict R.", 5, "Best gaming experience ever! Kids loved it."), ("Angela M.", 5, "Works perfectly, easy setup.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1606813907291-d86efa9b94db?w=600&h=400&fit=crop",
                }
            ),
            (
                "MacBook Pro 14\" M3 Pro",
                "Apple MacBook Pro with M3 Pro chip, 18GB RAM, 512GB SSD. Ideal for creative professionals and developers on the go.",
                3500m, "/day",
                catElectronicsId, true,
                new List<string> { "WiFi", "Bluetooth", "Portable" },
                locIds[0],
                new List<(string, byte, string)> { ("Carlos D.", 5, "Incredible performance for video editing."), ("Lisa P.", 4, "A bit pricey but worth it for professionals.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1517336714731-489689fd1ca8?w=600&h=400&fit=crop",
                    "https://images.unsplash.com/photo-1611186871348-b1ce696e52c9?w=600&h=400&fit=crop",
                }
            ),
            (
                "DeWalt Cordless Drill Set",
                "Heavy-duty 20V MAX cordless drill driver kit with 2 batteries, charger, and carrying case. Essential for any DIY project.",
                450m, "/day",
                catToolsId, false,
                new List<string> { "Rechargeable", "Portable" },
                locIds.Count > 1 ? locIds[1] : locIds[0],
                new List<(string, byte, string)> { ("Tom H.", 4, "Powerful drill, great battery life.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1504148455328-c376907d081c?w=600&h=400&fit=crop",
                }
            ),
            (
                "Yeti Tundra 45 Cooler",
                "Premium rotomolded cooler keeps ice for days. Perfect for camping trips, beach days, and outdoor adventures.",
                350m, "/day",
                catOutdoorId, false,
                new List<string> { "Waterproof", "Weather Resistant", "Portable" },
                locIds.Count > 2 ? locIds[2] : locIds[0],
                new List<(string, byte, string)> { ("Karen W.", 5, "Keeps ice frozen even in tropical heat!") },
                new List<string> {
                    "https://images.unsplash.com/photo-1504280390367-361c6d9f38f4?w=600&h=400&fit=crop",
                }
            ),
            (
                "Sony WH-1000XM5 Headphones",
                "Industry-leading noise cancellation wireless headphones with 30-hour battery life and crystal-clear audio quality.",
                300m, "/day",
                catMusicId, false,
                new List<string> { "Noise Cancellation", "Bluetooth", "Long Battery Life", "Portable" },
                locIds[0],
                new List<(string, byte, string)> { ("Sandra L.", 5, "Best headphones I've ever used for mixing."), ("Mark A.", 5, "Noise cancellation is unreal.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1505740420928-5e560c06d30e?w=600&h=400&fit=crop",
                    "https://images.unsplash.com/photo-1583394838336-acd977736f90?w=600&h=400&fit=crop",
                }
            ),
            (
                "Nike Air Max 270 Sneakers",
                "Iconic Nike sneakers with Max Air cushioning for ultimate comfort. Available in multiple colorways, US sizes 7-12.",
                250m, "/day",
                catFashionId, false,
                new List<string> { "Lightweight", "Portable" },
                locIds.Count > 1 ? locIds[1] : locIds[0],
                new List<(string, byte, string)> { ("Rica B.", 5, "Super comfortable for all-day wear."), ("Dave G.", 4, "True to size and looks amazing.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1542291026-7eec264c27ff?w=600&h=400&fit=crop",
                }
            ),
            (
                "Coleman Sundome 4-Person Tent",
                "Spacious 4-person dome tent with WeatherTec system for weather resistance. Easy setup in under 10 minutes.",
                400m, "/day",
                catOutdoorId, false,
                new List<string> { "Waterproof", "Weather Resistant", "Portable" },
                locIds.Count > 2 ? locIds[2] : locIds[0],
                new List<(string, byte, string)> { ("Jenny C.", 5, "Survived a rainstorm without a single leak!") },
                new List<string> {
                    "https://images.unsplash.com/photo-1504280390367-361c6d9f38f4?w=600&h=400&fit=crop",
                }
            ),
            (
                "Samsung 65\" QLED 4K Smart TV",
                "Stunning 65-inch QLED display with Quantum Dot technology, built-in streaming apps, and ambient mode.",
                1200m, "/day",
                catElectronicsId, true,
                new List<string> { "WiFi", "Bluetooth", "Touchscreen" },
                locIds[0],
                new List<(string, byte, string)> { ("Pete K.", 5, "Movie night was incredible with this TV."), ("Anna S.", 4, "Great picture quality, easy smart features.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1593359677879-a4bb92f829d1?w=600&h=400&fit=crop",
                }
            ),
            (
                "DJI Mini 3 Drone",
                "Compact and lightweight drone with 4K HDR video, 38-minute flight time, and obstacle sensing. No FAA registration needed under 249g.",
                1500m, "/day",
                catPhotoId, false,
                new List<string> { "4K Video", "WiFi", "Portable", "Lightweight", "GPS" },
                locIds.Count > 1 ? locIds[1] : locIds[0],
                new List<(string, byte, string)> { ("Leo N.", 5, "Amazing aerial footage, so easy to fly."), ("Nina F.", 5, "Perfect for travel photography.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1473968512647-3e447244af8f?w=600&h=400&fit=crop",
                }
            ),
            (
                "KitchenAid Stand Mixer",
                "Classic tilt-head stand mixer in multiple colors. Perfect for baking enthusiasts who want restaurant-quality results at home.",
                600m, "/day",
                catHomeId, false,
                new List<string> { "Portable", "Adjustable" },
                locIds[0],
                new List<(string, byte, string)> { ("Sophie R.", 5, "Made the best pasta dough ever!"), ("Tony M.", 4, "Solid build quality, a bit loud though.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1574269909862-7e1d70bb8078?w=600&h=400&fit=crop",
                }
            ),
            (
                "Trek Marlin 7 Mountain Bike",
                "Versatile mountain bike with hydraulic disc brakes, suspension fork, and 1x12 drivetrain. Great for trails and commuting.",
                900m, "/day",
                catSportsId, false,
                new List<string> { "Adjustable", "Portable" },
                locIds.Count > 1 ? locIds[1] : locIds[0],
                new List<(string, byte, string)> { ("Chris B.", 5, "Smooth ride on both pavement and trails."), ("Amy W.", 4, "Great entry-level MTB, easy maintenance.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1532298229144-0ec0d575e50a?w=600&h=400&fit=crop",
                }
            ),
            (
                "AirPods Pro 2nd Gen",
                "Apple AirPods Pro with Active Noise Cancellation, Adaptive Transparency, and Personalized Spatial Audio. USB-C charging case.",
                200m, "/day",
                catElectronicsId, true,
                new List<string> { "Noise Cancellation", "Bluetooth", "Waterproof", "Portable" },
                locIds[0],
                new List<(string, byte, string)> { ("Grace L.", 5, "Best earbuds for calls and music."), ("Ryan D.", 5, "ANC is top-notch, love the transparency mode.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1600294037681-c80b4cb5b434?w=600&h=400&fit=crop",
                }
            ),
            (
                "GoPro HERO12 Black",
                "Rugged action camera with 5.3K60 video, HyperSmooth 6.0 stabilization, and waterproof to 33ft. Includes mounting accessories.",
                500m, "/day",
                catPhotoId, false,
                new List<string> { "4K Video", "WiFi", "Waterproof", "Anti-Shake", "Portable" },
                locIds.Count > 1 ? locIds[1] : locIds[0],
                new List<(string, byte, string)> { ("Mike J.", 5, "Took this snorkeling - footage was epic!"), ("Zoe P.", 4, "Stellar image quality in all conditions.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1526170375885-4d8ecf77b99f?w=600&h=400&fit=crop",
                    "https://images.unsplash.com/photo-1510127034890-ba27508e9f1c?w=600&h=400&fit=crop",
                }
            ),
            (
                "Bose SoundLink Flex Speaker",
                "Portable Bluetooth speaker with deep, immersive sound and clear bass. Waterproof and dustproof with 12-hour battery life.",
                150m, "/day",
                catMusicId, false,
                new List<string> { "Bluetooth", "Waterproof", "Portable", "Long Battery Life", "Lightweight" },
                locIds[0],
                new List<(string, byte, string)> { ("Dan H.", 5, "Massive sound for its tiny size!"), ("Kim S.", 4, "Great for outdoor gatherings.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1608043152269-423dbba4e7e1?w=600&h=400&fit=crop",
                }
            ),
            (
                "Black+Decker Circular Saw Kit",
                "15-Amp circular saw with laser guide for precise cuts. Includes carbide-tipped blade and blade wrench.",
                350m, "/day",
                catToolsId, false,
                new List<string> { "Portable", "Adjustable" },
                locIds.Count > 2 ? locIds[2] : locIds[0],
                new List<(string, byte, string)> { ("Steve R.", 4, "Clean cuts every time. Good value.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1572981779307-38b8cabb2407?w=600&h=400&fit=crop",
                }
            ),
            (
                "Nintendo Switch OLED Model",
                "Enhanced Nintendo Switch with vibrant 7-inch OLED screen, wide adjustable stand, and 64GB storage. Joy-Con controllers included.",
                600m, "/day",
                catGamingId, true,
                new List<string> { "Bluetooth", "Portable", "Touchscreen", "Long Battery Life" },
                locIds[0],
                new List<(string, byte, string)> { ("Jessie A.", 5, "OLED screen makes gaming so much better!"), ("Paulo G.", 5, "Kids are obsessed, portable fun.") },
                new List<string> {
                    "https://images.unsplash.com/photo-1578303512597-81e6cc155b3e?w=600&h=400&fit=crop",
                }
            ),
        };

        const int baseItemId = 100;
        DateTime now = DateTime.UtcNow;

        int count = 0;
        foreach (var (title, desc, price, period, catId, featured, featureNames, locId, reviews, imageUrls) in listings)
        {
            var check = ScalarInt(conn, "SELECT COUNT(1) FROM [dbo].[items] WHERE [title] = @t", p => p.AddWithValue("@t", title));
            if ((int)check! > 0) continue;

            int itemId = baseItemId + count;

            int? insertedId = ScalarInt(conn, @"
INSERT INTO [dbo].[items] ([owner_id],[title],[description],[price],[price_period],[is_featured],[is_active],[category_id],[created_at],[updated_at])
VALUES (@oid,@t,@d,@p,@pr,@f,1,@c,@ca,@ua);
SELECT CAST(SCOPE_IDENTITY() AS int);", p =>
            {
                p.AddWithValue("@oid", ownerId);
                p.AddWithValue("@t", title);
                p.AddWithValue("@d", desc);
                p.AddWithValue("@p", price);
                p.AddWithValue("@pr", period);
                p.AddWithValue("@f", featured);
                p.AddWithValue("@c", catId);
                p.AddWithValue("@ca", now);
                p.AddWithValue("@ua", now);
            });

            if (insertedId.HasValue && insertedId.Value > 0)
            {
                int lid = insertedId.Value;

                // Images
                foreach ((var url, var idx) in imageUrls.Select((u, i) => (u, i)))
                {
                    ExecuteCmd(conn, @"
INSERT INTO [dbo].[item_images] ([item_id],[image_url],[is_primary],[sort_order])
VALUES (@iid,@u,@prim,@so)", p =>
                    {
                        p.AddWithValue("@iid", lid);
                        p.AddWithValue("@u", url);
                        p.AddWithValue("@prim", idx == 0 ? (object)1 : (object)0);
                        p.AddWithValue("@so", idx);
                    });
                }

                // Item features - lookup by name
                foreach (var fname in featureNames.Distinct())
                {
                    int fid = FindFeatId(conn, fname);
                    if (fid > 0)
                    {
                        ExecuteCmd(conn, @"
INSERT INTO [dbo].[item_features] ([item_id],[feature_id]) VALUES (@iid,@fid)", p =>
                        {
                            p.AddWithValue("@iid", lid);
                            p.AddWithValue("@fid", fid);
                        });
                    }
                }

                // Item location
                ExecuteCmd(conn, @"
INSERT INTO [dbo].[item_locations] ([item_id],[location_id]) VALUES (@iid,@lid)", p =>
                {
                    p.AddWithValue("@iid", lid);
                    p.AddWithValue("@lid", locId);
                });

                // Reviews
                foreach (var (reviewer, rating, comment) in reviews)
                {
                    ExecuteCmd(conn, @"
INSERT INTO [dbo].[item_reviews] ([item_id],[reviewer_name],[rating],[comment],[created_at])
VALUES (@iid,@rn,@r,@c,@ca)", p =>
                    {
                        p.AddWithValue("@iid", lid);
                        p.AddWithValue("@rn", reviewer);
                        p.AddWithValue("@r", rating);
                        p.AddWithValue("@c", comment);
                        p.AddWithValue("@ca", now);
                    });
                }

                count++;
                Console.WriteLine($"  Listing: {title}");
            }
        }

        Console.WriteLine($"  Seeded {count} listings.");
    }

    static Dictionary<string, int> GetCategoryIds(Microsoft.Data.SqlClient.SqlConnection conn, string[] names)
    {
        var map = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand("SELECT [id], [name] FROM [dbo].[categories]", conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) map[reader.GetString(1)] = reader.GetInt32(0);
        return map;
    }

    static List<int> GetAllFeatureIds(Microsoft.Data.SqlClient.SqlConnection conn)
    {
        var ids = new List<int>();
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand("SELECT [id] FROM [dbo].[features]", conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) ids.Add(reader.GetInt32(0));
        return ids;
    }

    static List<int> GetAllLocationIds(Microsoft.Data.SqlClient.SqlConnection conn)
    {
        var ids = new List<int>();
        using var cmd = new Microsoft.Data.SqlClient.SqlCommand("SELECT [id] FROM [dbo].[locations]", conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read()) ids.Add(reader.GetInt32(0));
        return ids;
    }
}
#endregion