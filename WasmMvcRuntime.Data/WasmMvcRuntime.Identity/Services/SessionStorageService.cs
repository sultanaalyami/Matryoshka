using Microsoft.JSInterop;
using System.Text.Json;

namespace WasmMvcRuntime.Identity.Services;

/// <summary>
/// Service for managing user sessions in browser storage (localStorage/sessionStorage)
/// This simulates cookie-like behavior in Blazor WebAssembly
/// </summary>
public interface ISessionStorageService
{
    Task SaveSessionAsync(SessionData session);
    Task<SessionData?> GetSessionAsync();
    Task RemoveSessionAsync();
    Task<bool> HasActiveSessionAsync();
}

/// <summary>
/// Session storage implementation using browser localStorage
/// </summary>
public class SessionStorageService : ISessionStorageService
{
    private readonly IJSRuntime _jsRuntime;
    private const string SessionKey = "WasmMvcRuntime_Session";

    public SessionStorageService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <summary>
    /// Save user session to browser storage
    /// </summary>
    public async Task SaveSessionAsync(SessionData session)
    {
        try
        {
            var json = JsonSerializer.Serialize(session);
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", SessionKey, json);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SessionStorage] Error saving session: {ex.Message}");
            throw;
        }
    }

    /// <summary>
    /// Get user session from browser storage
    /// </summary>
    public async Task<SessionData?> GetSessionAsync()
    {
        try
        {
            var json = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", SessionKey);
            
            if (string.IsNullOrEmpty(json))
                return null;

            var session = JsonSerializer.Deserialize<SessionData>(json);

            // Check if session is expired
            if (session != null && session.ExpiresAt < DateTime.UtcNow)
            {
                await RemoveSessionAsync();
                return null;
            }

            return session;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SessionStorage] Error getting session: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Remove session from browser storage
    /// </summary>
    public async Task RemoveSessionAsync()
    {
        try
        {
            await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", SessionKey);
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[SessionStorage] Error removing session: {ex.Message}");
        }
    }

    /// <summary>
    /// Check if there's an active session
    /// </summary>
    public async Task<bool> HasActiveSessionAsync()
    {
        var session = await GetSessionAsync();
        return session != null && session.ExpiresAt > DateTime.UtcNow;
    }
}

/// <summary>
/// Session data stored in browser
/// </summary>
public class SessionData
{
    /// <summary>
    /// User ID
    /// </summary>
    public int UserId { get; set; }

    /// <summary>
    /// Username
    /// </summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>
    /// Email
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Full name
    /// </summary>
    public string FullName { get; set; } = string.Empty;

    /// <summary>
    /// User roles
    /// </summary>
    public List<string> Roles { get; set; } = new();

    /// <summary>
    /// Session creation time
    /// </summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>
    /// Session expiration time
    /// </summary>
    public DateTime ExpiresAt { get; set; }

    /// <summary>
    /// Remember me flag
    /// </summary>
    public bool RememberMe { get; set; }

    /// <summary>
    /// Security stamp (for validation)
    /// </summary>
    public string SecurityStamp { get; set; } = string.Empty;

    /// <summary>
    /// Additional user data
    /// </summary>
    public Dictionary<string, string> Claims { get; set; } = new();
}
