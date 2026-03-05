# WasmMvcRuntime - MVC Views with Models Guide

## نظرة عامة (Overview)

هذا الدليل يشرح كيفية استخدام Views مع Models في بيئة Blazor WebAssembly باستخدام WasmMvcRuntime.

## البنية (Structure)

```
WasmMvcRuntime.Client/
├── Controllers/
│   ├── HomeController.cs
│   └── WeatherController.cs
├── Views/
│   ├── Home/
│   │   ├── Index.razor
│   │   └── Privacy.razor
│   ├── Weather/
│   │   └── Index.razor
│   └── _Imports.razor
└── Models/
    ├── ErrorViewModel.cs
    └── WeatherViewModel.cs
```

## إنشاء Controller (Creating a Controller)

```csharp
using WasmMvcRuntime.Abstractions;
using WasmMvcRuntime.Client.Models;

namespace WasmMvcRuntime.Client.Controllers;

public class WeatherController : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        var model = new WeatherViewModel
        {
            City = "Riyadh",
            Temperature = 28.5,
            Condition = "Sunny",
            Date = DateTime.Now,
            Humidity = 45,
            WindSpeed = 12.5
        };

        return View(model);
    }
}
```

## إنشاء Model (Creating a Model)

```csharp
namespace WasmMvcRuntime.Client.Models;

public class WeatherViewModel
{
    public string? City { get; set; }
    public double Temperature { get; set; }
    public string? Condition { get; set; }
    public DateTime Date { get; set; }
    public int Humidity { get; set; }
    public double WindSpeed { get; set; }
}
```

## إنشاء View (Creating a View)

أنشئ ملف Razor في `Views/{ControllerName}/{ViewName}.razor`:

```razor
@using WasmMvcRuntime.Abstractions.Views
@using WasmMvcRuntime.Client.Models
@inherits RazorViewBase<WeatherViewModel>

<div class="weather-view">
    <h1>Weather Information</h1>
    
    @if (Model != null)
    {
        <div class="card">
            <h2>@Model.City</h2>
            <p>Temperature: @Model.Temperature°C</p>
            <p>Condition: @Model.Condition</p>
            <p>Humidity: @Model.Humidity%</p>
            <p>Wind Speed: @Model.WindSpeed km/h</p>
        </div>
    }
</div>
```

## أنواع Views (View Types)

### 1. View مع Model (View with Model)
```razor
@inherits RazorViewBase<YourModelType>

@if (Model != null)
{
    <p>@Model.PropertyName</p>
}
```

### 2. View بدون Model (View without Model)
```razor
@inherits RazorViewBase

<h1>Simple View</h1>
<p>No model required</p>
```

## استخدام ViewData (Using ViewData)

```csharp
// في Controller
ViewData["Title"] = "Weather Page";
ViewData["Message"] = "Welcome";
return View(model);
```

```razor
// في View
@if (ViewData != null)
{
    <h1>@ViewData["Title"]</h1>
    <p>@ViewData["Message"]</p>
}
```

## الوصول للـ Views (Accessing Views)

### من خلال URL:
```
/weather/index
/home/privacy
/{controller}/{action}
```

### من Controller آخر:
```csharp
return View("ViewName", model);
return View("ControllerName/ViewName", model);
```

## الميزات (Features)

✅ Strongly-typed models
✅ Razor syntax support
✅ ViewData dictionary
✅ Multiple views per controller
✅ View reusability
✅ CSS scoping in views
✅ Component parameters

## ملاحظات مهمة (Important Notes)

1. يجب أن تكون Views في مجلد `Views/{ControllerName}/`
2. اسم الملف يجب أن يطابق اسم الـ Action
3. يجب أن ترث View من `RazorViewBase<TModel>` أو `RazorViewBase`
4. Model يمكن أن يكون أي نوع C# صالح
5. Views هي Razor Components وتدعم جميع ميزات Blazor

## أمثلة إضافية (Additional Examples)

### عرض قائمة (Displaying a List)
```razor
@inherits RazorViewBase<List<WeatherViewModel>>

<table class="table">
    <thead>
        <tr>
            <th>City</th>
            <th>Temperature</th>
            <th>Condition</th>
        </tr>
    </thead>
    <tbody>
        @if (Model != null)
        {
            @foreach (var item in Model)
            {
                <tr>
                    <td>@item.City</td>
                    <td>@item.Temperature°C</td>
                    <td>@item.Condition</td>
                </tr>
            }
        }
    </tbody>
</table>
```

### استخدام Conditional Rendering
```razor
@inherits RazorViewBase<WeatherViewModel>

@if (Model == null)
{
    <p>Loading...</p>
}
else if (Model.Temperature > 30)
{
    <div class="alert alert-warning">
        <p>⚠️ It's hot! Temperature: @Model.Temperature°C</p>
    </div>
}
else
{
    <div class="alert alert-info">
        <p>Temperature: @Model.Temperature°C</p>
    </div>
}
```

## استكشاف الأخطاء (Troubleshooting)

### View Not Found
تأكد من:
- المجلد الصحيح: `Views/{ControllerName}/{ViewName}.razor`
- الـ namespace صحيح
- الملف included في المشروع

### Model is null
تأكد من:
- تمرير Model في `View(model)`
- الـ Model property في View
- الـ type صحيح في `RazorViewBase<T>`

## الدعم والمساهمة (Support & Contribution)

للمزيد من المعلومات والأمثلة، راجع الكود المصدري والأمثلة المرفقة.
