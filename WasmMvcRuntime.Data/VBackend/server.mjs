// V8 Backend - Pure Node.js Encryption Server (No .NET Runtime)
import express from 'express';
import { createServer } from 'http';
import { WebSocketServer } from 'ws';
import { fileURLToPath } from 'url';
import { dirname, join } from 'path';
import crypto from 'crypto';

const __filename = fileURLToPath(import.meta.url);
const __dirname = dirname(__filename);

// ═══════════════════════════════════════════════════════════════
//  Simple Encryption Service (Fallback - Pure Node.js)
// ═══════════════════════════════════════════════════════════════

class SimpleEncryptionService {
    constructor() {
        this.algorithm = 'aes-256-gcm';
        this.keyLength = 32;
        this.ivLength = 16;
        this.tagLength = 16;
        this.stats = {
            encryptCount: 0,
            decryptCount: 0,
            errors: 0
        };
    }

    // توليد مفتاح من layer name
    deriveKey(layerName) {
        return crypto.createHash('sha256')
            .update(layerName || 'default')
            .digest();
    }

    encrypt(value, layerName = 'default') {
        try {
            const key = this.deriveKey(layerName);
            const iv = crypto.randomBytes(this.ivLength);
            
            const cipher = crypto.createCipheriv(this.algorithm, key, iv);
            
            let encrypted = cipher.update(value, 'utf8', 'base64');
            encrypted += cipher.final('base64');
            
            const tag = cipher.getAuthTag();
            
            // تنسيق: IV:TAG:CIPHERTEXT (كل base64)
            const result = `${iv.toString('base64')}:${tag.toString('base64')}:${encrypted}`;
            
            this.stats.encryptCount++;
            
            return {
                success: true,
                encrypted: result,
                algorithm: this.algorithm,
                layerName
            };
        } catch (error) {
            this.stats.errors++;
            return {
                success: false,
                error: error.message
            };
        }
    }

    decrypt(encryptedValue, layerName = 'default') {
        try {
            const key = this.deriveKey(layerName);
            
            // فك التنسيق
            const parts = encryptedValue.split(':');
            if (parts.length !== 3) {
                throw new Error('Invalid encrypted value format');
            }
            
            const [ivBase64, tagBase64, ciphertext] = parts;
            
            const iv = Buffer.from(ivBase64, 'base64');
            const tag = Buffer.from(tagBase64, 'base64');
            
            const decipher = crypto.createDecipheriv(this.algorithm, key, iv);
            decipher.setAuthTag(tag);
            
            let decrypted = decipher.update(ciphertext, 'base64', 'utf8');
            decrypted += decipher.final('utf8');
            
            this.stats.decryptCount++;
            
            return {
                success: true,
                decrypted,
                layerName
            };
        } catch (error) {
            this.stats.errors++;
            return {
                success: false,
                error: error.message
            };
        }
    }

    getStats() {
        return {
            ...this.stats,
            timestamp: new Date().toISOString(),
            algorithm: this.algorithm,
            keyLength: this.keyLength
        };
    }
}

const encryptionService = new SimpleEncryptionService();

// ═══════════════════════════════════════════════════════════════
//  تهيئة Express
// ═══════════════════════════════════════════════════════════════

const app = express();
const server = createServer(app);
const PORT = process.env.PORT || 5000;

// Middleware
app.use(express.json({ limit: '10mb' }));
app.use(express.static(join(__dirname, 'wwwroot')));

// CORS
app.use((req, res, next) => {
    res.header('Access-Control-Allow-Origin', '*');
    res.header('Access-Control-Allow-Headers', 'Content-Type, Authorization');
    res.header('Access-Control-Allow-Methods', 'GET, POST, PUT, DELETE, OPTIONS');
    
    if (req.method === 'OPTIONS') {
        return res.sendStatus(200);
    }
    
    next();
});

// ═══════════════════════════════════════════════════════════════
//  SSE (Server-Sent Events) للتحديثات الفورية
// ═══════════════════════════════════════════════════════════════

const sseClients = new Map();

app.get('/api/stream', (req, res) => {
    res.writeHead(200, {
        'Content-Type': 'text/event-stream',
        'Cache-Control': 'no-cache',
        'Connection': 'keep-alive',
        'Access-Control-Allow-Origin': '*'
    });

    const clientId = Date.now() + Math.random();
    sseClients.set(clientId, res);

    console.log(`📡 SSE Client connected: ${clientId}`);

    res.write(`data: ${JSON.stringify({ 
        type: 'connected', 
        clientId,
        timestamp: new Date().toISOString()
    })}\n\n`);

    const keepAlive = setInterval(() => {
        res.write(`: ping\n\n`);
    }, 30000);

    req.on('close', () => {
        clearInterval(keepAlive);
        sseClients.delete(clientId);
        console.log(`📡 SSE Client disconnected: ${clientId}`);
    });
});

function broadcastSSE(event, data) {
    const message = `event: ${event}\ndata: ${JSON.stringify(data)}\n\n`;
    
    for (const [clientId, res] of sseClients) {
        try {
            res.write(message);
        } catch (error) {
            sseClients.delete(clientId);
        }
    }
}

// ═══════════════════════════════════════════════════════════════
//  WebSocket (RPC-like Communication)
// ═══════════════════════════════════════════════════════════════

const wss = new WebSocketServer({ server, path: '/api/ws' });

