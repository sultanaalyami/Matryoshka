namespace WasmMvcRuntime.Abstractions;

/// <summary>
/// Base class for WASM MVC controllers
/// </summary>
public abstract class ControllerBase : IWasmController
{
    /// <summary>
    /// Returns an OK result with the specified value
    /// </summary>
    protected OkObjectResult Ok(object? value = null)
    {
        return new OkObjectResult(value);
    }
    
    /// <summary>
    /// Returns a JSON result with the specified value
    /// </summary>
    protected JsonResult Json(object? value)
    {
        return new JsonResult(value);
    }
    
    /// <summary>
    /// Returns a content result with the specified HTML content
    /// </summary>
    protected ContentResult Content(string content, string contentType = "text/html")
    {
        return new ContentResult 
        { 
            Content = content, 
            ContentType = contentType 
        };
    }
    
    /// <summary>
    /// Returns a NotFound result
    /// </summary>
    protected NotFoundResult NotFound()
    {
        return new NotFoundResult();
    }

    /// <summary>
    /// Returns a redirect result to the specified URL.
    /// </summary>
    protected RedirectResult Redirect(string url)
    {
        return new RedirectResult(url);
    }
}
