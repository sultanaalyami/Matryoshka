using WasmMvcRuntime.Abstractions.Mvc;
using WasmMvcRuntime.Abstractions.Views;

namespace WasmMvcRuntime.Abstractions;

/// <summary>
/// Represents an action result that renders a view to the response.
/// </summary>
public class ViewResult : IActionResult
{
    private static IViewLocator? _viewLocator;
    private static IViewRenderer? _viewRenderer;
    private static ITemplateProvider? _templateProvider;

    /// <summary>
    /// Gets or sets the name of the view to render.
    /// </summary>
    public string? ViewName { get; set; }

    /// <summary>
    /// Gets or sets the ViewData dictionary.
    /// </summary>
    public ViewDataDictionary? ViewData { get; set; }

    /// <summary>
    /// Gets or sets the TempData dictionary.
    /// </summary>
    public ITempDataDictionary? TempData { get; set; }

    /// <summary>
    /// Gets or sets the HTTP status code.
    /// </summary>
    public int? StatusCode { get; set; }

    /// <summary>
    /// Gets or sets the controller name for view location.
    /// </summary>
    public string? ControllerName { get; set; }

    /// <summary>
    /// Configures the view locator and renderer (called during app initialization).
    /// </summary>
    public static void Configure(IViewLocator? viewLocator = null, IViewRenderer? viewRenderer = null, ITemplateProvider? templateProvider = null)
    {
        _viewLocator = viewLocator ?? new ViewLocator();
        _viewRenderer = viewRenderer ?? new ViewRenderer();
        _templateProvider = templateProvider ?? new EmbeddedTemplateProvider();
    }

    public async Task ExecuteResultAsync(IInternalHttpContext context)
    {
        context.StatusCode = StatusCode ?? 200;
        context.ContentType = "text/html";

        // Ensure services are initialized
        if (_viewLocator == null || _viewRenderer == null || _templateProvider == null)
        {
            Configure();
        }

        try
        {
            // Determine the controller name from context or default
            var controllerName = ControllerName ?? "Home";
            var viewName = ViewName ?? "Index";

            // First, try to find a .cshtml template
            var template = await _templateProvider!.GetTemplateAsync(controllerName, viewName);
            
            string html;
            
            if (!string.IsNullOrEmpty(template))
            {
                // Render .cshtml template
                var model = ViewData?.Model;
                var viewDataDict = ViewData as IDictionary<string, object?>;
                
                html = await _viewRenderer!.RenderTemplateAsync(template, model, viewDataDict);
                context.ResponseBody = GenerateCompleteHtml(viewName, html);
            }
            else
            {
                // Fall back to Blazor component (.razor)
                var viewType = _viewLocator!.FindView(controllerName, viewName);

                if (viewType == null)
                {
                    // View not found - return error message
                    context.ResponseBody = GenerateViewNotFoundHtml(controllerName, viewName);
                    return;
                }

                // Render the view with model and viewdata
                var model = ViewData?.Model;
                var viewDataDict = ViewData as IDictionary<string, object?>;

                html = await _viewRenderer!.RenderViewAsync(viewType, model, viewDataDict);
                
                // Wrap in complete HTML document
                context.ResponseBody = GenerateCompleteHtml(viewName, html);
            }
        }
        catch (Exception ex)
        {
            context.ResponseBody = GenerateErrorHtml(ex);
        }
    }

    private string GenerateCompleteHtml(string title, string content)
    {
        return $@"<!DOCTYPE html>
<html lang=""ar"" dir=""rtl"">
<head>
    <meta charset=""utf-8"" />
    <meta name=""viewport"" content=""width=device-width, initial-scale=1.0"" />
    <title>{title}</title>
    <link rel=""stylesheet"" href=""css/bootstrap/bootstrap.min.css"" />
    <link rel=""stylesheet"" href=""css/app.css"" />
    <style>
        body {{
            font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif;
        }}
        .view-container {{
            padding: 20px;
            margin: 20px;
            border: 1px solid #dee2e6;
            border-radius: 5px;
            background-color: #f8f9fa;
        }}
        .model-info {{
            margin: 10px 0;
            padding: 10px;
            background-color: #e9ecef;
            border-radius: 3px;
        }}
        .model-properties {{
            margin-top: 15px;
        }}
        .model-properties th {{
            background-color: #6c757d;
            color: white;
        }}
        .error {{
            color: #dc3545;
            background-color: #f8d7da;
            border: 1px solid #f5c6cb;
            padding: 15px;
            border-radius: 5px;
            margin: 20px;
        }}
    </style>
</head>
<body>
    <div class=""container"">
        {content}
    </div>
</body>
</html>";
    }

