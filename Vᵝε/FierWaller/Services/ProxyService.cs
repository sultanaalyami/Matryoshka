using System.Collections.Concurrent;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using FierWaller.Models;

namespace FierWaller.Services;

/// <summary>
/// وضع المراقبة
/// </summary>
public enum MonitorMode
{
    /// <summary>
    /// وضع سلبي - مراقبة فقط دون التأثير على الاتصال
    /// </summary>
    Passive,
    
    /// <summary>
    /// وضع نشط - Proxy حقيقي (يتطلب تكوين يدوي)
    /// </summary>
    Active
}

/// <summary>
/// خدمة Proxy/Monitor لمراقبة حركة HTTP/HTTPS
/// تدعم وضعين: سلبي (Passive) ونشط (Active)
/// محسّنة للأداء العالي
/// </summary>
public partial class ProxyService : IDisposable
{
    private TcpListener? _tcpListener;
    private CancellationTokenSource? _cts;
    private readonly ConcurrentDictionary<Guid, HttpRequestLog> _requestLogs = new();
    private MonitorSettings _settings;
    private volatile bool _isRunning;
    private Task? _listenerTask;
    private readonly HttpClient _httpClient;
    private SystemProxyManager? _systemProxyManager;
    private volatile bool _systemProxySet;
    private MonitorMode _currentMode = MonitorMode.Passive;
    
    // تحسين: استخدام ConcurrentDictionary بدلاً من HashSet للـ Thread Safety
    private readonly ConcurrentDictionary<string, byte> _seenConnections = new();
    
    // تحسين: DNS Cache لتقليل عمليات الشبكة المتكررة
    private readonly ConcurrentDictionary<string, (string? HostName, DateTime CachedAt)> _dnsCache = new();
    private static readonly TimeSpan DnsCacheExpiry = TimeSpan.FromMinutes(5);
    
    // تحسين: Object Pool للـ StringBuilder
    private static readonly System.Buffers.ArrayPool<char> CharPool = System.Buffers.ArrayPool<char>.Shared;

    public event Action<HttpRequestLog>? OnRequestCaptured;
    public event Action<string>? OnLogMessage;

    public bool IsRunning => _isRunning;
    public bool SystemProxyEnabled => _systemProxySet;
    public MonitorMode CurrentMode => _currentMode;
    
    // تحسين: إعادة المجموعة مباشرة بدلاً من ToList()
    public IReadOnlyCollection<HttpRequestLog> RequestLogs => _requestLogs.Values;
    
    // تحسين: Property للحصول على العدد بدون إنشاء قائمة
    public int LogsCount => _requestLogs.Count;

    public ProxyService()
    {
        _settings = new MonitorSettings();
        
        // تحسين: إعدادات HttpClient محسّنة
        var handler = new SocketsHttpHandler
        {
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            PooledConnectionIdleTimeout = TimeSpan.FromMinutes(1),
            MaxConnectionsPerServer = 100,
            EnableMultipleHttp2Connections = true,
            ConnectTimeout = TimeSpan.FromSeconds(10),
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                RemoteCertificateValidationCallback = (_, _, _, _) => true
            }
        };
        
