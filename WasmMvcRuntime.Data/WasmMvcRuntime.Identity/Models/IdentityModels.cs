using System.ComponentModel.DataAnnotations;
using EntityCrypt.EFCore.Attributes;

namespace WasmMvcRuntime.Identity.Models;

/// <summary>
/// User entity for identity system - مع تشفير شفاف
/// </summary>
[EncryptedTable(DefaultLevel = EncryptionLevel.Classical)]
public class User
{
    /// <summary>
    /// Unique identifier (لا يُشفر - PK)
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Username (unique) - مشفر
    /// </summary>
    [Required]
    [MaxLength(50)]
    [Encrypted]
    public string UserName { get; set; } = string.Empty;

    /// <summary>
    /// Email address (unique) - مشفر
    /// </summary>
    [Required]
    [EmailAddress]
    [MaxLength(100)]
    [Encrypted]
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Normalized username for searches - مشفر
    /// </summary>
    [MaxLength(50)]
    [Encrypted]
    public string NormalizedUserName { get; set; } = string.Empty;

    /// <summary>
    /// Normalized email for searches - مشفر
    /// </summary>
    [MaxLength(100)]
    [Encrypted]
    public string NormalizedEmail { get; set; } = string.Empty;

    /// <summary>
    /// Password hash - مشفر مرتين!
    /// </summary>
    [Required]
    [Encrypted]
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>
    /// Security stamp (changes on password reset) - لا يُشفر
    /// </summary>
    [NoEncrypt]
    public string SecurityStamp { get; set; } = Guid.NewGuid().ToString();

    /// <summary>
    /// Email confirmed - لا يُشفر
    /// </summary>
    [NoEncrypt]
    public bool EmailConfirmed { get; set; }

    /// <summary>
    /// Phone number - مشفر
    /// </summary>
    [Phone]
    [MaxLength(20)]
    [Encrypted]
    public string? PhoneNumber { get; set; }

    /// <summary>
    /// Phone number confirmed - لا يُشفر
    /// </summary>
    [NoEncrypt]
    public bool PhoneNumberConfirmed { get; set; }

    /// <summary>
    /// Two-factor authentication enabled - لا يُشفر
    /// </summary>
    [NoEncrypt]
    public bool TwoFactorEnabled { get; set; }

    /// <summary>
    /// Lockout end date - مشفر
    /// </summary>
    [Encrypted]
    public DateTimeOffset? LockoutEnd { get; set; }

    /// <summary>
    /// Lockout enabled - لا يُشفر
    /// </summary>
    [NoEncrypt]
    public bool LockoutEnabled { get; set; } = true;

    /// <summary>
    /// Failed access attempts - لا يُشفر
    /// </summary>
    [NoEncrypt]
    public int AccessFailedCount { get; set; }

    /// <summary>
    /// User creation date - مشفر
    /// </summary>
    [Encrypted]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Last updated date - مشفر
    /// </summary>
    [Encrypted]
    public DateTime? UpdatedAt { get; set; }

    /// <summary>
    /// Last login date - مشفر
    /// </summary>
    [Encrypted]
    public DateTime? LastLoginAt { get; set; }

    /// <summary>
    /// User is active - لا يُشفر
    /// </summary>
    [NoEncrypt]
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// First name - مشفر
    /// </summary>
    [MaxLength(50)]
    [Encrypted]
    public string? FirstName { get; set; }

    /// <summary>
    /// Last name - مشفر
    /// </summary>
    [MaxLength(50)]
    [Encrypted]
    public string? LastName { get; set; }

    /// <summary>
    /// Full name (computed - لا يُشفر)
    /// </summary>
    [NoEncrypt]
    public string FullName => $"{FirstName} {LastName}".Trim();

    /// <summary>
    /// Navigation property to user roles
    /// </summary>
    public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    /// <summary>
    /// Navigation property to user claims
    /// </summary>
    public virtual ICollection<UserClaim> UserClaims { get; set; } = new List<UserClaim>();