    private string GenerateViewNotFoundHtml(string controllerName, string viewName)
    {
        return $@"<!DOCTYPE html>
<html lang=""ar"" dir=""rtl"">
<head>
    <meta charset=""utf-8"" />
    <title>العرض غير موجود</title>
    <style>
        body {{ font-family: 'Segoe UI', Arial, sans-serif; padding: 20px; }}
        .error {{ color: #dc3545; background-color: #f8d7da; border: 1px solid #f5c6cb; padding: 15px; border-radius: 5px; }}
        code {{ background-color: #f8f9fa; padding: 2px 6px; border-radius: 3px; }}
    </style>
</head>
<body>
    <div class=""error"">
        <h2>العرض غير موجود (View Not Found)</h2>
        <p>لم يتم العثور على العرض <strong>{viewName}</strong> للـ Controller <strong>{controllerName}</strong>.</p>
        <p>المسار المتوقع:</p>
        <ul>
            <li><code>Views/{controllerName}/{viewName}.razor</code> (Blazor Component)</li>
            <li><code>Views/{controllerName}/{viewName}.cshtml</code> (Razor Template)</li>
        </ul>
        <hr />
        <h3>كيفية إنشاء هذا العرض:</h3>
        <h4>خيار 1: Blazor Component (.razor)</h4>
        <ol>
            <li>أنشئ المجلد: <code>Views/{controllerName}/</code></li>
            <li>أضف ملف: <code>{viewName}.razor</code></li>
            <li>استخدم <code>@inherits RazorViewBase&lt;TModel&gt;</code></li>
        </ol>
        <h4>خيار 2: Razor Template (.cshtml)</h4>
        <ol>
            <li>أنشئ المجلد: <code>Views/{controllerName}/</code></li>
            <li>أضف ملف: <code>{viewName}.cshtml</code></li>
            <li>استخدم <code>@model YourModelType</code></li>
            <li>اجعل Build Action = Embedded Resource</li>
        </ol>
    </div>
</body>
</html>";
    }

    private string GenerateErrorHtml(Exception ex)
    {
        return $@"<!DOCTYPE html>
<html lang=""ar"" dir=""rtl"">
<head>
    <meta charset=""utf-8"" />
    <title>خطأ في عرض الصفحة</title>
    <style>
        body {{ font-family: Arial, sans-serif; padding: 20px; }}
        .error {{ color: #dc3545; background-color: #f8d7da; border: 1px solid #f5c6cb; padding: 15px; border-radius: 5px; }}
        pre {{ background-color: #f8f9fa; padding: 10px; border-radius: 3px; overflow-x: auto; }}
    </style>
</head>
<body>
    <div class=""error"">
        <h2>خطأ في عرض الصفحة (View Rendering Error)</h2>
        <p><strong>الرسالة:</strong> {ex.Message}</p>
        <h3>تتبع المكدس (Stack Trace):</h3>
        <pre>{ex.StackTrace}</pre>
    </div>
</body>
</html>";
    }
}

/// <summary>
/// Represents an action result that renders a partial view to the response.
/// </summary>
public class PartialViewResult : IActionResult
{
    /// <summary>
    /// Gets or sets the name of the partial view to render.
    /// </summary>
    public string? ViewName { get; set; }

    /// <summary>
    /// Gets or sets the ViewData dictionary.
    /// </summary>
    public ViewDataDictionary? ViewData { get; set; }

    /// <summary>
    /// Gets or sets the TempData dictionary.
    /// </summary>
    public ITempDataDictionary? TempData { get; set; }

    /// <summary>
    /// Gets or sets the HTTP status code.
    /// </summary>
    public int? StatusCode { get; set; }

    public Task ExecuteResultAsync(IInternalHttpContext context)
    {
        context.StatusCode = StatusCode ?? 200;
        context.ContentType = "text/html";
        
        var viewName = ViewName ?? "Partial";
        context.ResponseBody = $"PartialView: {viewName}";
        
        return Task.CompletedTask;
    }
}

/// <summary>
/// Represents an action result that renders a view component to the response.
/// </summary>
public class ViewComponentResult : IActionResult
{
    /// <summary>
    /// Gets or sets the name of the view component to invoke.
    /// </summary>
    public string? ViewComponentName { get; set; }

    /// <summary>
    /// Gets or sets the type of the view component to invoke.
    /// </summary>
    public Type? ViewComponentType { get; set; }

    /// <summary>
    /// Gets or sets the arguments to pass to the view component.
    /// </summary>
    public object? Arguments { get; set; }

    /// <summary>
    /// Gets or sets the ViewData dictionary.
    /// </summary>
    public ViewDataDictionary? ViewData { get; set; }

    /// <summary>
    /// Gets or sets the TempData dictionary.
    /// </summary>
    public ITempDataDictionary? TempData { get; set; }

    /// <summary>
    /// Gets or sets the HTTP status code.
    /// </summary>
    public int? StatusCode { get; set; }

    public Task ExecuteResultAsync(IInternalHttpContext context)
    {
        context.StatusCode = StatusCode ?? 200;
        context.ContentType = "text/html";
        
        var componentName = ViewComponentName ?? ViewComponentType?.Name ?? "Unknown";
        context.ResponseBody = $"ViewComponent: {componentName}";
        
        return Task.CompletedTask;
    }
}
