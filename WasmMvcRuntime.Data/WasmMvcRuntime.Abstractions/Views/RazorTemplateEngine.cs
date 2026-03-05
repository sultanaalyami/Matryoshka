using System.Text;
using System.Text.RegularExpressions;
using System.Reflection;

namespace WasmMvcRuntime.Abstractions.Views;

/// <summary>
/// Simple Razor-like template engine for WebAssembly
/// Supports basic .cshtml-like syntax
/// </summary>
public interface IRazorTemplateEngine
{
    /// <summary>
    /// Renders a Razor template with a model
    /// </summary>
    Task<string> RenderAsync(string template, object? model, IDictionary<string, object?>? viewData);
}

/// <summary>
/// Implementation of a simple Razor template engine
/// </summary>
public class RazorTemplateEngine : IRazorTemplateEngine
{
    public async Task<string> RenderAsync(string template, object? model, IDictionary<string, object?>? viewData)
    {
        var html = template;

        try
        {
            // Handle @model directive
            html = Regex.Replace(html, @"@model\s+[\w\.]+", "", RegexOptions.Multiline);

            // Handle @using directives
            html = Regex.Replace(html, @"@using\s+[\w\.]+", "", RegexOptions.Multiline);

            // Handle @{ } code blocks (remove for now, as we can't execute C# in runtime)
            html = Regex.Replace(html, @"@\{[^}]*\}", "", RegexOptions.Singleline);

            // Handle @Model.Property expressions
            if (model != null)
            {
                html = ReplaceModelExpressions(html, model);
            }

            // Handle @ViewData["key"] expressions
            if (viewData != null)
            {
                html = ReplaceViewDataExpressions(html, viewData);
            }

            // Handle @if statements
            html = await ProcessConditionals(html, model, viewData);

            // Handle @foreach loops
            html = await ProcessLoops(html, model);

            // Handle simple @ expressions like @DateTime.Now
            html = ReplaceSimpleExpressions(html);

            return await Task.FromResult(html);
        }
        catch (Exception ex)
        {
            return $"<div class='error'>Template rendering error: {ex.Message}</div>";
        }
    }

    private string ReplaceModelExpressions(string html, object model)
    {
        // Match @Model.PropertyName or @Model?.PropertyName
        var pattern = @"@Model\??\.(\w+)";
        
        return Regex.Replace(html, pattern, match =>
        {
            var propertyName = match.Groups[1].Value;
            var property = model.GetType().GetProperty(propertyName, BindingFlags.Public | BindingFlags.Instance);
            
            if (property != null)
            {
                var value = property.GetValue(model);
                return value?.ToString() ?? "";
            }
            
            return match.Value; // Keep original if not found
        });
    }

    private string ReplaceViewDataExpressions(string html, IDictionary<string, object?> viewData)
    {
        // Match @ViewData["key"]
        var pattern = @"@ViewData\[""([^""]+)""\]";
        
        return Regex.Replace(html, pattern, match =>
        {
            var key = match.Groups[1].Value;
            if (viewData.TryGetValue(key, out var value))
            {
                return value?.ToString() ?? "";
            }
            return "";
        });
    }

    private async Task<string> ProcessConditionals(string html, object? model, IDictionary<string, object?>? viewData)
    {
        // Very basic @if support - just checking if model is not null
        var pattern = @"@if\s*\(Model\s*!=\s*null\)\s*\{([^}]*)\}";
        
        html = Regex.Replace(html, pattern, match =>
        {
            var content = match.Groups[1].Value;
            return model != null ? content : "";
        }, RegexOptions.Singleline);

        return await Task.FromResult(html);
    }

    private async Task<string> ProcessLoops(string html, object? model)
    {
        // Basic @foreach support for collections
        // This is simplified - real Razor is much more complex
        return await Task.FromResult(html);
    }

    private string ReplaceSimpleExpressions(string html)
    {
        // Replace @DateTime.Now
        html = Regex.Replace(html, @"@DateTime\.Now", DateTime.Now.ToString());
        
        // Replace @DateTime.Now.ToString("format")
        var datePattern = @"@DateTime\.Now\.ToString\(""([^""]+)""\)";
        html = Regex.Replace(html, datePattern, match =>
        {
            var format = match.Groups[1].Value;
            return DateTime.Now.ToString(format);
        });

        return html;
    }
}

/// <summary>
/// File-based template provider for .cshtml files
/// </summary>
public interface ITemplateProvider
{
    /// <summary>
    /// Gets a template by controller and view name
    /// </summary>
    Task<string?> GetTemplateAsync(string controllerName, string viewName);
}

/// <summary>
/// Embedded resource-based template provider
/// </summary>
public class EmbeddedTemplateProvider : ITemplateProvider
{
    private readonly Dictionary<string, string> _templates = new();

    public EmbeddedTemplateProvider()
    {
        LoadEmbeddedTemplates();
    }

    private void LoadEmbeddedTemplates()
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        
        foreach (var assembly in assemblies)
        {
            try
            {
                var resourceNames = assembly.GetManifestResourceNames()
                    .Where(name => name.EndsWith(".cshtml", StringComparison.OrdinalIgnoreCase));

                foreach (var resourceName in resourceNames)
                {
                    using var stream = assembly.GetManifestResourceStream(resourceName);
                    if (stream != null)
                    {
                        using var reader = new StreamReader(stream);
                        var content = reader.ReadToEnd();
                        
                        // Extract controller and view name from resource name
                        // Example: MyApp.Views.Home.Index.cshtml
                        var parts = resourceName.Split('.');
                        if (parts.Length >= 3 && parts[^3] == "Views")
                        {
                            var controller = parts[^2];
                            var view = parts[^1].Replace(".cshtml", "");
                            var key = $"{controller}/{view}".ToLowerInvariant();
                            _templates[key] = content;
                        }
                    }
                }
            }
            catch
            {
                // Skip problematic assemblies
            }
        }
    }

    public Task<string?> GetTemplateAsync(string controllerName, string viewName)
    {
        var key = $"{controllerName}/{viewName}".ToLowerInvariant();
        _templates.TryGetValue(key, out var template);
        return Task.FromResult(template);
    }
}
