using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace FierWaller.Services;

/// <summary>
/// خدمة إدارة صلاحيات المسؤول
/// </summary>
public static class AdminPrivilegeManager
{
    private static bool _restartRequested = false;

    /// <summary>
    /// التحقق من تشغيل التطبيق كمسؤول
    /// </summary>
    public static bool IsRunningAsAdmin()
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return false;
        }

        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// إعادة تشغيل التطبيق كمسؤول
    /// </summary>
    public static RestartResult RestartAsAdmin(IHostApplicationLifetime? appLifetime = null)
    {
        if (!RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            return new RestartResult { Success = false, Message = "متاح فقط على Windows" };
        }

        if (IsRunningAsAdmin())
        {
            return new RestartResult { Success = true, Message = "التطبيق يعمل بالفعل كمسؤول" };
        }

        try
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrEmpty(exePath))
            {
                exePath = Process.GetCurrentProcess().MainModule?.FileName;
            }

            if (string.IsNullOrEmpty(exePath))
            {
                return new RestartResult { Success = false, Message = "لم يتم العثور على مسار التطبيق" };
            }

            var startInfo = new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas", // طلب صلاحيات المسؤول
                WorkingDirectory = Environment.CurrentDirectory
            };

            // نقل المعاملات الحالية
            var args = Environment.GetCommandLineArgs();
            if (args.Length > 1)
            {
                startInfo.Arguments = string.Join(" ", args.Skip(1));
            }

            // بدء العملية الجديدة
            var process = Process.Start(startInfo);
            
            if (process == null)
            {
                return new RestartResult { Success = false, Message = "فشل بدء العملية الجديدة" };
            }

            _restartRequested = true;

            // إيقاف التطبيق الحالي بشكل آمن
            if (appLifetime != null)
            {
                // استخدام IHostApplicationLifetime للإيقاف الآمن
                Task.Run(async () =>
                {
                    await Task.Delay(500); // انتظار قليلاً للسماح بإرسال الرد
                    appLifetime.StopApplication();
                });
            }
            else
            {
                // إيقاف بعد تأخير
                Task.Run(async () =>
                {
                    await Task.Delay(1000);
                    Environment.Exit(0);
                });
            }

            return new RestartResult 
            { 
                Success = true, 
                Message = "جاري إعادة التشغيل كمسؤول...",
                ProcessStarted = true
            };
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            // المستخدم رفض طلب UAC
            return new RestartResult { Success = false, Message = "تم رفض طلب صلاحيات المسؤول من قبل المستخدم" };
        }
        catch (Exception ex)
        {
            return new RestartResult { Success = false, Message = $"خطأ: {ex.Message}" };
        }
    }

    /// <summary>
    /// التحقق مما إذا تم طلب إعادة التشغيل
    /// </summary>
    public static bool IsRestartRequested => _restartRequested;

    /// <summary>
    /// الحصول على معلومات الصلاحيات الحالية
    /// </summary>
    public static AdminInfo GetAdminInfo()
    {
        var info = new AdminInfo
        {
            IsWindows = RuntimeInformation.IsOSPlatform(OSPlatform.Windows),
            IsAdmin = IsRunningAsAdmin()
        };

        if (info.IsWindows)
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                info.UserName = identity.Name;
                info.AuthenticationType = identity.AuthenticationType ?? "Unknown";
            }
            catch { }
        }

        return info;
    }
}

/// <summary>
/// معلومات صلاحيات المسؤول
/// </summary>
public class AdminInfo
{
    public bool IsWindows { get; set; }
    public bool IsAdmin { get; set; }
    public string UserName { get; set; } = "";
    public string AuthenticationType { get; set; } = "";
}

/// <summary>
/// نتيجة إعادة التشغيل
/// </summary>
public class RestartResult
{
    public bool Success { get; set; }
    public string Message { get; set; } = "";
    public bool ProcessStarted { get; set; }
}
