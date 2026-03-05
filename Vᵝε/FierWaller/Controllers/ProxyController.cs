using FierWaller.Models;
using FierWaller.Services;
using Microsoft.AspNetCore.Mvc;

namespace FierWaller.Controllers;

/// <summary>
/// API Controller للتحكم في Proxy والحصول على البيانات
/// </summary>
[Route("api/[controller]")]
[ApiController]
public class ProxyController : ControllerBase
{
    private readonly ProxyService _proxyService;
    private readonly IHostApplicationLifetime _appLifetime;

    public ProxyController(ProxyService proxyService, IHostApplicationLifetime appLifetime)
    {
        _proxyService = proxyService;
        _appLifetime = appLifetime;
    }

    /// <summary>
    /// الحصول على حالة Proxy
    /// </summary>
    [HttpGet("status")]
    public IActionResult GetStatus()
    {
        var systemProxy = _proxyService.GetSystemProxySettings();
        return Ok(new
        {
            isRunning = _proxyService.IsRunning,
            logsCount = _proxyService.RequestLogs.Count,
            systemProxyEnabled = _proxyService.SystemProxyEnabled,
            systemProxyServer = systemProxy.server,
            mode = _proxyService.CurrentMode.ToString().ToLower()
        });
    }

    /// <summary>
    /// الحصول على معلومات صلاحيات المسؤول
    /// </summary>
    [HttpGet("admin-info")]
    public IActionResult GetAdminInfo()
    {
        var info = AdminPrivilegeManager.GetAdminInfo();
        return Ok(info);
    }

    /// <summary>
    /// إعادة تشغيل التطبيق كمسؤول
    /// </summary>
    [HttpPost("restart-as-admin")]
    public IActionResult RestartAsAdmin()
    {
        var result = AdminPrivilegeManager.RestartAsAdmin(_appLifetime);
        
        if (result.Success)
        {
            return Ok(new { 
                success = true, 
                message = result.Message,
                willRestart = result.ProcessStarted
            });
        }
        
        return BadRequest(new { success = false, message = result.Message });
    }

