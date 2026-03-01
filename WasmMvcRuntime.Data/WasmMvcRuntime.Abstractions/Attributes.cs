using System.Diagnostics.CodeAnalysis;

namespace WasmMvcRuntime.Abstractions;

// ─── Routing Interfaces ──────────────────────────────────────────────────────
// Matches: aspnetcore-main/src/Mvc/Mvc.Core/src/Routing/IRouteTemplateProvider.cs
//          aspnetcore-main/src/Mvc/Mvc.Core/src/Routing/IActionHttpMethodProvider.cs

/// <summary>
/// Interface for attributes which can supply a route template for attribute routing.
/// </summary>
public interface IRouteTemplateProvider
{
    /// <summary>
    /// The route template. May be <see langword="null"/>.
    /// </summary>
    [StringSyntax("Route")]
    string? Template { get; }

    /// <summary>
    /// Gets the route order. The order determines the order of route execution. Routes with a lower
    /// order value are tried first. When a route doesn't specify a value, it gets a default value of 0.
    /// A null value for the Order property means that the user didn't specify an explicit order for the
    /// route.
    /// </summary>
    int? Order { get; }

    /// <summary>
    /// Gets the route name. The route name can be used to generate a link using a specific route, instead
    ///  of relying on selection of a route based on the given set of route values.
    /// </summary>
    string? Name { get; }
}

/// <summary>
/// Interface that exposes a list of HTTP methods that are supported by a provider.
/// </summary>
public interface IActionHttpMethodProvider
{
    /// <summary>
    /// The list of HTTP methods this action provider supports.
    /// </summary>
    IEnumerable<string> HttpMethods { get; }
}

// ─── NonActionAttribute ──────────────────────────────────────────────────────

/// <summary>
/// Indicates that a method is not an action method.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class NonActionAttribute : Attribute
{
}

// ─── RouteAttribute ──────────────────────────────────────────────────────────
// Matches: aspnetcore-main/src/Mvc/Mvc.Core/src/RouteAttribute.cs

/// <summary>
/// Specifies an attribute route on a controller.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public class RouteAttribute : Attribute, IRouteTemplateProvider
{
    private int? _order;

    /// <summary>
    /// Creates a new <see cref="RouteAttribute"/> with the given route template.
    /// </summary>
    /// <param name="template">The route template. May not be null.</param>
    public RouteAttribute([StringSyntax("Route")] string template)
    {
        Template = template ?? throw new ArgumentNullException(nameof(template));
    }

    /// <inheritdoc />
    [StringSyntax("Route")]
    public string Template { get; }

    /// <summary>
    /// Gets the route order. The order determines the order of route execution. Routes with a lower order
    /// value are tried first. If an action defines a route by providing an <see cref="IRouteTemplateProvider"/>
    /// with a non <c>null</c> order, that order is used instead of this value. If neither the action nor the
    /// controller defines an order, a default value of 0 is used.
    /// </summary>
    public int Order
    {
        get { return _order ?? 0; }
        set { _order = value; }
    }

    /// <inheritdoc />
    int? IRouteTemplateProvider.Order => _order;

    /// <inheritdoc />
    public string? Name { get; set; }
}

// ─── ApiControllerAttribute ──────────────────────────────────────────────────

/// <summary>
/// Indicates that a controller serves HTTP API responses (JSON by default).
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class ApiControllerAttribute : Attribute
{
}

// ─── HttpMethodAttribute (abstract base) ─────────────────────────────────────
// Matches: aspnetcore-main/src/Mvc/Mvc.Core/src/Routing/HttpMethodAttribute.cs

/// <summary>
/// Identifies an action that supports a given set of HTTP methods.
/// </summary>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = true, Inherited = true)]
public abstract class HttpMethodAttribute : Attribute, IActionHttpMethodProvider, IRouteTemplateProvider
{
    private readonly List<string> _httpMethods;
    private int? _order;

    /// <summary>
    /// Creates a new <see cref="HttpMethodAttribute"/> with the given set of HTTP methods.
    /// </summary>
    /// <param name="httpMethods">The set of supported HTTP methods. May not be null.</param>
    public HttpMethodAttribute(IEnumerable<string> httpMethods)
        : this(httpMethods, null)
    {
    }

    /// <summary>
    /// Creates a new <see cref="HttpMethodAttribute"/> with the given
    /// set of HTTP methods and the given route template.
    /// </summary>
    /// <param name="httpMethods">The set of supported methods. May not be null.</param>
    /// <param name="template">The route template.</param>
    public HttpMethodAttribute(IEnumerable<string> httpMethods, [StringSyntax("Route")] string? template)
    {
        ArgumentNullException.ThrowIfNull(httpMethods);
        _httpMethods = httpMethods.ToList();
        Template = template;
    }

    /// <inheritdoc />
    public IEnumerable<string> HttpMethods => _httpMethods;

    /// <inheritdoc />
    [StringSyntax("Route")]
    public string? Template { get; }

    /// <summary>
    /// Gets the route order. The order determines the order of route execution. Routes with a lower
    /// order value are tried first. When a route doesn't specify a value, it gets the value of the
    /// <see cref="RouteAttribute.Order"/> or a default value of 0 if the <see cref="RouteAttribute"/>
    /// doesn't define a value on the controller.
    /// </summary>
    public int Order
    {
        get { return _order ?? 0; }
        set { _order = value; }
    }

    /// <inheritdoc />
    int? IRouteTemplateProvider.Order => _order;

    /// <inheritdoc />
    [DisallowNull]
    public string? Name { get; set; }
}

