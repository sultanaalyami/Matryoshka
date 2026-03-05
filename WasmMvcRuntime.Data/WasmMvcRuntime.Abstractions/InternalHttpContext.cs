namespace WasmMvcRuntime.Abstractions;

/// <summary>
/// Default implementation of IInternalHttpContext
/// </summary>
public class InternalHttpContext : IInternalHttpContext
{
    public string Path { get; set; } = string.Empty;
    public string Method { get; set; } = "GET";
    public int StatusCode { get; set; } = 200;
    public string ContentType { get; set; } = "text/plain";
    public string ResponseBody { get; set; } = string.Empty;
}
