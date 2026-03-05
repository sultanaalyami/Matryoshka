# 🔗 أمثلة استخدام Gateway Client في Blazor WASM

## 📋 المحتويات

1. [التكوين الأساسي](#التكوين-الأساسي)
2. [استخدام GatewayClient](#استخدام-gatewayclient)
3. [استخدام SSE Bidirectional](#استخدام-sse-bidirectional)
4. [استخدام Offline Sync](#استخدام-offline-sync)
5. [أمثلة كاملة](#أمثلة-كاملة)

---

## 1️⃣ التكوين الأساسي

### في Program.cs

```csharp
using WasmMvcRuntime.Client.Extensions;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

// إضافة Gateway Services
builder.Services.AddGatewayServices(options =>
{
    options.GatewayBaseUrl = "https://localhost:5001";
    options.EnableOfflineMode = true;
    options.AutoConnectSse = true;
});

await builder.Build().RunAsync();
```

---

## 2️⃣ استخدام GatewayClient

### مثال 1: GET Request

```csharp
@page "/users"
@inject IGatewayClient GatewayClient

<h3>Users List</h3>

@if (users != null)
{
    <ul>
        @foreach (var user in users)
        {
            <li>@user.Name</li>
        }
    </ul>
}

@code {
    private List<User>? users;

    protected override async Task OnInitializedAsync()
    {
        // GET request عبر Gateway
        var response = await GatewayClient.GetAsync("/api/users");

        if (response.Success)
        {
            users = JsonSerializer.Deserialize<List<User>>(response.Data);
        }
    }
}
```

### مثال 2: POST Request

```csharp
@page "/users/create"
@inject IGatewayClient GatewayClient
@inject NavigationManager Navigation

<h3>Create User</h3>

<EditForm Model="@newUser" OnValidSubmit="@HandleSubmit">
    <DataAnnotationsValidator />
    
    <div class="form-group">
        <label>Name:</label>
        <InputText @bind-Value="newUser.Name" class="form-control" />
    </div>
    
    <button type="submit" class="btn btn-primary">Create</button>
</EditForm>

@code {
    private User newUser = new();

    private async Task HandleSubmit()
    {
        // POST request عبر Gateway
        var response = await GatewayClient.PostAsync("/api/users", newUser);

        if (response.Success)
        {
            Navigation.NavigateTo("/users");
        }
    }
}
```

### مثال 3: Custom Request

```csharp
@inject IGatewayClient GatewayClient

@code {
    private async Task CustomRequest()
    {
        var request = new GatewayRequest
        {
            Endpoint = "/api/data/complex",
            Method = "POST",
            UserId = "user123",
            Headers = new Dictionary<string, string>
            {
                ["Authorization"] = $"Bearer {token}",
                ["Custom-Header"] = "value"
            },
            Body = JsonSerializer.Serialize(new { data = "test" }),
            QueryParams = new Dictionary<string, string>
            {
                ["filter"] = "active",
                ["page"] = "1"
            },
            EnableCache = false
        };

        var response = await GatewayClient.SendAsync(request);

        if (response.Success)
        {
            // معالجة النتيجة
            Console.WriteLine($"Processing time: {response.ProcessingTimeMs}ms");
            Console.WriteLine($"From cache: {response.FromCache}");
        }
    }
}
```

---

## 3️⃣ استخدام SSE Bidirectional

### مثال 1: الاتصال واستقبال الرسائل

```csharp
@page "/chat"
@inject ISseBidirectionalClient SseClient
@implements IAsyncDisposable

<h3>Real-time Chat</h3>

<div class="messages">
    @foreach (var msg in messages)
    {
        <div class="message">
            <strong>@msg.From:</strong> @msg.Data
        </div>
    }
</div>

<div class="input-group">
    <input @bind="newMessage" class="form-control" placeholder="Type a message..." />
    <button @onclick="SendMessage" class="btn btn-primary">Send</button>
</div>

@code {
    private List<SseMessage> messages = new();
    private string newMessage = string.Empty;
    private string userId = "user123";

    protected override async Task OnInitializedAsync()
    {
        // الاشتراك في الأحداث
        SseClient.OnMessageReceived += HandleMessage;
        SseClient.OnConnected += () => Console.WriteLine("Connected to SSE");
        SseClient.OnDisconnected += () => Console.WriteLine("Disconnected from SSE");
        SseClient.OnError += (ex) => Console.Error.WriteLine($"SSE Error: {ex.Message}");

        // الاتصال
        await SseClient.ConnectAsync(userId);
    }

    private void HandleMessage(SseMessage message)
    {
        messages.Add(message);
        StateHasChanged();
    }

    private async Task SendMessage()
    {
        if (string.IsNullOrWhiteSpace(newMessage))
            return;

        await SseClient.BroadcastAsync(newMessage, "chat-message");
        newMessage = string.Empty;
    }

    public async ValueTask DisposeAsync()
    {
        await SseClient.DisconnectAsync();
        SseClient.OnMessageReceived -= HandleMessage;
    }
}
```

### مثال 2: إرسال رسالة لمستخدم محدد

```csharp
@code {
    private async Task SendPrivateMessage(string targetUserId, string message)
    {
        await SseClient.SendToUserAsync(
            targetUserId, 
            message, 
            "private-message");
    }
}
```

### مثال 3: استقبال أنواع مختلفة من الأحداث

```csharp
@code {
    protected override async Task OnInitializedAsync()
    {
        SseClient.OnMessageReceived += (message) =>
        {
            switch (message.EventType)
            {
                case "connected":
                    Console.WriteLine("Connected!");
                    break;

                case "heartbeat":
                    Console.WriteLine("Heartbeat received");
                    break;

                case "data-update":
                    var data = JsonSerializer.Deserialize<UpdateData>(message.Data);
                    RefreshData();
                    break;

                case "notification":
                    ShowNotification(message.Data);
                    break;

                default:
                    Console.WriteLine($"Unknown event: {message.EventType}");
                    break;
            }

            StateHasChanged();
        };

        await SseClient.ConnectAsync(userId);
    }
}
```

---

## 4️⃣ استخدام Offline Sync

### مثال 1: Queue Operations عند Offline

```csharp
@page "/products/edit"
@inject IGatewayClient GatewayClient
@inject IOfflineSyncService OfflineSync
@inject IJSRuntime JS

<h3>Edit Product</h3>

<EditForm Model="@product" OnValidSubmit="@SaveProduct">
    <!-- Form fields -->
    <button type="submit" class="btn btn-primary">Save</button>
</EditForm>

@if (pendingCount > 0)
{
    <div class="alert alert-warning">
        ⚠️ You have @pendingCount pending changes (offline)
    </div>
}

@code {
    private Product product = new();
    private int pendingCount = 0;

    protected override async Task OnInitializedAsync()
    {
        // الاشتراك في الأحداث
        OfflineSync.OnOperationProcessed += (req, resp) =>
        {
            Console.WriteLine("✅ Operation synced successfully");
            UpdatePendingCount();
        };

        OfflineSync.OnOperationFailed += (req, ex) =>
        {
            Console.WriteLine($"❌ Operation failed: {ex.Message}");
            UpdatePendingCount();
        };

        await UpdatePendingCount();
    }

    private async Task SaveProduct()
    {
        var isOnline = await JS.InvokeAsync<bool>("navigator.onLine");

        if (isOnline)
        {
            // Online: إرسال مباشر
            var response = await GatewayClient.PutAsync(
                $"/api/products/{product.Id}", 
                product);

            if (response.Success)
            {
                // Success
            }
        }
        else
        {
            // Offline: إضافة لـ Queue
            var request = new GatewayRequest
            {
                Endpoint = $"/api/products/{product.Id}",
                Method = "PUT",
                Body = JsonSerializer.Serialize(product)
            };

            await OfflineSync.EnqueueOperationAsync(request);
            await UpdatePendingCount();
        }
    }

    private async Task UpdatePendingCount()
    {
        pendingCount = await OfflineSync.GetPendingCountAsync();
        StateHasChanged();
    }
}
```

### مثال 2: معالجة Queue يدوياً

```csharp
@page "/sync"
@inject IOfflineSyncService OfflineSync

<h3>Offline Sync</h3>

<button @onclick="ProcessQueue" class="btn btn-success">
    🔄 Sync Now (@pendingCount operations)
</button>

<button @onclick="ClearQueue" class="btn btn-danger">
    🗑️ Clear Queue
</button>

@code {
    private int pendingCount = 0;

    protected override async Task OnInitializedAsync()
    {
        await UpdateCount();
    }

    private async Task ProcessQueue()
    {
        await OfflineSync.ProcessQueueAsync();
        await UpdateCount();
    }

    private async Task ClearQueue()
    {
        await OfflineSync.ClearQueueAsync();
        await UpdateCount();
    }

    private async Task UpdateCount()
    {
        pendingCount = await OfflineSync.GetPendingCountAsync();
        StateHasChanged();
    }
}
```

---

## 5️⃣ أمثلة كاملة

### مثال: Dashboard مع Real-time Updates

```csharp
@page "/dashboard"
@inject IGatewayClient GatewayClient
@inject ISseBidirectionalClient SseClient
@implements IAsyncDisposable

<h3>Dashboard</h3>

<div class="row">
    <div class="col-md-6">
        <h4>Statistics</h4>
        @if (stats != null)
        {
            <ul>
                <li>Total Users: @stats.TotalUsers</li>
                <li>Active Sessions: @stats.ActiveSessions</li>
            </ul>
        }
    </div>

    <div class="col-md-6">
        <h4>Real-time Events</h4>
        <div class="events-list">
            @foreach (var evt in realtimeEvents.Take(10))
            {
                <div class="event-item">
                    [@evt.Timestamp] @evt.Message
                </div>
            }
        </div>
    </div>
</div>

@code {
    private DashboardStats? stats;
    private List<RealtimeEvent> realtimeEvents = new();
    private string userId = "admin";

    protected override async Task OnInitializedAsync()
    {
        // Load initial data
        await LoadStats();

        // Connect SSE
        SseClient.OnMessageReceived += HandleRealtimeEvent;
        await SseClient.ConnectAsync(userId);

        // Refresh stats every 30 seconds
        _ = Task.Run(async () =>
        {
            while (true)
            {
                await Task.Delay(30000);
                await LoadStats();
            }
        });
    }

    private async Task LoadStats()
    {
        var response = await GatewayClient.GetAsync("/api/dashboard/stats");
        
        if (response.Success)
        {
            stats = JsonSerializer.Deserialize<DashboardStats>(response.Data);
            StateHasChanged();
        }
    }

    private void HandleRealtimeEvent(SseMessage message)
    {
        if (message.EventType == "data-update")
        {
            realtimeEvents.Insert(0, new RealtimeEvent
            {
                Timestamp = DateTime.Now,
                Message = message.Data ?? "Update received"
            });

            StateHasChanged();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await SseClient.DisconnectAsync();
        SseClient.OnMessageReceived -= HandleRealtimeEvent;
    }
}
```

---

## 🎯 Best Practices

### 1. Error Handling

```csharp
private async Task<T?> SafeGatewayCall<T>(Func<Task<GatewayResponse>> action)
{
    try
    {
        var response = await action();
        
        if (response.Success)
        {
            return JsonSerializer.Deserialize<T>(response.Data);
        }
        else
        {
            Console.Error.WriteLine($"Gateway error: {response.ErrorMessage}");
            return default;
        }
    }
    catch (Exception ex)
    {
        Console.Error.WriteLine($"Exception: {ex.Message}");
        return default;
    }
}
```

### 2. Loading States

```csharp
@code {
    private bool isLoading = false;

    private async Task LoadData()
    {
        isLoading = true;
        StateHasChanged();

        try
        {
            var response = await GatewayClient.GetAsync("/api/data");
            // Process response
        }
        finally
        {
            isLoading = false;
            StateHasChanged();
        }
    }
}
```

### 3. Caching Strategy

```csharp
@code {
    private async Task<List<Product>> GetProducts(bool forceRefresh = false)
    {
        var request = new GatewayRequest
        {
            Endpoint = "/api/products",
            Method = "GET",
            EnableCache = !forceRefresh,  // Disable cache if force refresh
            CacheTtl = 300  // 5 minutes
        };

        var response = await GatewayClient.SendAsync(request);
        
        if (response.Success)
        {
            Console.WriteLine($"From cache: {response.FromCache}");
            return JsonSerializer.Deserialize<List<Product>>(response.Data);
        }

        return new List<Product>();
    }
}
```

---

**🚀 Gateway Client Integration كامل وجاهز للاستخدام!**
