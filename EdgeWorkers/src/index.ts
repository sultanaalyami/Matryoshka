/**
 * Matryoshka Edge Gateway - Cloudflare Worker
 * طبقة Edge Computing بين WASM Client و Gateway API
 */

export interface Env {
  // KV Namespaces
  CACHE: KVNamespace;
  RATE_LIMIT: KVNamespace;
  
  // Durable Objects
  SSE_CONNECTIONS: DurableObjectNamespace;
  
  // Environment Variables
  GATEWAY_API_URL: string;
  MAX_CACHE_TTL: string;
  RATE_LIMIT_REQUESTS: string;
  RATE_LIMIT_WINDOW: string;
  ENVIRONMENT: string;
}

// ==================== Main Worker ====================

export default {
  async fetch(request: Request, env: Env, ctx: ExecutionContext): Promise<Response> {
    const url = new URL(request.url);
    
    // CORS Headers
    const corsHeaders = {
      'Access-Control-Allow-Origin': '*',
      'Access-Control-Allow-Methods': 'GET, POST, PUT, DELETE, OPTIONS',
      'Access-Control-Allow-Headers': 'Content-Type, Authorization',
      'Access-Control-Max-Age': '86400',
    };
    
    // Handle CORS preflight
    if (request.method === 'OPTIONS') {
      return new Response(null, { headers: corsHeaders });
    }
    
    try {
      // Route handling
      if (url.pathname.startsWith('/api/edge/health')) {
        return handleHealth(env, corsHeaders);
      }
      
      if (url.pathname.startsWith('/api/edge/cache')) {
        return handleCache(request, env, corsHeaders);
      }
      
      if (url.pathname.startsWith('/api/edge/sse')) {
        return handleSSE(request, env, ctx, corsHeaders);
      }
      
      if (url.pathname.startsWith('/api/edge/proxy')) {
        return handleProxy(request, env, ctx, corsHeaders);
      }
      
      // Default: Proxy to Gateway API
      return proxyToGateway(request, env, corsHeaders);
      
    } catch (error) {
      console.error('Edge Worker Error:', error);
      
      return new Response(
        JSON.stringify({
          success: false,
          error: error instanceof Error ? error.message : 'Unknown error',
          timestamp: new Date().toISOString()
        }),
        {
          status: 500,
          headers: {
            ...corsHeaders,
            'Content-Type': 'application/json'
          }
        }
      );
    }
  }
};

// ==================== Health Check ====================

async function handleHealth(env: Env, corsHeaders: Record<string, string>): Promise<Response> {
  return new Response(
    JSON.stringify({
      status: 'healthy',
      timestamp: new Date().toISOString(),
      environment: env.ENVIRONMENT || 'development',
      version: '1.0.0',
      features: {
        caching: true,
        rateLimit: true,
        sse: true,
        proxy: true
      }
    }),
    {
      headers: {
        ...corsHeaders,
        'Content-Type': 'application/json',
        'X-Edge-Worker': 'matryoshka-edge-gateway'
      }
    }
  );
}

// ==================== Cache Handler ====================

async function handleCache(
  request: Request,
  env: Env,
  corsHeaders: Record<string, string>
): Promise<Response> {
  const url = new URL(request.url);
  const cacheKey = url.searchParams.get('key');
  
  if (!cacheKey) {
    return new Response(
      JSON.stringify({ error: 'Cache key is required' }),
      {
        status: 400,
        headers: { ...corsHeaders, 'Content-Type': 'application/json' }
      }
    );
  }
  
  if (request.method === 'GET') {
    // Get from cache
    const value = await env.CACHE.get(cacheKey);
    
    return new Response(
      JSON.stringify({
        success: true,
        key: cacheKey,
        value: value ? JSON.parse(value) : null,
        cached: value !== null
      }),
      {
        headers: { ...corsHeaders, 'Content-Type': 'application/json' }
      }
    );
  }
  
  if (request.method === 'POST') {
    // Set cache
    const body = await request.json() as { value: any; ttl?: number };
    const ttl = body.ttl || parseInt(env.MAX_CACHE_TTL || '300');
    
    await env.CACHE.put(
      cacheKey,
      JSON.stringify(body.value),
      { expirationTtl: ttl }
    );
    
    return new Response(
      JSON.stringify({
        success: true,
        key: cacheKey,
        ttl
      }),
      {
        headers: { ...corsHeaders, 'Content-Type': 'application/json' }
      }
    );
  }
  
  if (request.method === 'DELETE') {
    // Delete cache
    await env.CACHE.delete(cacheKey);
    
    return new Response(
      JSON.stringify({
        success: true,
        key: cacheKey,
        deleted: true
      }),
      {
        headers: { ...corsHeaders, 'Content-Type': 'application/json' }
      }
    );
  }
  
  return new Response('Method not allowed', { status: 405 });
}

// ==================== SSE Handler ====================

