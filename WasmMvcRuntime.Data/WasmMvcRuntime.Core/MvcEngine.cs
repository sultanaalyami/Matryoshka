using System.Reflection;
using WasmMvcRuntime.Abstractions;

namespace WasmMvcRuntime.Core;

/// <summary>
/// MVC Engine implementation that scans and executes controller actions
/// </summary>
public class MvcEngine : IMvcEngine
{
    private readonly Dictionary<string, ControllerActionDescriptor> _routes = new();
    private readonly IServiceProvider? _serviceProvider;

    public MvcEngine(IServiceProvider? serviceProvider = null)
    {
        _serviceProvider = serviceProvider;
        ScanControllers();
    }

    /// <summary>
    /// Scans all loaded assemblies for controllers inheriting from ControllerBase
    /// </summary>
    private void ScanControllers()
    {
        var assemblies = AppDomain.CurrentDomain.GetAssemblies();
        
        foreach (var assembly in assemblies)
        {
            try
            {
                var controllerTypes = assembly.GetTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && typeof(ControllerBase).IsAssignableFrom(t));

                foreach (var controllerType in controllerTypes)
                {
                    RegisterController(controllerType);
                }
            }
            catch (ReflectionTypeLoadException)
            {
                // Skip assemblies that can't be loaded
                continue;
            }
        }
    }

    /// <summary>
    /// Registers a controller and its action methods
    /// </summary>
    private void RegisterController(Type controllerType)
    {
        var controllerName = controllerType.Name.Replace("Controller", "", StringComparison.OrdinalIgnoreCase);
        
        var methods = controllerType.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
            .Where(m => !m.IsSpecialName); // Exclude property getters/setters

        foreach (var method in methods)
        {
            var actionName = method.Name;
            var route = $"/{controllerName}/{actionName}".ToLowerInvariant();
            
            _routes[route] = new ControllerActionDescriptor
            {
                ControllerType = controllerType,
                ActionMethod = method
            };
        }
    }

    /// <summary>
    /// Processes an HTTP request through the MVC pipeline
    /// </summary>
    public async Task ProcessRequestAsync(IInternalHttpContext context)
    {
        try
        {
            var path = context.Path.ToLowerInvariant();
            
            // Remove query strings if any
            var queryIndex = path.IndexOf('?');
            if (queryIndex >= 0)
            {
                path = path.Substring(0, queryIndex);
            }

            if (!_routes.TryGetValue(path, out var descriptor))
            {
                context.StatusCode = 404;
                context.ContentType = "text/plain";
                context.ResponseBody = $"Route not found: {context.Path}";
                return;
            }

            // Create controller instance
            var controller = Activator.CreateInstance(descriptor.ControllerType);
            
            if (controller == null)
            {
                context.StatusCode = 500;
                context.ContentType = "text/plain";
                context.ResponseBody = "Failed to create controller instance";
                return;
            }

            // Invoke action method
            var result = descriptor.ActionMethod.Invoke(controller, null);
            
            // Handle different return types
            if (result is Task task)
            {
                await task;
                
                // Check if it's Task<T>
                var resultProperty = task.GetType().GetProperty("Result");
                if (resultProperty != null)
                {
                    result = resultProperty.GetValue(task);
                }
                else
                {
                    result = null;
                }
            }

            // Execute IActionResult
            if (result is IActionResult actionResult)
            {
                await actionResult.ExecuteResultAsync(context);
            }
            else if (result != null)
            {
                // For non-IActionResult returns, serialize as JSON
                context.StatusCode = 200;
                context.ContentType = "application/json";
                context.ResponseBody = System.Text.Json.JsonSerializer.Serialize(result, 
                    new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            }
            else
            {
                context.StatusCode = 204; // No Content
                context.ResponseBody = string.Empty;
            }
        }
        catch (Exception ex)
        {
            context.StatusCode = 500;
            context.ContentType = "text/plain";
            context.ResponseBody = $"Error: {ex.Message}\n\nStack Trace:\n{ex.StackTrace}";
        }
    }

    /// <summary>
    /// Gets all registered routes
    /// </summary>
    public IReadOnlyDictionary<string, ControllerActionDescriptor> GetRoutes() => _routes;
}

/// <summary>
/// Describes a controller action for routing
/// </summary>
public class ControllerActionDescriptor
{
    public Type ControllerType { get; set; } = null!;
    public MethodInfo ActionMethod { get; set; } = null!;
}