        _httpClient = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(30),
            DefaultRequestVersion = HttpVersion.Version20,
            DefaultVersionPolicy = HttpVersionPolicy.RequestVersionOrLower
        };

        // إنشاء مدير Proxy النظام (Windows فقط)
        if (RuntimeInformation.IsOSPlatform(OSPlatform.Windows))
        {
            _systemProxyManager = new SystemProxyManager();
        }
    }

    /// <summary>
    /// بدء تشغيل المراقبة
    /// </summary>
    public void Start(MonitorSettings? settings = null, MonitorMode mode = MonitorMode.Passive, bool setSystemProxy = false)
    {
        if (_isRunning) return;

        if (settings != null)
        {
            _settings = settings;
        }

        _currentMode = mode;
        _cts = new CancellationTokenSource();
        _isRunning = true;

        if (mode == MonitorMode.Passive)
        {
            _listenerTask = Task.Run(() => PassiveMonitorAsync(_cts.Token));
            OnLogMessage?.Invoke("🔍 بدأت المراقبة السلبية (لا تؤثر على اتصال الإنترنت)");
        }
        else
        {
            StartActiveProxy(setSystemProxy);
        }
    }

    /// <summary>
    /// المراقبة السلبية - محسّنة للأداء
    /// </summary>
    private async Task PassiveMonitorAsync(CancellationToken cancellationToken)
    {
        OnLogMessage?.Invoke("📡 جاري مراقبة اتصالات الشبكة...");

        // تحسين: استخدام Timer بدلاً من Task.Delay المتكرر
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(300));
        
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await CaptureNetworkConnectionsAsync(cancellationToken);
                await timer.WaitForNextTickAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception ex)
            {
                OnLogMessage?.Invoke($"⚠️ خطأ: {ex.Message}");
                await Task.Delay(1000, cancellationToken);
            }
        }
    }

    /// <summary>
    /// التقاط اتصالات الشبكة - محسّنة
    /// </summary>
    private async Task CaptureNetworkConnectionsAsync(CancellationToken cancellationToken)
    {
        var connections = GetActiveTcpConnections();

        // تحسين: معالجة متوازية للاتصالات
        var tasks = new List<Task>();
        
        foreach (var conn in connections)
        {
            if (conn.RemotePort is not (80 or 443 or 8080 or 8443)) continue;

            var key = $"{conn.RemoteAddress}:{conn.RemotePort}:{conn.LocalPort}";
            
            // تحسين: TryAdd أسرع من Contains + Add
            if (!_seenConnections.TryAdd(key, 0)) continue;

            // تنظيف الاتصالات القديمة بشكل دفعي
            if (_seenConnections.Count > 10000)
            {
                _seenConnections.Clear();
            }

            tasks.Add(ProcessConnectionAsync(conn, cancellationToken));
        }
        
        if (tasks.Count > 0)
        {
            await Task.WhenAll(tasks);
        }
    }
    
    /// <summary>
    /// معالجة اتصال واحد - منفصلة للمعالجة المتوازية
    /// </summary>
    private async Task ProcessConnectionAsync(ConnectionInfo conn, CancellationToken cancellationToken)
    {
        var log = new HttpRequestLog
        {
            Timestamp = DateTime.UtcNow, // تحسين: UTC أسرع
            Method = conn.State == "Established" ? "CONNECT" : "TCP",
            IsHttps = conn.RemotePort is 443 or 8443,
            StatusCode = conn.State is "Established" or "TimeWait" or "CloseWait" ? 200 : 0,
            StatusDescription = conn.State,
            Protocol = "TCP"
        };

        // تحسين: DNS lookup مع cache
        var hostName = await TryResolveHostCachedAsync(conn.RemoteAddress);
        log.Host = hostName ?? conn.RemoteAddress;
        log.Url = log.IsHttps ? $"https://{log.Host}" : $"http://{log.Host}";

        // التحقق من الفلتر
        if (_settings.AllowedDomains.Count > 0)
        {
            var matches = false;
            foreach (var domain in _settings.AllowedDomains)
            {
                if (log.Host.Contains(domain, StringComparison.OrdinalIgnoreCase))
                {
                    matches = true;
                    break;
                }
            }
            if (!matches) return;
        }

        AddLog(log);
    }

    /// <summary>
    /// الحصول على اتصالات TCP النشطة - محسّنة
    /// </summary>
    private static List<ConnectionInfo> GetActiveTcpConnections()
    {
        try
        {
            var properties = IPGlobalProperties.GetIPGlobalProperties();
            var tcpConnections = properties.GetActiveTcpConnections();
            
            // تحسين: تخصيص السعة مسبقاً
            var connections = new List<ConnectionInfo>(tcpConnections.Length);

            foreach (var conn in tcpConnections)
            {
                var remoteAddress = conn.RemoteEndPoint.Address;
                
                // تحسين: تجنب ToString() المتكرر
                if (remoteAddress.Equals(IPAddress.Loopback) || 
                    remoteAddress.Equals(IPAddress.IPv6Loopback))
                    continue;

                connections.Add(new ConnectionInfo
                {
                    Protocol = "TCP",
                    LocalAddress = conn.LocalEndPoint.Address.ToString(),
                    LocalPort = conn.LocalEndPoint.Port,
                    RemoteAddress = remoteAddress.ToString(),
                    RemotePort = conn.RemoteEndPoint.Port,
                    State = conn.State.ToString()
                });
            }
            
            return connections;
        }
        catch
        {
            return [];
        }
    }

    /// <summary>
    /// حل اسم المضيف مع التخزين المؤقت
    /// </summary>
    private async Task<string?> TryResolveHostCachedAsync(string ipAddress)
    {
        // التحقق من الكاش
        if (_dnsCache.TryGetValue(ipAddress, out var cached))
        {
            if (DateTime.UtcNow - cached.CachedAt < DnsCacheExpiry)
            {
                return cached.HostName;
            }
            // الكاش منتهي الصلاحية
            _dnsCache.TryRemove(ipAddress, out _);
        }

        try
        {
            var entry = await Dns.GetHostEntryAsync(ipAddress);
            var hostName = entry.HostName;
            _dnsCache.TryAdd(ipAddress, (hostName, DateTime.UtcNow));
            return hostName;
        }
        catch
        {
            // تخزين null لتجنب المحاولات المتكررة
            _dnsCache.TryAdd(ipAddress, (null, DateTime.UtcNow));
            return null;
        }
    }

    /// <summary>
    /// بدء الوضع النشط (Proxy)
    /// </summary>
    private void StartActiveProxy(bool setSystemProxy)
    {
        try
        {
            _tcpListener = new TcpListener(IPAddress.Loopback, _settings.ProxyPort);
            _tcpListener.Start();

            _listenerTask = Task.Run(() => ListenForConnections(_cts!.Token));

            OnLogMessage?.Invoke($"🚀 Proxy بدأ على المنفذ {_settings.ProxyPort}");
            OnLogMessage?.Invoke("⚠️ الوضع النشط: يجب تكوين Proxy يدوياً في المتصفح أو التطبيق");

            if (setSystemProxy)
            {
                SetSystemProxyEnabled(true);
            }
        }
        catch (SocketException ex) when (ex.SocketErrorCode == SocketError.AddressAlreadyInUse)
        {
            _isRunning = false;
            throw new InvalidOperationException($"المنفذ {_settings.ProxyPort} مستخدم بالفعل.");
        }
    }

    /// <summary>
    /// تمكين/تعطيل Proxy النظام
    /// </summary>
    public bool SetSystemProxyEnabled(bool enabled)
    {
        if (_systemProxyManager == null)
        {
            OnLogMessage?.Invoke("⚠️ تعيين Proxy النظام متاح فقط على Windows");
            return false;
        }

        if (_currentMode != MonitorMode.Active)
        {
            OnLogMessage?.Invoke("⚠️ تعيين Proxy النظام متاح فقط في الوضع النشط");
            return false;
        }

        if (enabled)
        {
            var success = _systemProxyManager.SetSystemProxy("127.0.0.1", _settings.ProxyPort);
            if (success)
            {
                _systemProxySet = true;
                OnLogMessage?.Invoke($"✅ تم تعيين Proxy النظام على 127.0.0.1:{_settings.ProxyPort}");
            }
            return success;
        }
        else
        {
            var success = _systemProxyManager.RestoreOriginalSettings();
            if (success)
            {
                _systemProxySet = false;
                OnLogMessage?.Invoke("✅ تم إعادة إعدادات Proxy الأصلية");
            }
            return success;
        }
    }

    /// <summary>
    /// الحصول على إعدادات Proxy النظام الحالية
    /// </summary>
    public (bool enabled, string? server, string? bypass) GetSystemProxySettings()
    {
        return _systemProxyManager?.GetCurrentSettings() ?? (false, null, null);
    }

    /// <summary>
    /// إيقاف المراقبة
    /// </summary>
    public void Stop()
    {
        if (!_isRunning) return;

        try
        {
            if (_systemProxySet)
            {
                SetSystemProxyEnabled(false);
            }

            _cts?.Cancel();
            _tcpListener?.Stop();
            _isRunning = false;
            _seenConnections.Clear();
            _dnsCache.Clear();

            OnLogMessage?.Invoke("🛑 تم إيقاف المراقبة");
        }
        catch (Exception ex)
        {
            OnLogMessage?.Invoke($"❌ خطأ في الإيقاف: {ex.Message}");
        }
    }

    /// <summary>
    /// تحديث إعدادات المراقبة
    /// </summary>
    public void UpdateSettings(MonitorSettings settings)
    {
        var portChanged = _settings.ProxyPort != settings.ProxyPort;
        _settings = settings;

        if (portChanged && _systemProxySet && _systemProxyManager != null)
        {
            _systemProxyManager.SetSystemProxy("127.0.0.1", _settings.ProxyPort);
        }
    }

    /// <summary>
    /// مسح السجلات
    /// </summary>
    public void ClearLogs()
    {
        _requestLogs.Clear();
        _seenConnections.Clear();
        OnLogMessage?.Invoke("🗑️ تم مسح جميع السجلات");
    }

    /// <summary>
    /// الحصول على الإحصائيات - محسّنة (حلقة واحدة)
    /// </summary>
    public TrafficStatistics GetStatistics()
    {
        var logs = _requestLogs.Values.ToArray(); // مرة واحدة فقط
        
        var stats = new TrafficStatistics
        {
            TotalRequests = logs.Length,
            RequestsByMethod = new Dictionary<string, int>(),
            RequestsByHost = new Dictionary<string, int>(),
            RequestsByStatusCode = new Dictionary<int, int>()
        };

        if (logs.Length == 0) return stats;

        long totalData = 0;
        double totalDuration = 0;
        int successful = 0, failed = 0;

        // تحسين: حلقة واحدة بدلاً من عدة LINQ
        foreach (var log in logs)
        {
            totalData += log.RequestSize + log.ResponseSize;
            totalDuration += log.Duration;
            
            if (log.StatusCode >= 200 && log.StatusCode < 400) 
                successful++;
            else if (log.StatusCode >= 400) 
                failed++;

            // تجميع في حلقة واحدة
            if (!stats.RequestsByMethod.TryAdd(log.Method, 1))
                stats.RequestsByMethod[log.Method]++;
                
            if (!stats.RequestsByHost.TryAdd(log.Host, 1))
                stats.RequestsByHost[log.Host]++;
                
            if (log.StatusCode > 0)
            {
                if (!stats.RequestsByStatusCode.TryAdd(log.StatusCode, 1))
                    stats.RequestsByStatusCode[log.StatusCode]++;
            }
        }

        stats.SuccessfulRequests = successful;
        stats.FailedRequests = failed;
        stats.TotalDataTransferred = totalData;
        stats.AverageResponseTime = totalDuration / logs.Length;

        return stats;
    }

    /// <summary>
    /// تصدير السجلات إلى CSV - محسّن
    /// </summary>
    public string ExportToCsv()
    {
        var logs = _requestLogs.Values.OrderBy(l => l.Timestamp).ToArray();
        
        // تحسين: تخصيص السعة مسبقاً
        var sb = new StringBuilder(logs.Length * 200);
        sb.AppendLine("Timestamp,Method,URL,Host,StatusCode,Duration,RequestSize,ResponseSize,ContentType");

        foreach (var log in logs)
        {
            sb.Append('"').Append(log.Timestamp.ToString("yyyy-MM-dd HH:mm:ss")).Append("\",");
            sb.Append('"').Append(log.Method).Append("\",");
            sb.Append('"').Append(log.Url).Append("\",");
            sb.Append('"').Append(log.Host).Append("\",");
            sb.Append(log.StatusCode).Append(',');
            sb.Append(log.Duration.ToString("F2")).Append(',');
            sb.Append(log.RequestSize).Append(',');
            sb.Append(log.ResponseSize).Append(',');
            sb.Append('"').Append(log.ContentType).AppendLine("\"");
        }

        return sb.ToString();
    }

    /// <summary>
    /// تصدير السجلات إلى JSON - محسّن
    /// </summary>
    public string ExportToJson()
    {
        return System.Text.Json.JsonSerializer.Serialize(
            _requestLogs.Values.OrderBy(l => l.Timestamp), 
            ProxyJsonContext.Default.IEnumerableHttpRequestLog);
    }

    #region Active Proxy Methods

    private async Task ListenForConnections(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested && _tcpListener != null)
        {
            try
            {
                var client = await _tcpListener.AcceptTcpClientAsync(cancellationToken);
                _ = HandleClientAsync(client, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (SocketException)
            {
                break;
            }
            catch (Exception ex)
            {
                OnLogMessage?.Invoke($"⚠️ خطأ في قبول الاتصال: {ex.Message}");
            }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken cancellationToken)
    {
        var startTime = DateTime.UtcNow;
        var requestLog = new HttpRequestLog { Timestamp = startTime };

        try
        {
            using var stream = client.GetStream();
            stream.ReadTimeout = 30000;
            stream.WriteTimeout = 30000;

            using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
            using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

            var requestLine = await reader.ReadLineAsync(cancellationToken);
            if (string.IsNullOrEmpty(requestLine)) return;

            var parts = requestLine.Split(' ');
            if (parts.Length < 3) return;

            requestLog.Method = parts[0];
            var targetUri = parts[1];
            requestLog.Protocol = parts[2];

            if (requestLog.Method == "CONNECT")
            {
                await HandleConnectRequest(requestLog, targetUri, reader, writer, stream, cancellationToken);
            }
            else
            {
                await HandleHttpRequest(requestLog, targetUri, reader, writer, cancellationToken);
            }

            requestLog.Duration = (DateTime.UtcNow - startTime).TotalMilliseconds;

            var shouldCapture = _settings.AllowedDomains.Count == 0 ||
                               _settings.AllowedDomains.Any(d => 
                                   requestLog.Host.Contains(d, StringComparison.OrdinalIgnoreCase) ||
                                   requestLog.Url.Contains(d, StringComparison.OrdinalIgnoreCase));

            if (shouldCapture)
            {
                AddLog(requestLog);
            }
        }
        catch (Exception ex)
        {
            if (!string.IsNullOrEmpty(requestLog.Host))
            {
                requestLog.StatusCode = 500;
                requestLog.StatusDescription = ex.Message;
                requestLog.Duration = (DateTime.UtcNow - startTime).TotalMilliseconds;
                AddLog(requestLog);
            }
        }
        finally
        {
            try { client.Close(); } catch { }
        }
    }

    private async Task HandleConnectRequest(HttpRequestLog log, string targetUri, StreamReader reader, 
        StreamWriter writer, NetworkStream stream, CancellationToken cancellationToken)
    {
        var hostPort = targetUri.Split(':');
        log.Host = hostPort[0];
        var port = hostPort.Length > 1 && int.TryParse(hostPort[1], out var p) ? p : 443;
        log.Url = $"https://{log.Host}:{port}";
        log.IsHttps = true;

        await ReadHeadersAsync(reader, log, cancellationToken);
        await writer.WriteAsync("HTTP/1.1 200 Connection Established\r\n\r\n");

        log.StatusCode = 200;
        log.StatusDescription = "Connection Established";

        try
        {
            using var targetClient = new TcpClient();
            await targetClient.ConnectAsync(log.Host, port, cancellationToken);
            using var targetStream = targetClient.GetStream();

            var clientToServer = RelayDataAsync(stream, targetStream, cancellationToken);
            var serverToClient = RelayDataAsync(targetStream, stream, cancellationToken);

            await Task.WhenAny(clientToServer, serverToClient);
        }
        catch (Exception ex)
        {
            log.StatusDescription = $"Tunnel Error: {ex.Message}";
        }
    }

    private async Task HandleHttpRequest(HttpRequestLog log, string targetUri, StreamReader reader, 
        StreamWriter writer, CancellationToken cancellationToken)
    {
        if (Uri.TryCreate(targetUri, UriKind.Absolute, out var uri))
        {
            log.Host = uri.Host;
            log.Url = targetUri;
            log.IsHttps = uri.Scheme == "https";
        }
        else
        {
            log.Url = targetUri;
        }

        await ReadHeadersAsync(reader, log, cancellationToken);

        if (log.RequestSize > 0 && _settings.CaptureRequestBody)
        {
            var bodyBuffer = new char[Math.Min(log.RequestSize, _settings.MaxBodySize)];
            var read = await reader.ReadAsync(bodyBuffer, cancellationToken);
            log.RequestBody = new string(bodyBuffer, 0, read);
        }

        await ForwardRequestAsync(log, writer, cancellationToken);
    }

    // تحسين: استخدام buffer أكبر
    private static async Task RelayDataAsync(NetworkStream source, NetworkStream destination, CancellationToken cancellationToken)
    {
        var buffer = new byte[16384]; // 16KB بدلاً من 8KB
        try
        {
            int bytesRead;
            while ((bytesRead = await source.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await destination.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
            }
        }
        catch { }
    }

    private static async Task ReadHeadersAsync(StreamReader reader, HttpRequestLog log, CancellationToken cancellationToken)
    {
        string? line;
        var contentLength = 0;

        while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync(cancellationToken)))
        {
            var colonIndex = line.IndexOf(':');
            if (colonIndex > 0)
            {
                var key = line[..colonIndex].Trim();
                var value = line[(colonIndex + 1)..].Trim();
                log.RequestHeaders[key] = value;

                if (key.Equals("Host", StringComparison.OrdinalIgnoreCase))
                    log.Host = value;
                else if (key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                    int.TryParse(value, out contentLength);
                else if (key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase))
                    log.ContentType = value;
            }
        }

        log.RequestSize = contentLength;
    }

    private async Task ForwardRequestAsync(HttpRequestLog log, StreamWriter writer, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(new HttpMethod(log.Method), log.Url);

            foreach (var header in log.RequestHeaders)
            {
                if (!header.Key.StartsWith("Proxy-", StringComparison.OrdinalIgnoreCase) &&
                    !header.Key.Equals("Host", StringComparison.OrdinalIgnoreCase) &&
                    !header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase))
                {
                    request.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }
            }

            if (!string.IsNullOrEmpty(log.RequestBody))
            {
                request.Content = new StringContent(log.RequestBody, Encoding.UTF8, 
                    log.ContentType ?? "application/octet-stream");
            }

            var response = await _httpClient.SendAsync(request, cancellationToken);
            
            log.StatusCode = (int)response.StatusCode;
            log.StatusDescription = response.ReasonPhrase ?? "";

            foreach (var header in response.Headers)
            {
                log.ResponseHeaders[header.Key] = string.Join(", ", header.Value);
            }
            foreach (var header in response.Content.Headers)
            {
                log.ResponseHeaders[header.Key] = string.Join(", ", header.Value);
            }

            var responseBody = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            log.ResponseSize = responseBody.Length;
            
            if (_settings.CaptureResponseBody && responseBody.Length <= _settings.MaxBodySize)
            {
                log.ResponseBody = Encoding.UTF8.GetString(responseBody);
            }

            await writer.WriteAsync($"HTTP/1.1 {(int)response.StatusCode} {response.ReasonPhrase}\r\n");
            foreach (var header in response.Headers)
            {
                if (!header.Key.Equals("Transfer-Encoding", StringComparison.OrdinalIgnoreCase))
                {
                    await writer.WriteAsync($"{header.Key}: {string.Join(", ", header.Value)}\r\n");
                }
            }
            await writer.WriteAsync($"Content-Length: {responseBody.Length}\r\n");
            await writer.WriteAsync("\r\n");
            await writer.FlushAsync(cancellationToken);
            await writer.BaseStream.WriteAsync(responseBody, cancellationToken);
        }
        catch (Exception ex)
        {
            log.StatusCode = 502;
            log.StatusDescription = "Bad Gateway: " + ex.Message;

            var errorBody = $"Proxy Error: {ex.Message}";
            await writer.WriteAsync($"HTTP/1.1 502 Bad Gateway\r\n");
            await writer.WriteAsync("Content-Type: text/plain; charset=utf-8\r\n");
            await writer.WriteAsync($"Content-Length: {Encoding.UTF8.GetByteCount(errorBody)}\r\n");
            await writer.WriteAsync("\r\n");
            await writer.WriteAsync(errorBody);
        }
    }

    #endregion

    /// <summary>
    /// إضافة سجل - محسّنة مع حذف دفعي
    /// </summary>
    private void AddLog(HttpRequestLog log)
    {
        // تحسين: حذف دفعي 10% بدلاً من واحد تلو الآخر
        if (_requestLogs.Count >= _settings.MaxLogsCount)
        {
            var toRemoveCount = _settings.MaxLogsCount / 10;
            var toRemove = _requestLogs
                .OrderBy(kvp => kvp.Value.Timestamp)
                .Take(toRemoveCount)
                .Select(kvp => kvp.Key)
                .ToArray();
                
            foreach (var id in toRemove)
            {
                _requestLogs.TryRemove(id, out _);
            }
        }

        _requestLogs[log.Id] = log;
        OnRequestCaptured?.Invoke(log);
    }

    public void Dispose()
    {
        Stop();
        _httpClient.Dispose();
        _cts?.Dispose();
        _systemProxyManager?.Dispose();
        GC.SuppressFinalize(this);
    }
}

/// <summary>
/// معلومات اتصال الشبكة
/// </summary>
public sealed class ConnectionInfo
{
    public string Protocol { get; set; } = "";
    public string LocalAddress { get; set; } = "";
    public int LocalPort { get; set; }
    public string RemoteAddress { get; set; } = "";
    public int RemotePort { get; set; }
    public string State { get; set; } = "";
}

/// <summary>
/// JSON Source Generator للأداء - يتجنب Reflection
/// </summary>
[System.Text.Json.Serialization.JsonSerializable(typeof(IEnumerable<HttpRequestLog>))]
[System.Text.Json.Serialization.JsonSerializable(typeof(HttpRequestLog))]
[System.Text.Json.Serialization.JsonSerializable(typeof(TrafficStatistics))]
internal partial class ProxyJsonContext : System.Text.Json.Serialization.JsonSerializerContext
{
}
