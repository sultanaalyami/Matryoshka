namespace Gateway.Shared.Constants;

/// <summary>
/// ثوابت Gateway
/// </summary>
public static class GatewayConstants
{
    /// <summary>Endpoints</summary>
    public static class Endpoints
    {
        public const string Proxy = "/api/gateway/proxy";
        public const string SseConnect = "/api/gateway/sse/connect";
        public const string SseSend = "/api/gateway/sse/send";
        public const string Health = "/api/gateway/health";
        public const string Metrics = "/api/gateway/metrics";
    }
    
    /// <summary>Headers</summary>
    public static class Headers
    {
        public const string RequestId = "X-Request-Id";
        public const string UserId = "X-User-Id";
        public const string ClientInfo = "X-Client-Info";
        public const string GatewayVersion = "X-Gateway-Version";
        public const string ProcessingTime = "X-Processing-Time";
        public const string FromCache = "X-From-Cache";
    }
    
    /// <summary>Cache Keys</summary>
    public static class CacheKeys
    {
        public const string Prefix = "gateway:";
        public const string UserPrefix = "gateway:user:";
        public const string ResponsePrefix = "gateway:response:";
    }
    
    /// <summary>SSE Events</summary>
    public static class SseEvents
    {
        public const string Connected = "connected";
        public const string Disconnected = "disconnected";
        public const string Heartbeat = "heartbeat";
        public const string DataUpdate = "data-update";
        public const string Notification = "notification";
        public const string Error = "error";
    }
    
    /// <summary>Timeouts</summary>
    public static class Timeouts
    {
        public const int DefaultRequestTimeoutSeconds = 30;
        public const int SseHeartbeatSeconds = 30;
        public const int BackendTimeoutSeconds = 60;
    }
    
    /// <summary>Rate Limiting</summary>
    public static class RateLimits
    {
        public const int DefaultRequestsPerMinute = 60;
        public const int AuthenticatedRequestsPerMinute = 300;
        public const int BurstSize = 10;
    }
}
