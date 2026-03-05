using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using EntityCrypt.Core.Encryption;
using EntityCrypt.EFCore.Attributes;

namespace VBackend.Services;

/// <summary>
/// خدمة تشفير شفافة تعمل في V8/Node.js
/// تدعم جميع ميزات EntityCrypt بدون قيود WebAssembly
/// </summary>
public sealed class EncryptionService : IDisposable
{
    private readonly HierarchicalEncryptionManager _manager;
    private readonly Dictionary<string, DateTime> _sessionCache = new();
    private readonly SemaphoreSlim _lock = new(1, 1);

    public EncryptionService(string? instanceKey = null)
    {
        // ✅ في V8، كل شيء مدعوم!
        _manager = new HierarchicalEncryptionManager(instanceKey);
        
        Console.WriteLine($"🔐 [VBackend] EncryptionService initialized");
        Console.WriteLine($"   Instance Key: {_manager.InstanceKey[..16]}...");
        Console.WriteLine($"   Environment: {_manager.Environment.Platform}");
        Console.WriteLine($"   Runtime: {_manager.Environment.Runtime}");
    }

    #region Encryption API

    /// <summary>
    /// تشفير قيمة واحدة
    /// </summary>
    public EncryptionResult Encrypt(string value, string layerName)
    {
        try
        {
            var layer = _manager.CreateEncryptionLayer(layerName);
            var encrypted = _manager.EncryptFieldValue(value, layer);
            
            return new EncryptionResult
            {
                Success = true,
                Value = encrypted,
                LayerName = layerName
            };
        }
        catch (Exception ex)
        {
            return new EncryptionResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// فك تشفير قيمة واحدة
    /// </summary>
    public EncryptionResult Decrypt(string encryptedValue, string layerName)
    {
        try
        {
            var layer = _manager.GetLayerByTableName(layerName) 
                       ?? _manager.CreateEncryptionLayer(layerName);
            
            var decrypted = _manager.DecryptFieldValue(encryptedValue, layer);
            
            return new EncryptionResult
            {
                Success = true,
                Value = decrypted,
                LayerName = layerName
            };
        }
        catch (Exception ex)
        {
            return new EncryptionResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// تشفير كائن كامل (JSON)
    /// </summary>
    public EncryptionResult EncryptObject<T>(T obj, string layerName) where T : class
    {
        try
        {
            var json = JsonSerializer.Serialize(obj);
            return Encrypt(json, layerName);
        }
        catch (Exception ex)
        {
            return new EncryptionResult
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// فك تشفير كائن كامل (JSON)
    /// </summary>
    public EncryptionResult<T> DecryptObject<T>(string encryptedJson, string layerName) where T : class
    {
        try
        {
            var decryptResult = Decrypt(encryptedJson, layerName);
            
            if (!decryptResult.Success)
            {
                return new EncryptionResult<T>
                {
                    Success = false,
                    Error = decryptResult.Error
                };
            }
            
            var obj = JsonSerializer.Deserialize<T>(decryptResult.Value!);
            
            return new EncryptionResult<T>
            {
                Success = true,
                Value = obj,
                LayerName = layerName
            };
        }
        catch (Exception ex)
        {
            return new EncryptionResult<T>
            {
                Success = false,
                Error = ex.Message
            };
        }
    }

    /// <summary>
    /// تشفير دفعة من القيم
    /// </summary>
    public BatchEncryptionResult EncryptBatch(Dictionary<string, string> values, string layerName)
    {
        var results = new Dictionary<string, string>();
        var errors = new List<string>();
        
        foreach (var kvp in values)
        {
            var result = Encrypt(kvp.Value, layerName);
            
            if (result.Success)
            {
                results[kvp.Key] = result.Value!;
            }
            else
            {
                errors.Add($"{kvp.Key}: {result.Error}");
            }
        }
        
        return new BatchEncryptionResult
        {
            Success = errors.Count == 0,
            Results = results,
            Errors = errors,
            ProcessedCount = values.Count,
            SuccessCount = results.Count
        };
    }

    #endregion

    #region Session Management

    /// <summary>
    /// إنشاء جلسة تشفير جديدة
    /// </summary>
    public async Task<SessionResult> CreateSessionAsync(string sessionId, string? instanceKey = null)
    {
        await _lock.WaitAsync();
        try
        {
            if (_sessionCache.ContainsKey(sessionId))
            {
                return new SessionResult
                {
                    Success = false,
                    Error = "Session already exists"
                };
            }
            
            _sessionCache[sessionId] = DateTime.UtcNow;
            
            return new SessionResult
            {
                Success = true,
                SessionId = sessionId,
                InstanceKey = _manager.InstanceKey
            };
        }
        finally
        {
            _lock.Release();
        }
    }

    /// <summary>
    /// إنهاء جلسة
    /// </summary>
    public async Task<bool> EndSessionAsync(string sessionId)
    {
        await _lock.WaitAsync();
        try
        {
            return _sessionCache.Remove(sessionId);
        }
        finally
        {
            _lock.Release();
        }
    }

    #endregion

    #region Statistics

    /// <summary>
    /// الحصول على إحصائيات الأداء
    /// </summary>
    public PerformanceStats GetPerformanceStats()
    {
        var stats = _manager.GetPerformanceStatistics();
        
        return new PerformanceStats
        {
            TotalOperations = stats.TotalOperations,
            AverageEncryptionTime = TimeSpan.FromMilliseconds(stats.AverageEncryptionTime),
            AverageDecryptionTime = TimeSpan.FromMilliseconds(stats.AverageDecryptionTime),
            LayersCreated = _manager.Layers.Count,
            ActiveSessions = _sessionCache.Count
        };
    }

    #endregion

    public void Dispose()
    {
        _manager?.Dispose();
        _lock?.Dispose();
    }
}

#region DTOs

/// <summary>
/// نتيجة عملية تشفير/فك تشفير
/// </summary>
public sealed class EncryptionResult
{
    public bool Success { get; init; }
    public string? Value { get; init; }
    public string? LayerName { get; init; }
    public string? Error { get; init; }
}

/// <summary>
/// نتيجة عملية تشفير/فك تشفير لكائن
/// </summary>
public sealed class EncryptionResult<T> where T : class
{
    public bool Success { get; init; }
    public T? Value { get; init; }
    public string? LayerName { get; init; }
    public string? Error { get; init; }
}

/// <summary>
/// نتيجة تشفير دفعة
/// </summary>
public sealed class BatchEncryptionResult
{
    public bool Success { get; init; }
    public Dictionary<string, string> Results { get; init; } = new();
    public List<string> Errors { get; init; } = new();
    public int ProcessedCount { get; init; }
    public int SuccessCount { get; init; }
}

/// <summary>
/// نتيجة إنشاء جلسة
/// </summary>
public sealed class SessionResult
{
    public bool Success { get; init; }
    public string? SessionId { get; init; }
    public string? InstanceKey { get; init; }
    public string? Error { get; init; }
}

/// <summary>
/// إحصائيات الأداء
/// </summary>
public sealed class PerformanceStats
{
    public long TotalOperations { get; init; }
    public TimeSpan AverageEncryptionTime { get; init; }
    public TimeSpan AverageDecryptionTime { get; init; }
    public int LayersCreated { get; init; }
    public int ActiveSessions { get; init; }
}

#endregion
