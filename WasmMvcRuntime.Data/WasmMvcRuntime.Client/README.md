# WasmMvcRuntime

A .NET 10 Blazor WebAssembly solution that implements an MVC framework running entirely in the browser via WebAssembly.

## 🚀 Overview

WasmMvcRuntime demonstrates how to build a lightweight MVC framework that runs client-side in the browser using Blazor WebAssembly. The solution uses reflection to discover controllers, route requests, and execute actions - all without making any server calls.

## 📦 Solution Structure

The solution consists of three projects:

### 1. **WasmMvcRuntime.Abstractions**
Contains interfaces and base classes:
- `IInternalHttpContext` - HTTP context interface
- `IMvcEngine` - MVC engine interface
- `IWasmController` - Controller marker interface
- `ControllerBase` - Base class for controllers
- `IActionResult` - Action result interface
- Action result implementations (JsonResult, ContentResult, etc.)

### 2. **WasmMvcRuntime.Core**
Implements the MVC engine:
- Reflection-based controller scanning
- Automatic route registration
- Request routing and action execution
- IActionResult processing
- Error handling

### 3. **WasmMvcRuntime.Client**
Blazor WebAssembly application:
- Interactive WASM Browser UI
- WeatherController demo
- Real-time request/response visualization

## 🎯 Features

- ✅ **Reflection-based routing** - Automatically discovers controllers and actions
- ✅ **IActionResult support** - Json, Content, Ok, NotFound results
- ✅ **Async/await support** - Handles both sync and async actions
- ✅ **HTML & JSON rendering** - Proper content-type handling
- ✅ **Interactive browser** - Test routes in real-time
- ✅ **Error handling** - Comprehensive exception handling

## 🛠️ Technology Stack

- .NET 10.0
- C# 14
- Blazor WebAssembly
- Bootstrap 5

## 🚦 Getting Started

### Prerequisites
- .NET 10 SDK

### Build and Run

```bash
# Clone the repository
git clone https://github.com/sbay-dev/WasmMvcRuntime.git
cd WasmMvcRuntime

# Restore dependencies
dotnet restore

# Build the solution
dotnet build

# Run the Blazor WASM app
cd WasmMvcRuntime.Client
dotnet run
```

Navigate to the displayed URL and click on "WASM Browser" in the navigation menu.

## 📝 Usage Example

### Creating a Controller

```csharp
using WasmMvcRuntime.Abstractions;

namespace MyApp.Controllers;

public class WeatherController : ControllerBase
{
    public IActionResult Get()
    {
        var data = new[] { "Sunny", "Rainy", "Cloudy" };
        return Json(data);
    }
    
    public IActionResult Today()
    {
        var html = "<h1>Today's Weather: Sunny</h1>";
        return Content(html, "text/html");
    }
}
```

### Testing Routes

1. Navigate to `/browser` in the application
2. Enter a route like `/weather/get`
3. Click "Execute"
4. View the formatted response

## 🎨 Available Routes

The demo includes these routes:

- `/weather/get` - Returns JSON array of weather forecasts
- `/weather/today` - Returns styled HTML weather card
- `/weather/hello` - Returns JSON greeting message

## 📸 Screenshot

![WASM MVC Browser](https://github.com/user-attachments/assets/e2ce9ab8-9c5f-4460-86cc-cdf89935e73b)

## 🏗️ Architecture

```
┌─────────────────────────────────────┐
│   WasmMvcRuntime.Client (Blazor)   │
│  ┌──────────────┐  ┌─────────────┐ │
│  │ WasmBrowser  │  │ Controllers │ │
│  │    .razor    │  │   (Demo)    │ │
│  └──────┬───────┘  └─────────────┘ │
└─────────┼───────────────────────────┘
          │
          ▼
┌─────────────────────────────────────┐
│      WasmMvcRuntime.Core            │
│  ┌───────────────────────────────┐  │
│  │        MvcEngine              │  │
│  │  - Controller Scanning        │  │
│  │  - Routing                    │  │
│  │  - Action Execution           │  │
│  └───────────────────────────────┘  │
└─────────────────────────────────────┘
          │
          ▼
┌─────────────────────────────────────┐
│   WasmMvcRuntime.Abstractions       │
│  - Interfaces                       │
│  - Base Classes                     │
│  - Action Results                   │
└─────────────────────────────────────┘
```

## 🔒 Security

- ✅ No security vulnerabilities detected (CodeQL scan)
- ✅ Runs in browser sandbox
- ✅ No server-side execution
- ✅ Safe exception handling

## 📄 License

This project is open source and available under the MIT License.

## 🤝 Contributing

Contributions are welcome! Please feel free to submit a Pull Request.