    /// <summary>
    /// Navigation property to user tokens
    /// </summary>
    public virtual ICollection<UserToken> UserTokens { get; set; } = new List<UserToken>();
}

/// <summary>
/// Role entity - لا يُشفر (بيانات غير حساسة)
/// </summary>
public class Role
{
    /// <summary>
    /// Unique identifier
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Role name (unique)
    /// </summary>
    [Required]
    [MaxLength(50)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Normalized role name
    /// </summary>
    [MaxLength(50)]
    public string NormalizedName { get; set; } = string.Empty;

    /// <summary>
    /// Role description
    /// </summary>
    [MaxLength(200)]
    public string? Description { get; set; }

    /// <summary>
    /// Navigation property to user roles
    /// </summary>
    public virtual ICollection<UserRole> UserRoles { get; set; } = new List<UserRole>();

    /// <summary>
    /// Navigation property to role claims
    /// </summary>
    public virtual ICollection<RoleClaim> RoleClaims { get; set; } = new List<RoleClaim>();
}

/// <summary>
/// User-Role mapping entity - لا يُشفر (FK فقط)
/// </summary>
public class UserRole
{
    /// <summary>
    /// User ID
    /// </summary>
    public int UserId { get; set; }

    /// <summary>
    /// Role ID
    /// </summary>
    public int RoleId { get; set; }

    /// <summary>
    /// Navigation property to user
    /// </summary>
    public virtual User User { get; set; } = null!;

    /// <summary>
    /// Navigation property to role
    /// </summary>
    public virtual Role Role { get; set; } = null!;
}

/// <summary>
/// User claim entity - مشفر
/// </summary>
[EncryptedTable]
public class UserClaim
{
    /// <summary>
    /// Unique identifier
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// User ID (FK - لا يُشفر)
    /// </summary>
    [NoEncrypt]
    public int UserId { get; set; }

    /// <summary>
    /// Claim type - مشفر
    /// </summary>
    [Required]
    [MaxLength(100)]
    [Encrypted]
    public string ClaimType { get; set; } = string.Empty;

    /// <summary>
    /// Claim value - مشفر
    /// </summary>
    [MaxLength(500)]
    [Encrypted]
    public string? ClaimValue { get; set; }

    /// <summary>
    /// Navigation property to user
    /// </summary>
    public virtual User User { get; set; } = null!;
}

/// <summary>
/// Role claim entity
/// </summary>
public class RoleClaim
{
    /// <summary>
    /// Unique identifier
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// Role ID
    /// </summary>
    public int RoleId { get; set; }

    /// <summary>
    /// Claim type
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string ClaimType { get; set; } = string.Empty;

    /// <summary>
    /// Claim value
    /// </summary>
    [MaxLength(500)]
    public string? ClaimValue { get; set; }

    /// <summary>
    /// Navigation property to role
    /// </summary>
    public virtual Role Role { get; set; } = null!;
}

/// <summary>
/// User token entity (for refresh tokens, etc.) - مشفر
/// </summary>
[EncryptedTable]
public class UserToken
{
    /// <summary>
    /// User ID (FK - لا يُشفر)
    /// </summary>
    [NoEncrypt]
    public int UserId { get; set; }

    /// <summary>
    /// Login provider (e.g., "Local", "Google") - مشفر
    /// </summary>
    [Required]
    [MaxLength(50)]
    [Encrypted]
    public string LoginProvider { get; set; } = string.Empty;

    /// <summary>
    /// Token name (e.g., "RefreshToken", "AuthToken") - مشفر
    /// </summary>
    [Required]
    [MaxLength(50)]
    [Encrypted]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Token value - مشفر
    /// </summary>
    [Required]
    [Encrypted]
    public string Value { get; set; } = string.Empty;

    /// <summary>
    /// Token expiration date - مشفر
    /// </summary>
    [Encrypted]
    public DateTime? ExpiresAt { get; set; }

    /// <summary>
    /// Navigation property to user
    /// </summary>
    public virtual User User { get; set; } = null!;
}
