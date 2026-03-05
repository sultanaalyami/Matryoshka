using Microsoft.EntityFrameworkCore;
using WasmMvcRuntime.Client.Models;
using WasmMvcRuntime.Identity.Models;

namespace WasmMvcRuntime.Client.Data;

/// <summary>
/// Database context for the application (includes Identity)
/// </summary>
public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    // Application tables
    /// <summary>
    /// Weather data table
    /// </summary>
    public DbSet<WeatherData> WeatherData { get; set; } = null!;

    /// <summary>
    /// Cities table
    /// </summary>
    public DbSet<City> Cities { get; set; } = null!;

    // Identity tables
    /// <summary>
    /// Users table
    /// </summary>
    public DbSet<User> Users { get; set; } = null!;

    /// <summary>
    /// Roles table
    /// </summary>
    public DbSet<Role> Roles { get; set; } = null!;

    /// <summary>
    /// User-Role mappings
    /// </summary>
    public DbSet<UserRole> UserRoles { get; set; } = null!;

    /// <summary>
    /// User claims
    /// </summary>
    public DbSet<UserClaim> UserClaims { get; set; } = null!;

    /// <summary>
    /// Role claims
    /// </summary>
    public DbSet<RoleClaim> RoleClaims { get; set; } = null!;

    /// <summary>
    /// User tokens
    /// </summary>
    public DbSet<UserToken> UserTokens { get; set; } = null!;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure WeatherData entity
        modelBuilder.Entity<WeatherData>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.City).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Condition).HasMaxLength(50);
            entity.HasIndex(e => e.Date);
        });

        // Configure City entity
        modelBuilder.Entity<City>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Country).HasMaxLength(100);
            entity.HasIndex(e => e.Name).IsUnique();
        });

        // Configure Identity entities
        ConfigureIdentityEntities(modelBuilder);

        // Seed initial data
        SeedData(modelBuilder);
    }

    private void ConfigureIdentityEntities(ModelBuilder modelBuilder)
    {
        // Configure User entity
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.UserName).IsUnique();
            entity.HasIndex(e => e.Email).IsUnique();
            entity.HasIndex(e => e.NormalizedUserName);
            entity.HasIndex(e => e.NormalizedEmail);
            
            entity.Property(e => e.UserName).IsRequired();
            entity.Property(e => e.Email).IsRequired();
            entity.Property(e => e.PasswordHash).IsRequired();
        });

        // Configure Role entity
        modelBuilder.Entity<Role>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Name).IsUnique();
            entity.HasIndex(e => e.NormalizedName);
            
            entity.Property(e => e.Name).IsRequired();
        });

        // Configure UserRole (many-to-many)
        modelBuilder.Entity<UserRole>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.RoleId });

            entity.HasOne(e => e.User)
                .WithMany(u => u.UserRoles)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Role)
                .WithMany(r => r.UserRoles)
                .HasForeignKey(e => e.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure UserClaim
        modelBuilder.Entity<UserClaim>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.UserId);

            entity.HasOne(e => e.User)
                .WithMany(u => u.UserClaims)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure RoleClaim
        modelBuilder.Entity<RoleClaim>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.RoleId);

            entity.HasOne(e => e.Role)
                .WithMany(r => r.RoleClaims)
                .HasForeignKey(e => e.RoleId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        // Configure UserToken
        modelBuilder.Entity<UserToken>(entity =>
        {
            entity.HasKey(e => new { e.UserId, e.LoginProvider, e.Name });

            entity.HasOne(e => e.User)
                .WithMany(u => u.UserTokens)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });
    }

    private void SeedData(ModelBuilder modelBuilder)
    {
        // Seed cities
        modelBuilder.Entity<City>().HasData(
            new City { Id = 1, Name = "الرياض", Country = "السعودية", Latitude = 24.7136, Longitude = 46.6753 },
            new City { Id = 2, Name = "جدة", Country = "السعودية", Latitude = 21.5433, Longitude = 39.1728 },
            new City { Id = 3, Name = "الدمام", Country = "السعودية", Latitude = 26.4367, Longitude = 50.1039 },
            new City { Id = 4, Name = "مكة المكرمة", Country = "السعودية", Latitude = 21.4225, Longitude = 39.8262 },
            new City { Id = 5, Name = "المدينة المنورة", Country = "السعودية", Latitude = 24.5247, Longitude = 39.5692 }
        );

        // Seed weather data
        var random = new Random(42);
        var weatherData = new List<WeatherData>();
        var conditions = new[] { "مشمس", "غائم جزئياً", "غائم", "ممطر", "عاصف" };
        var cities = new[] { "الرياض", "جدة", "الدمام", "مكة المكرمة", "المدينة المنورة" };

        for (int i = 0; i < 50; i++)
        {
            weatherData.Add(new WeatherData
            {
                Id = i + 1,
                City = cities[random.Next(cities.Length)],
                Temperature = random.Next(15, 45),
                Condition = conditions[random.Next(conditions.Length)],
                Humidity = random.Next(20, 80),
                WindSpeed = random.Next(5, 30),
                Date = DateTime.Now.AddDays(-random.Next(0, 30))
            });
        }

        modelBuilder.Entity<WeatherData>().HasData(weatherData);

        // Seed Identity data
        SeedIdentityData(modelBuilder);
    }

    private void SeedIdentityData(ModelBuilder modelBuilder)
    {
        // Seed default roles
        var adminRole = new Role
        {
            Id = 1,
            Name = "Admin",
            NormalizedName = "ADMIN",
            Description = "مدير النظام - صلاحيات كاملة"
        };

        var userRole = new Role
        {
            Id = 2,
            Name = "User",
            NormalizedName = "USER",
            Description = "مستخدم عادي"
        };

        var moderatorRole = new Role
        {
            Id = 3,
            Name = "Moderator",
            NormalizedName = "MODERATOR",
            Description = "مشرف - صلاحيات محدودة"
        };

        modelBuilder.Entity<Role>().HasData(adminRole, userRole, moderatorRole);

        // Seed default admin user
        // ✅ IMPORTANT: SecurityStamp is fixed to ensure session persistence
        // This matches DatabaseInitializationService.ADMIN_SECURITY_STAMP
        var adminUser = new User
        {
            Id = 1,
            UserName = "admin",
            NormalizedUserName = "ADMIN",
            Email = "admin@wasmapp.com",
            NormalizedEmail = "ADMIN@WASMAPP.COM",
            EmailConfirmed = true,
            PasswordHash = "placeholder_will_be_set_on_first_run", // Will be updated on initialization
            SecurityStamp = "FIXED-ADMIN-SECURITY-STAMP-DO-NOT-CHANGE", // ✅ Fixed stamp for session persistence
            FirstName = "مدير",
            LastName = "النظام",
            IsActive = true,
            LockoutEnabled = true,
            CreatedAt = DateTime.UtcNow
        };

        modelBuilder.Entity<User>().HasData(adminUser);

        // Assign admin role to admin user
        modelBuilder.Entity<UserRole>().HasData(new UserRole
        {
            UserId = 1,
            RoleId = 1
        });
    }
}
