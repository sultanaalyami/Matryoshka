using System;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using VBackend.Services;

// 🔐 تهيئة خدمة التشفير
var encryptionService = new EncryptionService();

Console.WriteLine("═══════════════════════════════════════════════════════════════");
Console.WriteLine("  VBackend - Encryption Service for Blazor WASM");
Console.WriteLine("═══════════════════════════════════════════════════════════════");
Console.WriteLine($"✅ Node.js Version: {EncryptionAPI.GetNodeVersion()}");
Console.WriteLine($"✅ Encryption Service: Ready");
Console.WriteLine("═══════════════════════════════════════════════════════════════");

return 0;

public partial class EncryptionAPI
{
    private static readonly EncryptionService _service = new();

    /// <summary>
    /// تشفير قيمة
    /// </summary>
    [JSExport]
    public static string Encrypt(string value, string layerName)
    {
        try
        {
            var result = _service.Encrypt(value, layerName);
            return JsonSerializer.Serialize(result);
        }
        catch (Exception ex)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                error = ex.Message
            });
        }
    }

    /// <summary>
    /// فك تشفير قيمة
    /// </summary>
    [JSExport]
    public static string Decrypt(string encryptedValue, string layerName)
    {
        try
        {
            var result = _service.Decrypt(encryptedValue, layerName);
            return JsonSerializer.Serialize(result);
        }
        catch (Exception ex)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                error = ex.Message
            });
        }
    }

    /// <summary>
    /// تشفير JSON كامل
    /// </summary>
    [JSExport]
    public static string EncryptJson(string jsonValue, string layerName)
    {
        try
        {
            var result = _service.Encrypt(jsonValue, layerName);
            return JsonSerializer.Serialize(result);
        }
        catch (Exception ex)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                error = ex.Message
            });
        }
    }

    /// <summary>
    /// فك تشفير JSON
    /// </summary>
    [JSExport]
    public static string DecryptJson(string encryptedJson, string layerName)
    {
        try
        {
            var result = _service.Decrypt(encryptedJson, layerName);
            return JsonSerializer.Serialize(result);
        }
        catch (Exception ex)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                error = ex.Message
            });
        }
    }

    /// <summary>
    /// الحصول على إحصائيات الأداء
    /// </summary>
    [JSExport]
    public static string GetStats()
    {
        try
        {
            var stats = _service.GetPerformanceStats();
            return JsonSerializer.Serialize(stats);
        }
        catch (Exception ex)
        {
            return JsonSerializer.Serialize(new
            {
                success = false,
                error = ex.Message
            });
        }
    }

    /// <summary>
    /// رسالة ترحيب
    /// </summary>
    [JSExport]
    public static string Greeting()
    {
        var text = $"VBackend Encryption Service Ready! Node: {GetNodeVersion()}";
        return text;
    }

    [JSImport("node.process.version", "main.mjs")]
    public static partial string GetNodeVersion();
}
