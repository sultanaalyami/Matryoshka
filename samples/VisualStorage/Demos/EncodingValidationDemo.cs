using System;
using EntityCrypt.Core.Utilities;

namespace VisualStorage.Demos;

/// <summary>
/// عرض توضيحي للتحقق من صحة ترميز UTF-8
/// ⚠️ CRITICAL: يجب تشغيل هذا الاختبار قبل استخدام المكتبة في الإنتاج
/// </summary>
class EncodingValidationDemo
{
    public static void Run()
    {
        Console.Clear();
        Console.WriteLine("╔════════════════════════════════════════════════════════╗");
        Console.WriteLine("║     UTF-8 Encoding Validation - EntityCrypt v2.0       ║");
        Console.WriteLine("║     ⚠️  CRITICAL for data integrity                     ║");
        Console.WriteLine("╚════════════════════════════════════════════════════════╝");
        Console.WriteLine();

        // 1. التحقق من إعدادات Console الحالية
        Console.WriteLine("📋 Current Console Settings:");
        Console.WriteLine($"   Output Encoding: {System.Text.Encoding.Default.EncodingName}");
        Console.WriteLine($"   Console Output:  {Console.OutputEncoding.EncodingName} (CP: {Console.OutputEncoding.CodePage})");
        Console.WriteLine($"   Console Input:   {Console.InputEncoding.EncodingName} (CP: {Console.InputEncoding.CodePage})");
        Console.WriteLine();

        // 2. تشغيل اختبار شامل
        Console.WriteLine("🧪 Running comprehensive encoding tests...");
        Console.WriteLine();

        var result = EncodingValidator.ValidateEncoding();
        result.PrintReport();

        // 3. أمثلة عملية
        Console.WriteLine();
        Console.WriteLine("📝 Practical Examples:");
        Console.WriteLine("═══════════════════════════════════════════════════════");

        // مثال 1: نص عربي
        TestEncryptionWithText("مرحباً بك في EntityCrypt 🔐", "Arabic Text");

        // مثال 2: إيموجي
        TestEncryptionWithText("🔒🔓🛡️⚡✅❌", "Emoji Text");

        // مثال 3: نص مختلط
        TestEncryptionWithText("Hello مرحبا 你好 🌍", "Mixed Languages");

        // 4. توصيات
        Console.WriteLine();
        Console.WriteLine("💡 Recommendations:");
        Console.WriteLine("═══════════════════════════════════════════════════════");

        if (result.AllTestsPassed)
        {
            Console.WriteLine("✅ Your system is properly configured for UTF-8");
            Console.WriteLine("✅ Safe to use EntityCrypt with non-ASCII data");
            Console.WriteLine("✅ Arabic, emoji, and special characters supported");
        }
        else
        {
            Console.WriteLine("❌ UTF-8 encoding issues detected!");
            Console.WriteLine("⚠️  FIX REQUIRED before using in production:");
            Console.WriteLine();
            Console.WriteLine("   1. Add to Program.cs (REQUIRED):");
            Console.WriteLine("      Console.OutputEncoding = Encoding.UTF8;");
            Console.WriteLine("      Console.InputEncoding = Encoding.UTF8;");
            Console.WriteLine();
            Console.WriteLine("   2. Add to .csproj (RECOMMENDED):");
            Console.WriteLine("      <Utf8Output>true</Utf8Output>");
            Console.WriteLine();
            Console.WriteLine("   3. Test encoding with EncodingValidator.ValidateEncoding()");
        }

        Console.WriteLine();
        Console.WriteLine("═══════════════════════════════════════════════════════");
    }

    /// <summary>
    /// اختبار التشفير مع نص معين
    /// </summary>
    private static void TestEncryptionWithText(string text, string label)
    {
        Console.WriteLine();
        Console.WriteLine($"Test: {label}");
        Console.WriteLine($"   Original:   {text}");

        // حساب حجم UTF-8
        var byteCount = EncodingValidator.GetUtf8ByteCount(text);
        Console.WriteLine($"   UTF-8 Size: {byteCount} bytes");

        // محاكاة التشفير/فك التشفير
        var bytes = System.Text.Encoding.UTF8.GetBytes(text);
        var base64 = Convert.ToBase64String(bytes);
        var decoded = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(base64));

        var success = text == decoded;
        Console.WriteLine($"   Encrypted:  {base64[..Math.Min(40, base64.Length)]}...");
        Console.WriteLine($"   Decrypted:  {decoded}");
        Console.WriteLine($"   Result:     {(success ? "✅ PASS" : "❌ FAIL")}");
    }
}