wss.on('connection', (ws, req) => {
    const clientIp = req.socket.remoteAddress;
    console.log(`🔌 WebSocket Client connected from ${clientIp}`);

    ws.on('message', async (message) => {
        try {
            const request = JSON.parse(message);
            const { method, params, id } = request;

            let result;
            
            switch (method) {
                case 'encrypt':
                    result = encryptionService.encrypt(params.value, params.layerName);
                    break;
                
                case 'decrypt':
                    result = encryptionService.decrypt(params.encryptedValue, params.layerName);
                    break;
                
                case 'getStats':
                    result = encryptionService.getStats();
                    break;
                
                default:
                    throw new Error(`Unknown method: ${method}`);
            }

            ws.send(JSON.stringify({
                id,
                result,
                error: null
            }));
            
        } catch (error) {
            ws.send(JSON.stringify({
                id: request?.id || null,
                result: null,
                error: {
                    message: error.message,
                    code: -32603
                }
            }));
        }
    });

    ws.on('close', () => {
        console.log(`🔌 WebSocket Client disconnected from ${clientIp}`);
    });
});

// ═══════════════════════════════════════════════════════════════
//  REST API Endpoints
// ═══════════════════════════════════════════════════════════════

// Health Check
app.get('/api/health', (req, res) => {
    res.json({
        status: 'healthy',
        timestamp: new Date().toISOString(),
        encryption: 'ready',
        algorithm: 'aes-256-gcm',
        sse: {
            clients: sseClients.size
        },
        ws: {
            clients: wss.clients.size
        }
    });
});

// Encrypt Endpoint
app.post('/api/encrypt', async (req, res) => {
    try {
        const { value, layerName = 'default' } = req.body;
        
        if (!value) {
            return res.status(400).json({ error: 'Value is required' });
        }

        const result = encryptionService.encrypt(value, layerName);
        
        broadcastSSE('encryption-completed', {
            layerName,
            timestamp: new Date().toISOString()
        });

        res.json(result);
    } catch (error) {
        console.error('Encryption error:', error);
        res.status(500).json({ error: error.message });
    }
});

// Decrypt Endpoint
app.post('/api/decrypt', async (req, res) => {
    try {
        const { encryptedValue, layerName = 'default' } = req.body;
        
        if (!encryptedValue) {
            return res.status(400).json({ error: 'Encrypted value is required' });
        }

        const result = encryptionService.decrypt(encryptedValue, layerName);
        
        res.json(result);
    } catch (error) {
        console.error('Decryption error:', error);
        res.status(500).json({ error: error.message });
    }
});

// Batch Encrypt Endpoint
app.post('/api/encrypt/batch', async (req, res) => {
    try {
        const { values, layerName = 'default' } = req.body;
        
        if (!values || !Array.isArray(values)) {
            return res.status(400).json({ error: 'Values array is required' });
        }

        const results = [];
        let successCount = 0;
        const errors = [];

        for (const value of values) {
            const result = encryptionService.encrypt(value, layerName);
            if (result.success) {
                results.push(result);
                successCount++;
            } else {
                errors.push({ value, error: result.error });
            }
        }

        broadcastSSE('batch-encryption-progress', {
            total: values.length,
            completed: successCount,
            layerName,
            timestamp: new Date().toISOString()
        });

        res.json({
            success: errors.length === 0,
            results,
            successCount,
            totalCount: values.length,
            errors
        });
    } catch (error) {
        console.error('Batch encryption error:', error);
        res.status(500).json({ error: error.message });
    }
});

// Statistics Endpoint
app.get('/api/stats', async (req, res) => {
    try {
        const result = encryptionService.getStats();
        res.json(result);
    } catch (error) {
        console.error('Stats error:', error);
        res.status(500).json({ error: error.message });
    }
});

// Hash Endpoint (للتوافق)
app.post('/api/hash', async (req, res) => {
    try {
        const { value } = req.body;
        
        if (!value) {
            return res.status(400).json({ error: 'Value is required' });
        }

        const hash = crypto.createHash('sha256').update(value).digest('base64');
        
        res.json({
            success: true,
            hash,
            algorithm: 'sha256'
        });
    } catch (error) {
        console.error('Hash error:', error);
        res.status(500).json({ error: error.message });
    }
});

// ═══════════════════════════════════════════════════════════════
//  Server Startup
// ═══════════════════════════════════════════════════════════════

server.listen(PORT, () => {
    console.log('═══════════════════════════════════════════════════════════════');
    console.log('  🔐 V8 Backend Server - Ready!');
    console.log('═══════════════════════════════════════════════════════════════');
    console.log(`✅ HTTP Server: http://localhost:${PORT}`);
    console.log(`✅ SSE Endpoint: http://localhost:${PORT}/api/stream`);
    console.log(`✅ WebSocket: ws://localhost:${PORT}/api/ws`);
    console.log(`✅ Health Check: http://localhost:${PORT}/api/health`);
    console.log('═══════════════════════════════════════════════════════════════');
    console.log('  📊 Available Endpoints:');
    console.log('     POST /api/encrypt         - Encrypt data');
    console.log('     POST /api/decrypt         - Decrypt data');
    console.log('     POST /api/encrypt/batch   - Batch encrypt');
    console.log('     POST /api/hash            - Hash data');
    console.log('     GET  /api/stats           - Statistics');
    console.log('     GET  /api/health          - Health check');
    console.log('═══════════════════════════════════════════════════════════════');
    console.log('  ✅ Encryption: AES-256-GCM (Node.js crypto)');
    console.log('  ⚠️  Note: For full PQC support, use .NET backend');
    console.log('═══════════════════════════════════════════════════════════════');
});

// Graceful Shutdown
process.on('SIGTERM', () => {
    console.log('SIGTERM received, shutting down gracefully...');
    server.close(() => {
        console.log('Server closed');
        process.exit(0);
    });
});

process.on('SIGINT', () => {
    console.log('\nSIGINT received, shutting down gracefully...');
    server.close(() => {
        console.log('Server closed');
        process.exit(0);
    });
});
