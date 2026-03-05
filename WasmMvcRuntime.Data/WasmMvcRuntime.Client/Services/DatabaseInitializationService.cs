using Microsoft.EntityFrameworkCore;
using Microsoft.JSInterop;
using WasmMvcRuntime.Client.Data;
using WasmMvcRuntime.Identity.Services;
using WasmMvcRuntime.Identity.Models;
using WasmMvcRuntime.Data.Abstractions;

namespace WasmMvcRuntime.Client.Services;

/// <summary>
/// ✅ Database initialization with admin password fix
/// </summary>
public sealed class DatabaseInitializationService
{
    private readonly ApplicationDbContext _context;
    private readonly IJSRuntime _jsRuntime;
    private readonly IPasswordHasher _passwordHasher;
    
    // ✅ Fixed security stamp for admin - never changes unless password changes
    private const string ADMIN_SECURITY_STAMP = "FIXED-ADMIN-SECURITY-STAMP-DO-NOT-CHANGE";
    
    private static bool _globalInitialized = false;
    private static readonly SemaphoreSlim _initLock = new(1, 1);

    public DatabaseInitializationService(
        ApplicationDbContext context, 
        IJSRuntime jsRuntime,
        IPasswordHasher passwordHasher)
    {
        _context = context;
        _jsRuntime = jsRuntime;
        _passwordHasher = passwordHasher;
    }

    public async ValueTask InitializeAsync()
    {
        if (_globalInitialized) return;

        await _initLock.WaitAsync();
        try
        {
            if (_globalInitialized) return;

            await LogToConsoleAsync("🔍 Checking database...");

            // ✅ Always ensure database is created
            var created = await _context.Database.EnsureCreatedAsync();
            
            if (created)
            {
                await LogToConsoleAsync("✅ Database created successfully");
            }
            else
            {
                await LogToConsoleAsync("✅ Database already exists");
            }

            // ✅ ALWAYS check and fix admin password
            await EnsureAdminPasswordAsync();

            // ✅ Check if data exists
            await EnsureSeedDataAsync();

            _globalInitialized = true;
            await LogToConsoleAsync("✅ Database ready");
        }
        catch (Exception ex)
        {
            await LogToConsoleAsync($"❌ Database error: {ex.Message}");
            throw;
        }
        finally
        {
            _initLock.Release();
        }
    }