async function handleSSE(
  request: Request,
  env: Env,
  ctx: ExecutionContext,
  corsHeaders: Record<string, string>
): Promise<Response> {
  const url = new URL(request.url);
  const userId = url.searchParams.get('userId');
  
  if (!userId) {
    return new Response(
      JSON.stringify({ error: 'userId is required' }),
      {
        status: 400,
        headers: { ...corsHeaders, 'Content-Type': 'application/json' }
      }
    );
  }
  
  // استخدام Durable Object للـ SSE
  const id = env.SSE_CONNECTIONS.idFromName(userId);
  const stub = env.SSE_CONNECTIONS.get(id);
  
  return stub.fetch(request);
}

// ==================== Proxy to Gateway ====================

async function handleProxy(
  request: Request,
  env: Env,
  ctx: ExecutionContext,
  corsHeaders: Record<string, string>
): Promise<Response> {
  // Rate limiting
  const clientIP = request.headers.get('CF-Connecting-IP') || 'unknown';
  const rateLimitKey = `rate:${clientIP}`;
  
  const currentCount = await env.RATE_LIMIT.get(rateLimitKey);
  const requestCount = currentCount ? parseInt(currentCount) : 0;
  const maxRequests = parseInt(env.RATE_LIMIT_REQUESTS || '100');
  
  if (requestCount >= maxRequests) {
    return new Response(
      JSON.stringify({
        error: 'Rate limit exceeded',
        retryAfter: 60
      }),
      {
        status: 429,
        headers: {
          ...corsHeaders,
          'Content-Type': 'application/json',
          'Retry-After': '60'
        }
      }
    );
  }
  
  // Increment rate limit counter
  await env.RATE_LIMIT.put(
    rateLimitKey,
    (requestCount + 1).toString(),
    { expirationTtl: parseInt(env.RATE_LIMIT_WINDOW || '60') }
  );
  
  // Proxy to Gateway API
  return proxyToGateway(request, env, corsHeaders);
}

async function proxyToGateway(
  request: Request,
  env: Env,
  corsHeaders: Record<string, string>
): Promise<Response> {
  const url = new URL(request.url);
  
  // بناء Gateway API URL
  const gatewayUrl = new URL(url.pathname + url.search, env.GATEWAY_API_URL);
  
  // إنشاء request جديد
  const gatewayRequest = new Request(gatewayUrl, {
    method: request.method,
    headers: request.headers,
    body: request.body
  });
  
  // إرسال للـ Gateway API
  const gatewayResponse = await fetch(gatewayRequest);
  
  // إضافة CORS headers
  const headers = new Headers(gatewayResponse.headers);
  Object.entries(corsHeaders).forEach(([key, value]) => {
    headers.set(key, value);
  });
  
  // إضافة Edge headers
  headers.set('X-Edge-Worker', 'matryoshka-edge-gateway');
  headers.set('X-Edge-Location', request.cf?.colo as string || 'unknown');
  
  return new Response(gatewayResponse.body, {
    status: gatewayResponse.status,
    statusText: gatewayResponse.statusText,
    headers
  });
}

// ==================== Durable Object: SSE Connection Manager ====================

export class SseConnectionManager {
  private state: DurableObjectState;
  private connections: Map<string, ReadableStreamDefaultController>;
  
  constructor(state: DurableObjectState, env: Env) {
    this.state = state;
    this.connections = new Map();
  }
  
  async fetch(request: Request): Promise<Response> {
    const url = new URL(request.url);
    
    if (url.pathname.includes('/connect')) {
      return this.handleConnect(request);
    }
    
    if (url.pathname.includes('/send')) {
      return this.handleSend(request);
    }
    
    return new Response('Not found', { status: 404 });
  }
  
  private async handleConnect(request: Request): Promise<Response> {
    const url = new URL(request.url);
    const userId = url.searchParams.get('userId') || 'anonymous';
    
    // إنشاء SSE stream
    const { readable, writable } = new TransformStream();
    const writer = writable.getWriter();
    
    // حفظ الاتصال
    const connectionId = crypto.randomUUID();
    
    // إرسال connected event
    const encoder = new TextEncoder();
    await writer.write(
      encoder.encode(
        `event: connected\ndata: ${JSON.stringify({
          connectionId,
          userId,
          timestamp: new Date().toISOString()
        })}\n\n`
      )
    );
    
    // Heartbeat every 30 seconds
    const heartbeatInterval = setInterval(async () => {
      try {
        await writer.write(
          encoder.encode(
            `event: heartbeat\ndata: ${JSON.stringify({
              timestamp: new Date().toISOString()
            })}\n\n`
          )
        );
      } catch {
        clearInterval(heartbeatInterval);
      }
    }, 30000);
    
    // التنظيف عند قطع الاتصال
    request.signal.addEventListener('abort', () => {
      clearInterval(heartbeatInterval);
      writer.close();
    });
    
    return new Response(readable, {
      headers: {
        'Content-Type': 'text/event-stream',
        'Cache-Control': 'no-cache',
        'Connection': 'keep-alive',
        'Access-Control-Allow-Origin': '*'
      }
    });
  }
  
  private async handleSend(request: Request): Promise<Response> {
    // معالجة إرسال الرسائل (سيتم تنفيذه لاحقاً)
    return new Response(
      JSON.stringify({ success: true }),
      {
        headers: {
          'Content-Type': 'application/json',
          'Access-Control-Allow-Origin': '*'
        }
      }
    );
  }
}