// ─── HTTP verb attributes ────────────────────────────────────────────────────
// Matches: aspnetcore-main/src/Mvc/Mvc.Core/src/Http{Get,Post,Put,Delete,Patch,Head}Attribute.cs

/// <summary>
/// Identifies an action that supports the HTTP GET method.
/// </summary>
public class HttpGetAttribute : HttpMethodAttribute
{
    private static readonly IEnumerable<string> _supportedMethods = new[] { "GET" };

    public HttpGetAttribute()
        : base(_supportedMethods)
    {
    }

    public HttpGetAttribute([StringSyntax("Route")] string template)
        : base(_supportedMethods, template)
    {
        ArgumentNullException.ThrowIfNull(template);
    }
}

/// <summary>
/// Identifies an action that supports the HTTP POST method.
/// </summary>
public class HttpPostAttribute : HttpMethodAttribute
{
    private static readonly IEnumerable<string> _supportedMethods = new[] { "POST" };

    public HttpPostAttribute()
        : base(_supportedMethods)
    {
    }

    public HttpPostAttribute([StringSyntax("Route")] string template)
        : base(_supportedMethods, template)
    {
        ArgumentNullException.ThrowIfNull(template);
    }
}

/// <summary>
/// Identifies an action that supports the HTTP PUT method.
/// </summary>
public class HttpPutAttribute : HttpMethodAttribute
{
    private static readonly IEnumerable<string> _supportedMethods = new[] { "PUT" };

    public HttpPutAttribute()
        : base(_supportedMethods)
    {
    }

    public HttpPutAttribute([StringSyntax("Route")] string template)
        : base(_supportedMethods, template)
    {
        ArgumentNullException.ThrowIfNull(template);
    }
}

/// <summary>
/// Identifies an action that supports the HTTP DELETE method.
/// </summary>
public class HttpDeleteAttribute : HttpMethodAttribute
{
    private static readonly IEnumerable<string> _supportedMethods = new[] { "DELETE" };

    public HttpDeleteAttribute()
        : base(_supportedMethods)
    {
    }

    public HttpDeleteAttribute([StringSyntax("Route")] string template)
        : base(_supportedMethods, template)
    {
        ArgumentNullException.ThrowIfNull(template);
    }
}

/// <summary>
/// Identifies an action that supports the HTTP PATCH method.
/// </summary>
public class HttpPatchAttribute : HttpMethodAttribute
{
    private static readonly IEnumerable<string> _supportedMethods = new[] { "PATCH" };

    public HttpPatchAttribute()
        : base(_supportedMethods)
    {
    }

    public HttpPatchAttribute([StringSyntax("Route")] string template)
        : base(_supportedMethods, template)
    {
        ArgumentNullException.ThrowIfNull(template);
    }
}

/// <summary>
/// Identifies an action that supports the HTTP HEAD method.
/// </summary>
public class HttpHeadAttribute : HttpMethodAttribute
{
    private static readonly IEnumerable<string> _supportedMethods = new[] { "HEAD" };

    public HttpHeadAttribute()
        : base(_supportedMethods)
    {
    }

    public HttpHeadAttribute([StringSyntax("Route")] string template)
        : base(_supportedMethods, template)
    {
        ArgumentNullException.ThrowIfNull(template);
    }
}

/// <summary>
/// Specifies the area that a controller belongs to.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class AreaAttribute : Attribute
{
    public string RouteValue { get; }

    public AreaAttribute(string routeValue)
    {
        RouteValue = routeValue;
    }
}

/// <summary>
/// Specifies the response cache behavior.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public sealed class ResponseCacheAttribute : Attribute
{
    public int Duration { get; set; }
    public ResponseCacheLocation Location { get; set; }
    public bool NoStore { get; set; }
}

/// <summary>
/// Specifies the location of the response cache.
/// </summary>
public enum ResponseCacheLocation
{
    Any,
    Client,
    None
}

/// <summary>
/// Marks a property as a view data dictionary.
/// </summary>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
internal sealed class ViewDataDictionaryAttribute : Attribute
{
}

// ─── IgnoreAntiforgeryTokenAttribute ─────────────────────────────────────────
// Matches: aspnetcore-main/src/Mvc/Mvc.ViewFeatures/src/IgnoreAntiforgeryTokenAttribute.cs

/// <summary>
/// A filter that skips antiforgery token validation.
/// In WASM, CSRF is not applicable — this attribute exists for API surface compatibility with ASP.NET MVC.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false, Inherited = true)]
public class IgnoreAntiforgeryTokenAttribute : Attribute
{
    /// <summary>
    /// Gets the order value for determining the order of execution of filters.
    /// Default is 1000 to run after authentication filters.
    /// </summary>
    public int Order { get; set; } = 1000;
}

/// <summary>
/// Specifies that a parameter or property should be bound using the request body.
/// Matches the official Microsoft.AspNetCore.Mvc.FromBodyAttribute contract.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class FromBodyAttribute : Attribute
{
}

/// <summary>
/// Specifies that a parameter or property should be bound using the request query string.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class FromQueryAttribute : Attribute
{
    public string? Name { get; set; }
}

/// <summary>
/// Specifies that a parameter or property should be bound using route-data from the current request.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class FromRouteAttribute : Attribute
{
    public string? Name { get; set; }
}

/// <summary>
/// Specifies that a parameter or property should be bound using form-data in the request body.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class FromFormAttribute : Attribute
{
    public string? Name { get; set; }
}

/// <summary>
/// Specifies that a parameter or property should be bound using the request headers.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class FromHeaderAttribute : Attribute
{
    public string? Name { get; set; }
}

/// <summary>
/// Specifies that a parameter or property should be bound from DI services.
/// </summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class FromServicesAttribute : Attribute
{
}
