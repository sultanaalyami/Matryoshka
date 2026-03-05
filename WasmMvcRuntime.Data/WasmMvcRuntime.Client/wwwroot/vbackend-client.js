/**
 * VBackend Client - JavaScript Bridge للاتصال من Blazor WASM
 * يدعم: REST, SSE, WebSocket
 */

class VBackendClient {
    constructor(baseUrl = 'http://localhost:3000') {
        this.baseUrl = baseUrl;
        this.sseConnection = null;
        this.wsConnection = null;
        this.wsCallbacks = new Map();
        this.sseListeners = new Map();
        this.reconnectAttempts = 0;
        this.maxReconnectAttempts = 5;
    }

    // ═══════════════════════════════════════════════════════════════
    //  REST API Methods
    // ═══════════════════════════════════════════════════════════════

    /**
     * تشفير قيمة عبر REST
     */
    async encrypt(value, layerName = 'default') {
        try {
            const response = await fetch(`${this.baseUrl}/api/encrypt`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ value, layerName })
            });

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}: ${response.statusText}`);
            }

            return await response.json();
        } catch (error) {
            console.error('[VBackend] Encrypt error:', error);
            return {
                success: false,
                error: error.message
            };
        }
    }

    /**
     * فك تشفير قيمة عبر REST
     */
    async decrypt(encryptedValue, layerName = 'default') {
        try {
            const response = await fetch(`${this.baseUrl}/api/decrypt`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ encryptedValue, layerName })
            });

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}: ${response.statusText}`);
            }

            return await response.json();
        } catch (error) {
            console.error('[VBackend] Decrypt error:', error);
            return {
                success: false,
                error: error.message
            };
        }
    }

    /**
     * تشفير دفعة من القيم
     */
    async encryptBatch(values, layerName = 'default') {
        try {
            const response = await fetch(`${this.baseUrl}/api/encrypt/batch`, {
                method: 'POST',
                headers: { 'Content-Type': 'application/json' },
                body: JSON.stringify({ values, layerName })
            });

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}: ${response.statusText}`);
            }

            return await response.json();
        } catch (error) {
            console.error('[VBackend] Batch encrypt error:', error);
            return {
                success: false,
                error: error.message
            };
        }
    }

    /**
     * الحصول على إحصائيات
     */
    async getStats() {
        try {
            const response = await fetch(`${this.baseUrl}/api/stats`);

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}: ${response.statusText}`);
            }

            return await response.json();
        } catch (error) {
            console.error('[VBackend] Get stats error:', error);
            return {
                success: false,
                error: error.message
            };
        }
    }

    /**
     * فحص صحة الخادم
     */
    async healthCheck() {
        try {
            const response = await fetch(`${this.baseUrl}/api/health`);

            if (!response.ok) {
                throw new Error(`HTTP ${response.status}: ${response.statusText}`);
            }

            return await response.json();
        } catch (error) {
            console.error('[VBackend] Health check error:', error);
            return {
                status: 'unhealthy',
                error: error.message
            };
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  SSE (Server-Sent Events) Methods
    // ═══════════════════════════════════════════════════════════════

    /**
     * الاتصال بـ SSE stream
     */
    connectSSE() {
        if (this.sseConnection) {
            console.warn('[VBackend] SSE already connected');
            return;
        }

        console.log('[VBackend] Connecting to SSE...');

        this.sseConnection = new EventSource(`${this.baseUrl}/api/stream`);

        this.sseConnection.onopen = () => {
            console.log('✅ [VBackend] SSE connected');
            this.reconnectAttempts = 0;
        };

        this.sseConnection.onerror = (error) => {
            console.error('❌ [VBackend] SSE error:', error);
            this.sseConnection.close();
            this.sseConnection = null;

            // محاولة إعادة الاتصال
            if (this.reconnectAttempts < this.maxReconnectAttempts) {
                this.reconnectAttempts++;
                console.log(`[VBackend] Reconnecting SSE (attempt ${this.reconnectAttempts})...`);
                setTimeout(() => this.connectSSE(), 2000 * this.reconnectAttempts);
            }
        };

        this.sseConnection.onmessage = (event) => {
            try {
                const data = JSON.parse(event.data);
                console.log('[VBackend] SSE message:', data);

                // استدعاء المستمعين
                const listeners = this.sseListeners.get('message') || [];
                listeners.forEach(callback => callback(data));
            } catch (error) {
                console.error('[VBackend] SSE message parse error:', error);
            }
        };
    }

    /**
     * الاشتراك في حدث SSE معين
     */
    onSSE(eventType, callback) {
        if (!this.sseConnection) {
            this.connectSSE();
        }

        this.sseConnection.addEventListener(eventType, (event) => {
            try {
                const data = JSON.parse(event.data);
                callback(data);
            } catch (error) {
                console.error(`[VBackend] SSE ${eventType} parse error:`, error);
            }
        });

        // حفظ للمستمعين العامين
        if (!this.sseListeners.has(eventType)) {
            this.sseListeners.set(eventType, []);
        }
        this.sseListeners.get(eventType).push(callback);
    }

    /**
     * قطع اتصال SSE
     */
    disconnectSSE() {
        if (this.sseConnection) {
            this.sseConnection.close();
            this.sseConnection = null;
            this.sseListeners.clear();
            console.log('[VBackend] SSE disconnected');
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  WebSocket (RPC) Methods
    // ═══════════════════════════════════════════════════════════════

    /**
     * الاتصال بـ WebSocket
     */
    connectWS() {
        return new Promise((resolve, reject) => {
            if (this.wsConnection && this.wsConnection.readyState === WebSocket.OPEN) {
                console.warn('[VBackend] WebSocket already connected');
                resolve();
                return;
            }

            console.log('[VBackend] Connecting to WebSocket...');

            const wsUrl = this.baseUrl.replace(/^http/, 'ws');
            this.wsConnection = new WebSocket(`${wsUrl}/api/ws`);

            this.wsConnection.onopen = () => {
                console.log('✅ [VBackend] WebSocket connected');
                resolve();
            };

            this.wsConnection.onerror = (error) => {
                console.error('❌ [VBackend] WebSocket error:', error);
                reject(error);
            };

            this.wsConnection.onmessage = (event) => {
                try {
                    const response = JSON.parse(event.data);
                    const callback = this.wsCallbacks.get(response.id);

                    if (callback) {
                        if (response.error) {
                            callback.reject(new Error(response.error.message));
                        } else {
                            callback.resolve(response.result);
                        }
                        this.wsCallbacks.delete(response.id);
                    }
                } catch (error) {
                    console.error('[VBackend] WebSocket message parse error:', error);
                }
            };

            this.wsConnection.onclose = () => {
                console.log('[VBackend] WebSocket disconnected');
                this.wsConnection = null;
            };
        });
    }

    /**
     * إرسال RPC call عبر WebSocket
     */
    async callRPC(method, params) {
        if (!this.wsConnection || this.wsConnection.readyState !== WebSocket.OPEN) {
            await this.connectWS();
        }

        return new Promise((resolve, reject) => {
            const id = `rpc_${Date.now()}_${Math.random().toString(36).substr(2, 9)}`;

            // حفظ callback
            this.wsCallbacks.set(id, { resolve, reject });

            // timeout بعد 30 ثانية
            setTimeout(() => {
                if (this.wsCallbacks.has(id)) {
                    this.wsCallbacks.delete(id);
                    reject(new Error('RPC call timeout'));
                }
            }, 30000);

            // إرسال الطلب
            this.wsConnection.send(JSON.stringify({
                method,
                params,
                id
            }));
        });
    }

    /**
     * تشفير عبر WebSocket RPC
     */
    async encryptRPC(value, layerName = 'default') {
        return await this.callRPC('encrypt', { value, layerName });
    }

    /**
     * فك تشفير عبر WebSocket RPC
     */
    async decryptRPC(encryptedValue, layerName = 'default') {
        return await this.callRPC('decrypt', { encryptedValue, layerName });
    }

    /**
     * تشفير دفعة عبر WebSocket RPC
     */
    async encryptBatchRPC(values, layerName = 'default') {
        return await this.callRPC('encryptBatch', { values, layerName });
    }

    /**
     * إحصائيات عبر WebSocket RPC
     */
    async getStatsRPC() {
        return await this.callRPC('getStats', {});
    }

    /**
     * قطع اتصال WebSocket
     */
    disconnectWS() {
        if (this.wsConnection) {
            this.wsConnection.close();
            this.wsConnection = null;
            this.wsCallbacks.clear();
            console.log('[VBackend] WebSocket disconnected');
        }
    }

    // ═══════════════════════════════════════════════════════════════
    //  Utility Methods
    // ═══════════════════════════════════════════════════════════════

    /**
     * قطع جميع الاتصالات
     */
    disconnectAll() {
        this.disconnectSSE();
        this.disconnectWS();
    }

    /**
     * إعادة الاتصال بجميع الخدمات
     */
    async reconnectAll() {
        this.disconnectAll();
        this.connectSSE();
        await this.connectWS();
    }
}

// ═══════════════════════════════════════════════════════════════
//  Global Instance
// ═══════════════════════════════════════════════════════════════

const vbackend = new VBackendClient();

// تصدير للاستخدام العالمي
if (typeof window !== 'undefined') {
    window.VBackend = vbackend;
    console.log('✅ VBackend Client loaded');
}

export default vbackend;
export { VBackendClient };
