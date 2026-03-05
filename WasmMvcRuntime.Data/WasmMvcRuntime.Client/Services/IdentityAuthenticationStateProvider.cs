using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.JSInterop;
using System.Security.Claims;
using WasmMvcRuntime.Identity.Models;
using WasmMvcRuntime.Identity.Services;

namespace WasmMvcRuntime.Client.Services;

/// <summary>
/// Custom authentication state provider for Identity system with session persistence
/// </summary>
public class IdentityAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly IUserManager _userManager;
    private readonly ISessionStorageService _sessionStorage;
    private readonly IJSRuntime _jsRuntime;
    private User? _currentUser;
    private bool _isInitialized = false;
    
    // ✅ Enable/disable debug logging
    private const bool DEBUG_LOGGING = false;

    public IdentityAuthenticationStateProvider(
        IUserManager userManager,
        ISessionStorageService sessionStorage,
        IJSRuntime jsRuntime)
    {
        _userManager = userManager;
        _sessionStorage = sessionStorage;
        _jsRuntime = jsRuntime;
    }

    /// <summary>
    /// Gets the current user
    /// </summary>
    public User? CurrentUser => _currentUser;

    /// <summary>
    /// Gets the authentication state with session restoration
    /// </summary>
    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        // ✅ Initialize session on first call
        if (!_isInitialized)
        {
            await InitializeSessionAsync();
            _isInitialized = true;
        }

        if (_currentUser == null)
        {
            var anonymous = new ClaimsPrincipal(new ClaimsIdentity());
            return new AuthenticationState(anonymous);
        }

        var identity = CreateClaimsIdentity(_currentUser);
        var user = new ClaimsPrincipal(identity);
        return new AuthenticationState(user);
    }

    /// <summary>
    /// Initialize session from storage
    /// </summary>
    private async Task InitializeSessionAsync()
    {
        try
        {
            var session = await _sessionStorage.GetSessionAsync();
            
            if (session == null)
            {
                await LogAsync("No saved session found");
                return;
            }

            await LogAsync($"Restoring session for user ID: {session.UserId}");

            // Validate and restore user from session
            var user = await _userManager.FindByIdAsync(session.UserId);
            
            if (user == null)
            {
                await LogAsync("⚠️ User not found, clearing session");
                await _sessionStorage.RemoveSessionAsync();
                return;
            }

            // Verify security stamp matches
            if (user.SecurityStamp != session.SecurityStamp)
            {
                await LogAsync($"⚠️ Security stamp mismatch (DB: {user.SecurityStamp?.Substring(0, 8)}..., Session: {session.SecurityStamp?.Substring(0, 8)}...), clearing session");
                await _sessionStorage.RemoveSessionAsync();
                return;
            }

            // Verify user is still active
            if (!user.IsActive)
            {
                await LogAsync("⚠️ User is inactive, clearing session");
                await _sessionStorage.RemoveSessionAsync();
                return;
            }

            _currentUser = user;
            await LogAsync($"✅ Session restored for user: {user.UserName}");
        }
        catch (Exception ex)
        {
            await LogAsync($"❌ Error initializing session: {ex.Message}");
            // Clear invalid session
            await _sessionStorage.RemoveSessionAsync();
        }
    }

    /// <summary>
    /// Marks the user as authenticated
    /// </summary>
    public async Task MarkUserAsAuthenticatedAsync(User user)
    {
        _currentUser = user;

        // Reload user with roles
        _currentUser = await _userManager.FindByIdAsync(user.Id);

        var identity = CreateClaimsIdentity(_currentUser!);
        var claimsPrincipal = new ClaimsPrincipal(identity);

        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(claimsPrincipal)));
        
        await LogAsync($"✅ User authenticated: {_currentUser.UserName}");
    }

    /// <summary>
    /// Marks the user as logged out
    /// </summary>
    public void MarkUserAsLoggedOut()
    {
        var username = _currentUser?.UserName;
        _currentUser = null;

        var anonymous = new ClaimsPrincipal(new ClaimsIdentity());
        NotifyAuthenticationStateChanged(Task.FromResult(new AuthenticationState(anonymous)));
        
        _ = LogAsync($"✅ User logged out: {username}");
    }

    /// <summary>
    /// Force refresh authentication state
    /// </summary>
    public async Task RefreshAuthenticationStateAsync()
    {
        await LogAsync("🔄 Refreshing authentication state...");
        _isInitialized = false;
        await InitializeSessionAsync();
        
        var state = await GetAuthenticationStateAsync();
        NotifyAuthenticationStateChanged(Task.FromResult(state));
    }

    /// <summary>
    /// Gets the current user ID
    /// </summary>
    public int? GetCurrentUserId()
    {
        return _currentUser?.Id;
    }

    /// <summary>
    /// Gets the current username
    /// </summary>
    public string? GetCurrentUserName()
    {
        return _currentUser?.UserName;
    }

    /// <summary>
    /// Checks if user is authenticated
    /// </summary>
    public bool IsAuthenticated => _currentUser != null;

    /// <summary>
    /// Checks if user is in a specific role
    /// </summary>
    public async Task<bool> IsInRoleAsync(string roleName)
    {
        if (_currentUser == null)
            return false;

        return await _userManager.IsInRoleAsync(_currentUser, roleName);
    }

    private ClaimsIdentity CreateClaimsIdentity(User user)
    {
        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new Claim(ClaimTypes.Name, user.UserName),
            new Claim(ClaimTypes.Email, user.Email),
            new Claim("FullName", user.FullName)
        };

        // Add first and last name if available
        if (!string.IsNullOrEmpty(user.FirstName))
            claims.Add(new Claim(ClaimTypes.GivenName, user.FirstName));

        if (!string.IsNullOrEmpty(user.LastName))
            claims.Add(new Claim(ClaimTypes.Surname, user.LastName));

        // Add phone if available
        if (!string.IsNullOrEmpty(user.PhoneNumber))
            claims.Add(new Claim(ClaimTypes.MobilePhone, user.PhoneNumber));

        // Add roles
        foreach (var userRole in user.UserRoles)
        {
            claims.Add(new Claim(ClaimTypes.Role, userRole.Role.Name));
        }

        return new ClaimsIdentity(claims, "Identity");
    }
    
    /// <summary>
    /// Log to console (only if DEBUG_LOGGING is enabled)
    /// </summary>
    private async Task LogAsync(string message)
    {
        if (!DEBUG_LOGGING) return;
        
        try
        {
            await _jsRuntime.InvokeVoidAsync("console.log", $"[Auth] {message}");
        }
        catch
        {
            // Ignore logging errors
        }
    }
}