    /// <summary>
    /// ✅ CRITICAL: Ensure admin password is set correctly with FIXED SecurityStamp
    /// </summary>
    private async ValueTask EnsureAdminPasswordAsync()
    {
        try
        {
            await LogToConsoleAsync("🔐 Checking admin password...");

            // ✅ Find admin user
            var adminUser = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.UserName == "admin");

            if (adminUser == null)
            {
                await LogToConsoleAsync("⚠️ Admin user not found, creating...");
                await CreateAdminUserAsync();
                return;
            }

            await LogToConsoleAsync($"📋 Admin found - ID: {adminUser.Id}, Hash length: {adminUser.PasswordHash?.Length ?? 0}");

            // ✅ Check if password is placeholder or invalid
            bool needsPasswordReset = 
                adminUser.PasswordHash == "placeholder_will_be_set_on_first_run" ||
                string.IsNullOrEmpty(adminUser.PasswordHash) ||
                adminUser.PasswordHash.Length < 50; // Hash should be longer

            if (needsPasswordReset)
            {
                await LogToConsoleAsync("🔧 Fixing admin password (placeholder detected)...");
                await ResetAdminPassword(adminUser.Id);
            }
            else
            {
                // ✅ Verify password works
                var testVerify = _passwordHasher.VerifyPassword(adminUser.PasswordHash, "Admin@123");
                await LogToConsoleAsync($"🔍 Password verify test: {(testVerify ? "✅ PASS" : "❌ FAIL")}");
                
                if (!testVerify)
                {
                    await LogToConsoleAsync("⚠️ Password verification failed, resetting...");
                    await ResetAdminPassword(adminUser.Id);
                }
                else
                {
                    // ✅ Ensure SecurityStamp is fixed
                    if (adminUser.SecurityStamp != ADMIN_SECURITY_STAMP)
                    {
                        await FixAdminSecurityStamp(adminUser.Id);
                    }
                    else
                    {
                        await LogToConsoleAsync("✅ Admin password verified successfully");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            await LogToConsoleAsync($"❌ Admin password error: {ex.Message}");
            // Don't throw - continue anyway
        }
    }

    /// <summary>
    /// Reset admin password to default
    /// </summary>
    private async ValueTask ResetAdminPassword(int adminId)
    {
        try
        {
            // ✅ Detach all tracked entities
            foreach (var entry in _context.ChangeTracker.Entries().ToList())
            {
                entry.State = EntityState.Detached;
            }

            // ✅ Direct SQL update to avoid EF Core tracking issues
            var newHash = _passwordHasher.HashPassword("Admin@123");
            await LogToConsoleAsync($"🔑 New hash generated (length: {newHash.Length})");
            
            var adminUser = await _context.Users.FindAsync(adminId);
            if (adminUser != null)
            {
                adminUser.PasswordHash = newHash;
                adminUser.SecurityStamp = ADMIN_SECURITY_STAMP;
                adminUser.AccessFailedCount = 0;
                adminUser.LockoutEnd = null;
                
                _context.Users.Update(adminUser);
                await _context.SaveChangesAsync();
                
                // ✅ Verify after save
                _context.Entry(adminUser).State = EntityState.Detached;
                var verifyUser = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == adminId);
                if (verifyUser != null)
                {
                    var verifyResult = _passwordHasher.VerifyPassword(verifyUser.PasswordHash, "Admin@123");
                    await LogToConsoleAsync($"✅ Admin password reset - Verify: {(verifyResult ? "PASS" : "FAIL")}");
                }
            }
        }
        catch (Exception ex)
        {
            await LogToConsoleAsync($"❌ Reset password error: {ex.Message}");
        }
    }

    /// <summary>
    /// Fix admin security stamp only
    /// </summary>
    private async ValueTask FixAdminSecurityStamp(int adminId)
    {
        try
        {
            await LogToConsoleAsync("🔧 Fixing admin security stamp...");
            
            // Detach
            foreach (var entry in _context.ChangeTracker.Entries().ToList())
            {
                entry.State = EntityState.Detached;
            }
            
            var adminUser = await _context.Users.FindAsync(adminId);
            if (adminUser != null)
            {
                adminUser.SecurityStamp = ADMIN_SECURITY_STAMP;
                _context.Users.Update(adminUser);
                await _context.SaveChangesAsync();
                
                await LogToConsoleAsync("✅ Admin security stamp fixed");
            }
        }
        catch (Exception ex)
        {
            await LogToConsoleAsync($"❌ Fix stamp error: {ex.Message}");
        }
    }

    /// <summary>
    /// Create admin user if doesn't exist
    /// </summary>
    private async ValueTask CreateAdminUserAsync()
    {
        try
        {
            // Check if admin role exists
            var adminRole = await _context.Roles.FirstOrDefaultAsync(r => r.Name == "Admin");
            if (adminRole == null)
            {
                adminRole = new Role
                {
                    Name = "Admin",
                    NormalizedName = "ADMIN",
                    Description = "مدير النظام - صلاحيات كاملة"
                };
                _context.Roles.Add(adminRole);
                await _context.SaveChangesAsync();
            }

            // Create admin user with FIXED security stamp
            var hashedPassword = _passwordHasher.HashPassword("Admin@123");
            await LogToConsoleAsync($"🔑 Creating admin with hash length: {hashedPassword.Length}");
            
            var admin = new User
            {
                UserName = "admin",
                NormalizedUserName = "ADMIN",
                Email = "admin@wasmapp.com",
                NormalizedEmail = "ADMIN@WASMAPP.COM",
                PasswordHash = hashedPassword,
                SecurityStamp = ADMIN_SECURITY_STAMP, // ✅ Fixed stamp
                EmailConfirmed = true,
                IsActive = true,
                LockoutEnabled = true,
                CreatedAt = DateTime.UtcNow,
                FirstName = "مدير",
                LastName = "النظام"
            };

            _context.Users.Add(admin);
            await _context.SaveChangesAsync();

            // Add to admin role
            _context.UserRoles.Add(new UserRole
            {
                UserId = admin.Id,
                RoleId = adminRole.Id
            });
            await _context.SaveChangesAsync();

            await LogToConsoleAsync("✅ Admin user created successfully");
        }
        catch (Exception ex)
        {
            await LogToConsoleAsync($"❌ Create admin error: {ex.Message}");
        }
    }

    /// <summary>
    /// Ensure seed data exists
    /// </summary>
    private async ValueTask EnsureSeedDataAsync()
    {
        try
        {
            var hasUsers = await _context.Users.AnyAsync();
            var hasWeather = await _context.WeatherData.AnyAsync();
            
            if (hasUsers && hasWeather)
            {
                await LogToConsoleAsync("✅ Seed data already exists");
                return;
            }

            await LogToConsoleAsync("🌱 Seeding initial data...");
            
            // Data will be seeded by OnModelCreating
            await _context.SaveChangesAsync();
            
            await LogToConsoleAsync("✅ Seed data complete");
        }
        catch (Exception ex)
        {
            await LogToConsoleAsync($"⚠️ Seed error: {ex.Message}");
        }
    }

    public async ValueTask ResetDatabaseAsync()
    {
        await _initLock.WaitAsync();
        try
        {
            await LogToConsoleAsync("🗑️ Deleting database...");
            await _context.Database.EnsureDeletedAsync();
            
            await LogToConsoleAsync("📦 Creating fresh database...");
            _globalInitialized = false;
            
            await InitializeAsync();
            await LogToConsoleAsync("✅ Database reset complete");
        }
        finally
        {
            _initLock.Release();
        }
    }

    /// <summary>
    /// ✅ Force reset admin password - للاستخدام في حالة فشل تسجيل الدخول
    /// </summary>
    public async ValueTask ForceResetAdminAsync()
    {
        await LogToConsoleAsync("🔄 Force resetting admin...");
        
        var adminUser = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.UserName == "admin");
            
        if (adminUser != null)
        {
            await ResetAdminPassword(adminUser.Id);
        }
        else
        {
            await CreateAdminUserAsync();
        }
    }

    public async ValueTask<DatabaseInitializationStats> GetStatsAsync()
    {
        try
        {
            if (!_globalInitialized)
            {
                await InitializeAsync();
            }

            return new DatabaseInitializationStats
            {
                WeatherDataCount = await _context.WeatherData.AsNoTracking().CountAsync(),
                CitiesCount = await _context.Cities.AsNoTracking().CountAsync(),
                UsersCount = await _context.Users.AsNoTracking().CountAsync(),
                IsInitialized = _globalInitialized
            };
        }
        catch (Exception ex)
        {
            await LogToConsoleAsync($"⚠️ Stats error: {ex.Message}");
            return new DatabaseInitializationStats();
        }
    }

    public bool IsInitialized() => _globalInitialized;

    private ValueTask LogToConsoleAsync(string message)
    {
        try
        {
            return _jsRuntime.InvokeVoidAsync("console.log", $"[DB] {message}");
        }
        catch
        {
            return ValueTask.CompletedTask;
        }
    }
}

public sealed record DatabaseInitializationStats
{
    public int WeatherDataCount { get; init; }
    public int CitiesCount { get; init; }
    public int UsersCount { get; init; }
    public bool IsInitialized { get; init; }
}
