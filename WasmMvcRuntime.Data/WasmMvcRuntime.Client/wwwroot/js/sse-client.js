// SSE Client - JavaScript Module for EventSource
// Path: wwwroot/js/sse-client.js

let eventSource = null;
let dotNetHelper = null;

/**
 * إنشاء اتصال EventSource
 * @param {string} url - SSE endpoint URL
 * @param {object} dotNetRef - DotNetObjectReference للـ callbacks
 */
export function connectEventSource(url, dotNetRef) {
    console.log('🔌 Connecting to SSE:', url);
    
    dotNetHelper = dotNetRef;
    
    // إنشاء EventSource
    eventSource = new EventSource(url);
    
    // حدث: open
    eventSource.onopen = () => {
        console.log('✅ SSE Connection opened');
    };
    
    // حدث: message (default)
    eventSource.onmessage = (event) => {
        console.log('📩 SSE Message:', event.data);
        
        if (dotNetHelper) {
            dotNetHelper.invokeMethodAsync('OnSseMessage', 'message', event.data);
        }
    };
    
    // حدث: error
    eventSource.onerror = (error) => {
        console.error('❌ SSE Error:', error);
        
        if (dotNetHelper) {
            dotNetHelper.invokeMethodAsync('OnSseError', error.toString());
        }
        
        // إغلاق الاتصال عند حدوث خطأ
        if (eventSource.readyState === EventSource.CLOSED) {
            console.log('SSE Connection closed');
        }
    };
    
    // حدث: connected
    eventSource.addEventListener('connected', (event) => {
        console.log('🎉 SSE Connected event:', event.data);
        
        if (dotNetHelper) {
            dotNetHelper.invokeMethodAsync('OnSseMessage', 'connected', event.data);
        }
    });
    
    // حدث: heartbeat
    eventSource.addEventListener('heartbeat', (event) => {
        console.log('💓 SSE Heartbeat:', event.data);
        
        if (dotNetHelper) {
            dotNetHelper.invokeMethodAsync('OnSseMessage', 'heartbeat', event.data);
        }
    });
    
    // حدث: data-update
    eventSource.addEventListener('data-update', (event) => {
        console.log('🔄 SSE Data Update:', event.data);
        
        if (dotNetHelper) {
            dotNetHelper.invokeMethodAsync('OnSseMessage', 'data-update', event.data);
        }
    });
    
    // حدث: notification
    eventSource.addEventListener('notification', (event) => {
        console.log('🔔 SSE Notification:', event.data);
        
        if (dotNetHelper) {
            dotNetHelper.invokeMethodAsync('OnSseMessage', 'notification', event.data);
        }
    });
    
    // حدث: error (custom event)
    eventSource.addEventListener('error', (event) => {
        console.error('⚠️ SSE Error event:', event.data);
        
        if (dotNetHelper) {
            dotNetHelper.invokeMethodAsync('OnSseMessage', 'error', event.data);
        }
    });
}

/**
 * قطع اتصال EventSource
 */
export function disconnectEventSource() {
    if (eventSource) {
        console.log('🔌 Disconnecting from SSE');
        eventSource.close();
        eventSource = null;
        dotNetHelper = null;
    }
}

/**
 * التحقق من حالة الاتصال
 * @returns {number} - readyState (0=CONNECTING, 1=OPEN, 2=CLOSED)
 */
export function getConnectionState() {
    return eventSource ? eventSource.readyState : 2; // 2 = CLOSED
}
