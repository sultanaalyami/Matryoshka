using EntityCrypt.Core.Models;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TaskTreeManagement.Core.Models;

namespace TaskTreeManagement.Core.Encryption;

/// <summary>
/// مدير التشفير الهرمي - يدير عملية التشفير متعددة الطبقات
/// </summary>
public class HierarchicalEncryptionManager : IEncryptionService
{
    private readonly string _instanceKey;
    private readonly string _baseTimestamp;
    private readonly Dictionary<string, EncryptionLayer> _encryptionChain;
    private readonly List<LogEntry> _logs;

    public HierarchicalEncryptionManager(string? instanceKey = null)
    {
        _instanceKey = instanceKey ?? GenerateInstanceKey();
        _baseTimestamp = DateTime.UtcNow.ToString("yyyyMMddHHmmss");
        _encryptionChain = new Dictionary<string, EncryptionLayer>();
        _logs = new List<LogEntry>();
        
        Log("تهيئة نظام التشفير الهرمي", new { _instanceKey, _baseTimestamp });
    }

    #region Public Properties

    public string InstanceKey => _instanceKey;
    public string BaseTimestamp => _baseTimestamp;
    public IReadOnlyList<LogEntry> Logs => _logs.AsReadOnly();

    #endregion

    #region Key Generation

    /// <summary>
    /// توليد مفتاح كائن فريد (InstanceKey)
    /// </summary>
    private string GenerateInstanceKey()
    {
        using var rng = RandomNumberGenerator.Create();
        var randomBytes = new byte[16];
        rng.GetBytes(randomBytes);
        return Convert.ToHexString(randomBytes).ToLower();
    }

    #endregion

    #region Hashing Functions

