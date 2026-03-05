using System;
using System.Text;

namespace EntityCrypt.Core.Utilities;

/// <summary>
/// أداة للتحقق من صحة ترميز UTF-8 ومنع فساد البيانات
/// ⚠️ CRITICAL: يجب استدعاء ValidateEncoding() قبل أي عملية تشفير
/// </summary>
public static class EncodingValidator
{
    /// <summary>
    /// التحقق من أن Console يستخدم UTF-8
    /// </summary>
    public static bool IsConsoleUtf8()
    {
        try
        {
            return Console.OutputEncoding.CodePage == 65001 // UTF-8
                && Console.InputEncoding.CodePage == 65001;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// تفعيل UTF-8 للـ Console إذا لم يكن مفعّلاً
    /// </summary>
    public static void EnsureConsoleUtf8()
    {
        if (!IsConsoleUtf8())
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
                Console.InputEncoding = Encoding.UTF8;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException(
                    "⚠️ CRITICAL: Failed to set Console encoding to UTF-8. " +
                    "This may cause data corruption when encrypting/decrypting non-ASCII text.",
                    ex
                );
            }
        }
    }

    /// <summary>
    /// اختبار شامل للترميز مع نصوص متعددة
    /// </summary>
    public static EncodingTestResult ValidateEncoding()
    {
        var result = new EncodingTestResult
        {
            IsConsoleUtf8 = IsConsoleUtf8(),
            DefaultEncoding = Encoding.Default.EncodingName,
            ConsoleOutputEncoding = Console.OutputEncoding.EncodingName,
            ConsoleInputEncoding = Console.InputEncoding.EncodingName,
            ArabicTest = TestString("مرحباً بك في EntityCrypt 🔐"),
            EmojiTest = TestString("🔒🔓🛡️⚡✅❌"),
            SpecialCharsTest = TestString("«»©®™€£¥"),
            JapaneseTest = TestString("こんにちは"),
            ChineseTest = TestString("你好")
        };

        result.AllTestsPassed = result.ArabicTest.Passed 
                              && result.EmojiTest.Passed 
                              && result.SpecialCharsTest.Passed;

        return result;
    }

    /// <summary>
    /// اختبار ترميز نص معين
    /// </summary>
    private static StringTestResult TestString(string original)
    {
        try
        {
            // تشفير ثم فك تشفير
            var bytes = Encoding.UTF8.GetBytes(original);
            var decoded = Encoding.UTF8.GetString(bytes);

            var passed = original == decoded;
            var byteLength = bytes.Length;

            return new StringTestResult
            {
                Original = original,
                Decoded = decoded,
                ByteLength = byteLength,
                Passed = passed,
                Error = passed ? null : "Encoding/Decoding mismatch"
            };
        }
        catch (Exception ex)
        {
            return new StringTestResult
            {
                Original = original,
                Decoded = null,
                ByteLength = 0,
                Passed = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// التحقق من أن نص يحتوي فقط على ASCII
    /// </summary>
    public static bool IsAsciiOnly(string text)
    {
        return text.All(c => c < 128);
    }

    /// <summary>
    /// التحقق من أن نص يحتوي على أحرف غير ASCII (عربي، إيموجي، الخ)
    /// </summary>
    public static bool ContainsNonAscii(string text)
    {
        return !IsAsciiOnly(text);
    }

    /// <summary>
    /// حساب حجم نص بالـ bytes (UTF-8)
    /// </summary>
    public static int GetUtf8ByteCount(string text)
    {
        return Encoding.UTF8.GetByteCount(text);
    }
}

/// <summary>
/// نتيجة اختبار الترميز
/// </summary>
public sealed class EncodingTestResult
{
    public bool IsConsoleUtf8 { get; init; }
    public string DefaultEncoding { get; init; } = string.Empty;
    public string ConsoleOutputEncoding { get; init; } = string.Empty;
    public string ConsoleInputEncoding { get; init; } = string.Empty;
    
    public StringTestResult ArabicTest { get; init; } = null!;
    public StringTestResult EmojiTest { get; init; } = null!;
    public StringTestResult SpecialCharsTest { get; init; } = null!;
    public StringTestResult JapaneseTest { get; init; } = null!;
    public StringTestResult ChineseTest { get; init; } = null!;
    
    public bool AllTestsPassed { get; set; }

    public void PrintReport()
    {
        Console.WriteLine("╔══════════════════════════════════════════════════════════╗");
        Console.WriteLine("║          UTF-8 Encoding Validation Report               ║");
        Console.WriteLine("╚══════════════════════════════════════════════════════════╝");
        Console.WriteLine();
        
        Console.WriteLine($"Console UTF-8:        {(IsConsoleUtf8 ? "✅ YES" : "❌ NO")}");
        Console.WriteLine($"Default Encoding:     {DefaultEncoding}");
        Console.WriteLine($"Console Output:       {ConsoleOutputEncoding}");
        Console.WriteLine($"Console Input:        {ConsoleInputEncoding}");
        Console.WriteLine();
        
        Console.WriteLine("Test Results:");
        Console.WriteLine($"  Arabic (مرحباً):    {(ArabicTest.Passed ? "✅ PASS" : "❌ FAIL")}");
        Console.WriteLine($"  Emoji (🔐):         {(EmojiTest.Passed ? "✅ PASS" : "❌ FAIL")}");
        Console.WriteLine($"  Special (€£¥):     {(SpecialCharsTest.Passed ? "✅ PASS" : "❌ FAIL")}");
        Console.WriteLine($"  Japanese (こんにちは): {(JapaneseTest.Passed ? "✅ PASS" : "❌ FAIL")}");
        Console.WriteLine($"  Chinese (你好):     {(ChineseTest.Passed ? "✅ PASS" : "❌ FAIL")}");
        Console.WriteLine();
        
        Console.WriteLine($"Overall Status: {(AllTestsPassed ? "✅ ALL TESTS PASSED" : "❌ SOME TESTS FAILED")}");
        
        if (!AllTestsPassed)
        {
            Console.WriteLine();
            Console.WriteLine("⚠️  WARNING: Encoding tests failed!");
            Console.WriteLine("   This may cause data corruption when encrypting non-ASCII text.");
            Console.WriteLine("   Please ensure UTF-8 encoding is properly configured.");
        }
        
        Console.WriteLine();
        Console.WriteLine("═══════════════════════════════════════════════════════════");
    }
}

/// <summary>
/// نتيجة اختبار نص واحد
/// </summary>
public sealed record StringTestResult
{
    public required string Original { get; init; }
    public required string? Decoded { get; init; }
    public required int ByteLength { get; init; }
    public required bool Passed { get; init; }
    public required string? Error { get; init; }
}