    /// <summary>
    /// بدء تشغيل المراقبة
    /// </summary>
    [HttpPost("start")]
    public IActionResult Start([FromBody] StartProxyRequest? request = null)
    {
        try
        {
            var mode = request?.Mode?.ToLower() == "active" ? MonitorMode.Active : MonitorMode.Passive;
            var setSystemProxy = request?.SetSystemProxy ?? false;

            _proxyService.Start(request?.Settings, mode, setSystemProxy);
            
            return Ok(new { 
                success = true, 
                message = mode == MonitorMode.Passive 
                    ? "تم بدء المراقبة السلبية (لا تؤثر على الاتصال)" 
                    : "تم بدء Proxy النشط",
                mode = mode.ToString().ToLower(),
                systemProxySet = _proxyService.SystemProxyEnabled
            });
        }
        catch (Exception ex)
        {
            return BadRequest(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// إيقاف المراقبة
    /// </summary>
    [HttpPost("stop")]
    public IActionResult Stop()
    {
        _proxyService.Stop();
        return Ok(new { success = true, message = "تم إيقاف المراقبة" });
    }

    /// <summary>
    /// تمكين/تعطيل Proxy النظام (للوضع النشط فقط)
    /// </summary>
    [HttpPost("system-proxy")]
    public IActionResult SetSystemProxy([FromBody] SetSystemProxyRequest request)
    {
        if (_proxyService.CurrentMode != MonitorMode.Active)
        {
            return BadRequest(new { 
                success = false, 
                message = "تعيين Proxy النظام متاح فقط في الوضع النشط" 
            });
        }

        var success = _proxyService.SetSystemProxyEnabled(request.Enabled);
        return Ok(new { 
            success, 
            message = success 
                ? (request.Enabled ? "تم تعيين Proxy النظام" : "تم إعادة إعدادات Proxy") 
                : "فشل تعديل إعدادات Proxy النظام"
        });
    }

    /// <summary>
    /// الحصول على إعدادات Proxy النظام
    /// </summary>
    [HttpGet("system-proxy")]
    public IActionResult GetSystemProxy()
    {
        var (enabled, server, bypass) = _proxyService.GetSystemProxySettings();
        return Ok(new { 
            enabled, 
            server, 
            bypass, 
            managedByApp = _proxyService.SystemProxyEnabled,
            currentMode = _proxyService.CurrentMode.ToString().ToLower()
        });
    }

    /// <summary>
    /// الحصول على جميع السجلات
    /// </summary>
    [HttpGet("logs")]
    public IActionResult GetLogs([FromQuery] int? skip = null, [FromQuery] int? take = null, 
        [FromQuery] string? method = null, [FromQuery] string? host = null, [FromQuery] int? statusCode = null)
    {
        var logs = _proxyService.RequestLogs.AsQueryable();

        if (!string.IsNullOrEmpty(method))
        {
            logs = logs.Where(l => l.Method.Equals(method, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrEmpty(host))
        {
            logs = logs.Where(l => l.Host.Contains(host, StringComparison.OrdinalIgnoreCase));
        }

        if (statusCode.HasValue)
        {
            logs = logs.Where(l => l.StatusCode == statusCode.Value);
        }

        var orderedLogs = logs.OrderByDescending(l => l.Timestamp);

        var result = orderedLogs.AsEnumerable();
        if (skip.HasValue)
        {
            result = result.Skip(skip.Value);
        }
        if (take.HasValue)
        {
            result = result.Take(take.Value);
        }

        return Ok(new
        {
            total = logs.Count(),
            data = result.Select(l => new
            {
                l.Id,
                l.Timestamp,
                l.Method,
                l.Url,
                l.Host,
                l.StatusCode,
                l.StatusDescription,
                l.Duration,
                l.RequestSize,
                l.ResponseSize,
                l.ContentType,
                l.IsHttps,
                methodColor = l.GetMethodColor(),
                statusColor = l.GetStatusColor()
            })
        });
    }

    /// <summary>
    /// الحصول على تفاصيل طلب معين
    /// </summary>
    [HttpGet("logs/{id}")]
    public IActionResult GetLogDetails(Guid id)
    {
        var log = _proxyService.RequestLogs.FirstOrDefault(l => l.Id == id);
        if (log == null)
        {
            return NotFound(new { message = "السجل غير موجود" });
        }

        return Ok(log);
    }

    /// <summary>
    /// مسح جميع السجلات
    /// </summary>
    [HttpDelete("logs")]
    public IActionResult ClearLogs()
    {
        _proxyService.ClearLogs();
        return Ok(new { success = true, message = "تم مسح جميع السجلات" });
    }

    /// <summary>
    /// الحصول على الإحصائيات
    /// </summary>
    [HttpGet("statistics")]
    public IActionResult GetStatistics()
    {
        return Ok(_proxyService.GetStatistics());
    }

    /// <summary>
    /// تصدير السجلات إلى CSV
    /// </summary>
    [HttpGet("export/csv")]
    public IActionResult ExportCsv()
    {
        var csv = _proxyService.ExportToCsv();
        return File(System.Text.Encoding.UTF8.GetBytes(csv), "text/csv", $"traffic_logs_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
    }

    /// <summary>
    /// تصدير السجلات إلى JSON
    /// </summary>
    [HttpGet("export/json")]
    public IActionResult ExportJson()
    {
        var json = _proxyService.ExportToJson();
        return File(System.Text.Encoding.UTF8.GetBytes(json), "application/json", $"traffic_logs_{DateTime.Now:yyyyMMdd_HHmmss}.json");
    }

    /// <summary>
    /// تحديث إعدادات المراقبة
    /// </summary>
    [HttpPut("settings")]
    public IActionResult UpdateSettings([FromBody] MonitorSettings settings)
    {
        _proxyService.UpdateSettings(settings);
        return Ok(new { success = true, message = "تم تحديث الإعدادات بنجاح" });
    }

    /// <summary>
    /// Server-Sent Events للتحديثات المباشرة
    /// </summary>
    [HttpGet("stream")]
    public async Task StreamLogs(CancellationToken cancellationToken)
    {
        Response.Headers.Append("Content-Type", "text/event-stream");
        Response.Headers.Append("Cache-Control", "no-cache");
        Response.Headers.Append("Connection", "keep-alive");
        Response.Headers.Append("X-Accel-Buffering", "no");

        var lastLogTime = DateTime.MinValue;
        var sentLogIds = new HashSet<Guid>();

        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                try
                {
                    var newLogs = _proxyService.RequestLogs
                        .Where(l => l.Timestamp > lastLogTime || !sentLogIds.Contains(l.Id))
                        .OrderBy(l => l.Timestamp)
                        .ToList();

                    foreach (var log in newLogs)
                    {
                        if (sentLogIds.Contains(log.Id)) continue;

                        var data = System.Text.Json.JsonSerializer.Serialize(new
                        {
                            log.Id,
                            log.Timestamp,
                            log.Method,
                            log.Url,
                            log.Host,
                            log.StatusCode,
                            log.StatusDescription,
                            log.Duration,
                            log.RequestSize,
                            log.ResponseSize,
                            log.ContentType,
                            log.IsHttps,
                            methodColor = log.GetMethodColor(),
                            statusColor = log.GetStatusColor()
                        });

                        await Response.WriteAsync($"data: {data}\n\n", cancellationToken);
                        await Response.Body.FlushAsync(cancellationToken);

                        sentLogIds.Add(log.Id);
                        if (log.Timestamp > lastLogTime)
                        {
                            lastLogTime = log.Timestamp;
                        }
                    }

                    if (sentLogIds.Count > 1000)
                    {
                        var oldIds = sentLogIds.Take(500).ToList();
                        foreach (var id in oldIds)
                        {
                            sentLogIds.Remove(id);
                        }
                    }

                    var status = System.Text.Json.JsonSerializer.Serialize(new
                    {
                        type = "status",
                        isRunning = _proxyService.IsRunning,
                        logsCount = _proxyService.RequestLogs.Count,
                        systemProxyEnabled = _proxyService.SystemProxyEnabled,
                        mode = _proxyService.CurrentMode.ToString().ToLower()
                    });
                    await Response.WriteAsync($"data: {status}\n\n", cancellationToken);
                    await Response.Body.FlushAsync(cancellationToken);

                    await Task.Delay(1000, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception) { }
    }
}

/// <summary>
/// طلب بدء المراقبة
/// </summary>
public class StartProxyRequest
{
    public MonitorSettings? Settings { get; set; }
    
    /// <summary>
    /// وضع المراقبة: "passive" (سلبي - افتراضي) أو "active" (نشط)
    /// </summary>
    public string Mode { get; set; } = "passive";
    
    /// <summary>
    /// تعيين Proxy النظام (للوضع النشط فقط - غير مستحسنب)
    /// </summary>
    public bool SetSystemProxy { get; set; } = false;
}

/// <summary>
/// طلب تعيين Proxy النظام
/// </summary>
public class SetSystemProxyRequest
{
    public bool Enabled { get; set; }
}