    /// <summary>
    /// حساب SHA256 Hash
    /// </summary>
    private string ComputeSHA256(string input)
    {
        var bytes = Encoding.UTF8.GetBytes(input);
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash).ToLower();
    }

    #endregion

    #region AES Encryption/Decryption

    /// <summary>
    /// تشفير النص باستخدام AES
    /// </summary>
    public string EncryptAES(string plainText, string key)
    {
        Log("📥 مدخلات EncryptAES", new { plainText, key = key[..20] + "..." });

        using var aes = Aes.Create();
        
        // استخدام أول 32 بايت من hash المفتاح
        var keyHash = ComputeSHA256(key);
        aes.Key = Encoding.UTF8.GetBytes(keyHash[..32]);
        aes.GenerateIV();
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var encryptor = aes.CreateEncryptor();
        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        var encryptedBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        // دمج IV مع البيانات المشفرة
        var result = new byte[aes.IV.Length + encryptedBytes.Length];
        Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);
        Buffer.BlockCopy(encryptedBytes, 0, result, aes.IV.Length, encryptedBytes.Length);

        var encryptedValue = Convert.ToBase64String(result);
        
        Log("📤 مخرجات EncryptAES", new { 
            encryptedValue = encryptedValue[..50] + "...",
            fullLength = encryptedValue.Length
        });

        return encryptedValue;
    }

    /// <summary>
    /// فك تشفير النص المشفر بـ AES
    /// </summary>
    public string DecryptAES(string cipherText, string key)
    {
        Log("📥 مدخلات DecryptAES", new { 
            cipherText = cipherText[..50] + "...",
            key = key[..20] + "..."
        });

        using var aes = Aes.Create();
        var fullCipher = Convert.FromBase64String(cipherText);

        // استخراج IV
        var iv = new byte[aes.IV.Length];
        var cipher = new byte[fullCipher.Length - iv.Length];

        Buffer.BlockCopy(fullCipher, 0, iv, 0, iv.Length);
        Buffer.BlockCopy(fullCipher, iv.Length, cipher, 0, cipher.Length);

        // استخدام أول 32 بايت من hash المفتاح
        var keyHash = ComputeSHA256(key);
        aes.Key = Encoding.UTF8.GetBytes(keyHash[..32]);
        aes.IV = iv;
        aes.Mode = CipherMode.CBC;
        aes.Padding = PaddingMode.PKCS7;

        using var decryptor = aes.CreateDecryptor();
        var decryptedBytes = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
        var decryptedValue = Encoding.UTF8.GetString(decryptedBytes);

        Log("📤 مخرجات DecryptAES", new { decryptedValue });

        return decryptedValue;
    }

    #endregion

    #region Layer Management

    /// <summary>
    /// إنشاء طبقة تشفير جديدة
    /// </summary>
    public EncryptionLayer CreateEncryptionLayer(string tableBaseName, string? previousHash = null)
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();

        Log("📥 مدخلات createEncryptionLayer", new
        {
            tableBaseName,
            previousHash = previousHash ?? "null (الجدول الأول)",
            instanceKey = _instanceKey,
            timestamp
        });

        // تحديد البذرة
        var layerSeed = previousHash != null
            ? $"{previousHash}_{timestamp}"
            : $"{_instanceKey}_{timestamp}";

        Log("🌱 البذرة المستخدمة", new { layerSeed });

        // إنشاء hash الجدول
        var tableHash = ComputeSHA256(layerSeed);
        Log("🔐 Hash الجدول", new { tableHash });

        // اسم الجدول المشفر
        var tableName = previousHash != null
            ? $"tbl_{tableHash[..16]}"
            : $"tbl_{_instanceKey[..8]}_{timestamp}";

        Log("📋 اسم الجدول المشفر", new { tableName });

        // مفتاح تشفير الحقول
        var fieldEncryptionKey = ComputeSHA256($"{tableHash}_fields");
        Log("🔑 مفتاح تشفير الحقول", new { fieldEncryptionKey });

        var layer = new EncryptionLayer
        {
            TableName = tableName,
            TableBaseName = tableBaseName,
            TableHash = tableHash,
            FieldEncryptionKey = fieldEncryptionKey,
            PreviousHash = previousHash,
            Timestamp = timestamp
        };

        _encryptionChain[tableName] = layer;

        Log("📤 مخرجات createEncryptionLayer", layer);

        return layer;
    }

    /// <summary>
    /// الحصول على طبقة بواسطة اسم الجدول
    /// </summary>
    public EncryptionLayer? GetLayerByTableName(string tableName)
    {
        return _encryptionChain.GetValueOrDefault(tableName);
    }

    #endregion

    #region Field Encryption

    /// <summary>
    /// تشفير اسم حقل
    /// </summary>
    public string EncryptFieldName(string fieldName, string tableHash)
    {
        Log("📥 مدخلات encryptFieldName", new { fieldName, tableHash });

        var fieldHash = ComputeSHA256($"{tableHash}_{fieldName}");
        var encryptedName = $"fld_{fieldHash[..12]}";

        Log("📤 مخرجات encryptFieldName", new
        {
            originalName = fieldName,
            encryptedName,
            fullHash = fieldHash
        });

        return encryptedName;
    }

    /// <summary>
    /// تشفير قيمة حقل
    /// </summary>
    public string EncryptFieldValue(string value, string fieldEncryptionKey)
    {
        return EncryptAES(value, fieldEncryptionKey);
    }

    /// <summary>
    /// فك تشفير قيمة حقل
    /// </summary>
    public string DecryptFieldValue(string encryptedValue, string fieldEncryptionKey)
    {
        return DecryptAES(encryptedValue, fieldEncryptionKey);
    }

    #endregion

    #region Row Operations

    /// <summary>
    /// تشفير صف كامل من البيانات
    /// </summary>
    public Dictionary<string, string> EncryptRow(
        Dictionary<string, string> row,
        EncryptionLayer layer)
    {
        Log("📥 مدخلات encryptRow", new
        {
            row,
            layer = new { layer.TableName, layer.TableBaseName }
        });

        var encryptedRow = new Dictionary<string, string>();

        foreach (var (fieldName, value) in row)
        {
            var encryptedFieldName = EncryptFieldName(fieldName, layer.TableHash);
            var encryptedValue = EncryptFieldValue(value, layer.FieldEncryptionKey);
            encryptedRow[encryptedFieldName] = encryptedValue;
        }

        Log("📤 مخرجات encryptRow", new
        {
            encryptedRow = encryptedRow.ToDictionary(
                kvp => kvp.Key,
                kvp => kvp.Value[..Math.Min(30, kvp.Value.Length)] + "..."
            )
        });

        return encryptedRow;
    }

    /// <summary>
    /// فك تشفير صف كامل
    /// </summary>
    public Dictionary<string, string> DecryptRow(
        Dictionary<string, string> encryptedRow,
        EncryptionLayer layer,
        Dictionary<string, string> fieldMapping)
    {
        Log("📥 مدخلات decryptRow", new
        {
            encryptedRowKeys = encryptedRow.Keys,
            fieldMapping,
            layer = new { layer.TableName, layer.TableBaseName }
        });

        var decryptedRow = new Dictionary<string, string>();

        foreach (var (encryptedFieldName, encryptedValue) in encryptedRow)
        {
            if (fieldMapping.TryGetValue(encryptedFieldName, out var originalFieldName))
            {
                var decryptedValue = DecryptFieldValue(encryptedValue, layer.FieldEncryptionKey);
                decryptedRow[originalFieldName] = decryptedValue;
            }
        }

        Log("📤 مخرجات decryptRow", new { decryptedRow });

        return decryptedRow;
    }

    #endregion

    #region Schema Generation

    /// <summary>
    /// توليد schema كامل لقاعدة البيانات
    /// </summary>
    public DatabaseSchema GenerateDatabaseSchema(List<string> tables)
    {
        string? previousHash = null;
        var layers = new List<EncryptionLayer>();

        foreach (var tableBaseName in tables)
        {
            var layer = CreateEncryptionLayer(tableBaseName, previousHash);
            layers.Add(layer);
            previousHash = layer.TableHash;
        }

        return new DatabaseSchema
        {
            DatabaseName = GetDatabaseName(),
            InstanceKey = _instanceKey,
            Layers = layers,
            CreatedAt = DateTime.UtcNow
        };
    }

    /// <summary>
    /// الحصول على اسم قاعدة البيانات
    /// </summary>
    public string GetDatabaseName()
    {
        return $"task_{_baseTimestamp}_{_instanceKey}";
    }

    #endregion

    #region Export/Import

    /// <summary>
    /// تصدير معلومات التشفير
    /// </summary>
    public string ExportEncryptionManifest()
    {
        var manifest = new
        {
            InstanceKey = _instanceKey,
            BaseTimestamp = _baseTimestamp,
            DatabaseName = GetDatabaseName(),
            Layers = _encryptionChain.Values.Select(layer => new
            {
                layer.TableName,
                layer.TableHash,
                layer.Timestamp
            })
        };

        return JsonSerializer.Serialize(manifest, new JsonSerializerOptions
        {
            WriteIndented = true
        });
    }

    #endregion

    #region IEncryptionService Implementation

    public object EncryptData(object data)
    {
        var json = JsonSerializer.Serialize(data);
        var encrypted = EncryptAES(json, _instanceKey);
        return new { EncryptedData = encrypted };
    }

    public object DecryptData(string encryptedData)
    {
        var decrypted = DecryptAES(encryptedData, _instanceKey);
        return JsonSerializer.Deserialize<object>(decrypted) ?? new { };
    }

    #endregion

    #region Logging

    private void Log(string message, object? data = null)
    {
        _logs.Add(new LogEntry
        {
            Message = message,
            Data = data,
            Timestamp = DateTime.UtcNow
        });
    }

    public void ClearLogs()
    {
        _logs.Clear();
    }

    #endregion
}

/// <summary>
/// سجل لتوثيق العمليات
/// </summary>
public class LogEntry
{
    public string Message { get; init; } = string.Empty;
    public object? Data { get; init; }
    public DateTime Timestamp { get; init; }
}
