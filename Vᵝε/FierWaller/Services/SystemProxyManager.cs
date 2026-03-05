using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace FierWaller.Services;

/// <summary>
/// خدمة إدارة إعدادات Proxy في النظام (Windows)
/// </summary>
[SupportedOSPlatform("windows")]
public class SystemProxyManager : IDisposable
{
    private const string InternetSettingsKey = @"Software\Microsoft\Windows\CurrentVersion\Internet Settings";
    
    // حفظ الإعدادات الأصلية
    private bool _originalProxyEnabled;
    private string? _originalProxyServer;
    private string? _originalProxyOverride;
    private bool _isModified;

    [DllImport("wininet.dll")]
    private static extern bool InternetSetOption(IntPtr hInternet, int dwOption, IntPtr lpBuffer, int dwBufferLength);

    private const int INTERNET_OPTION_SETTINGS_CHANGED = 39;
    private const int INTERNET_OPTION_REFRESH = 37;

    /// <summary>
    /// حفظ الإعدادات الحالية
    /// </summary>
    public void SaveCurrentSettings()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, false);
            if (key != null)
            {
                _originalProxyEnabled = (int)(key.GetValue("ProxyEnable", 0) ?? 0) == 1;
                _originalProxyServer = key.GetValue("ProxyServer") as string;
                _originalProxyOverride = key.GetValue("ProxyOverride") as string;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"خطأ في حفظ إعدادات Proxy: {ex.Message}");
        }
    }

    /// <summary>
    /// تعيين Proxy النظام
    /// </summary>
    public bool SetSystemProxy(string proxyAddress, int port, string? bypass = null)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            Console.WriteLine("تعيين Proxy النظام متاح فقط على Windows");
            return false;
        }

        try
        {
            // حفظ الإعدادات الأصلية أولاً
            if (!_isModified)
            {
                SaveCurrentSettings();
            }

            using var key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, true);
            if (key == null) return false;

            // تعيين الإعدادات الجديدة
            key.SetValue("ProxyEnable", 1, RegistryValueKind.DWord);
            key.SetValue("ProxyServer", $"{proxyAddress}:{port}", RegistryValueKind.String);
            
            // تعيين الاستثناءات (localhost وغيرها)
            var bypassList = bypass ?? "<local>;localhost;127.0.0.1";
            key.SetValue("ProxyOverride", bypassList, RegistryValueKind.String);

            _isModified = true;

            // إعلام النظام بالتغييرات
            RefreshSystemProxy();

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"خطأ في تعيين Proxy النظام: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// إعادة الإعدادات الأصلية
    /// </summary>
    public bool RestoreOriginalSettings()
    {
        if (!_isModified) return true;

        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, true);
            if (key == null) return false;

            // إعادة الإعدادات الأصلية
            key.SetValue("ProxyEnable", _originalProxyEnabled ? 1 : 0, RegistryValueKind.DWord);
            
            if (!string.IsNullOrEmpty(_originalProxyServer))
            {
                key.SetValue("ProxyServer", _originalProxyServer, RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue("ProxyServer", false);
            }

            if (!string.IsNullOrEmpty(_originalProxyOverride))
            {
                key.SetValue("ProxyOverride", _originalProxyOverride, RegistryValueKind.String);
            }
            else
            {
                key.DeleteValue("ProxyOverride", false);
            }

            _isModified = false;

            // إعلام النظام بالتغييرات
            RefreshSystemProxy();

            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"خطأ في إعادة إعدادات Proxy: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// تعطيل Proxy النظام
    /// </summary>
    public bool DisableSystemProxy()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, true);
            if (key == null) return false;

            key.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);

            RefreshSystemProxy();
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"خطأ في تعطيل Proxy: {ex.Message}");
            return false;
        }
    }

    /// <summary>
    /// الحصول على إعدادات Proxy الحالية
    /// </summary>
    public (bool enabled, string? server, string? bypass) GetCurrentSettings()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(InternetSettingsKey, false);
            if (key != null)
            {
                var enabled = (int)(key.GetValue("ProxyEnable", 0) ?? 0) == 1;
                var server = key.GetValue("ProxyServer") as string;
                var bypass = key.GetValue("ProxyOverride") as string;
                return (enabled, server, bypass);
            }
        }
        catch { }

        return (false, null, null);
    }

    /// <summary>
    /// تحديث إعدادات Proxy في النظام
    /// </summary>
    private static void RefreshSystemProxy()
    {
        try
        {
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_SETTINGS_CHANGED, IntPtr.Zero, 0);
            InternetSetOption(IntPtr.Zero, INTERNET_OPTION_REFRESH, IntPtr.Zero, 0);
        }
        catch { }
    }

    public void Dispose()
    {
        // إعادة الإعدادات عند التخلص من الكائن
        RestoreOriginalSettings();
    }
}
