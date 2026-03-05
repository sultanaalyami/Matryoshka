using WasmMvcRuntime.Abstractions;
using WasmMvcRuntime.Client.Models;

namespace WasmMvcRuntime.Client.Controllers;

/// <summary>
/// Demo weather controller with MVC View support
/// </summary>
public class WeatherController : Controller
{
    private static readonly string[] Summaries = new[]
    {
        "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
    };

    /// <summary>
    /// Displays weather view with model (.razor component)
    /// </summary>
    [HttpGet]
    public IActionResult Index()
    {
        // Create sample weather data
        var model = new WeatherViewModel
        {
            City = "Riyadh",
            Temperature = 28.5,
            Condition = "Sunny",
            Date = DateTime.Now,
            Humidity = 45,
            WindSpeed = 12.5
        };

        return View(model);  // Uses Index.razor
    }

    /// <summary>
    /// Gets a list of weather forecasts as JSON
    /// </summary>
    [HttpGet]
    public IActionResult Get()
    {
        var forecasts = Enumerable.Range(1, 5).Select(index => new WeatherForecast
        {
            Date = DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
            TemperatureC = Random.Shared.Next(-20, 55),
            Summary = Summaries[Random.Shared.Next(Summaries.Length)]
        }).ToArray();

        return Json(forecasts);
    }

    /// <summary>
    /// Gets today's weather as HTML
    /// </summary>
    [HttpGet]
    public IActionResult Today()
    {
        var temp = Random.Shared.Next(-20, 55);
        var summary = Summaries[Random.Shared.Next(Summaries.Length)];
        
        var html = $@"
            <div style='font-family: Arial, sans-serif; padding: 20px; border: 2px solid #007bff; border-radius: 8px; max-width: 400px;'>
                <h2 style='color: #007bff; margin-top: 0;'>Today's Weather</h2>
                <p><strong>Date:</strong> {DateTime.Now:dddd, MMMM d, yyyy}</p>
                <p><strong>Temperature:</strong> {temp}°C ({temp * 9 / 5 + 32}°F)</p>
                <p><strong>Condition:</strong> {summary}</p>
            </div>
        ";
        
        return Content(html, "text/html");
    }

    /// <summary>
    /// Gets a simple greeting message
    /// </summary>
    [HttpGet]
    public IActionResult Hello()
    {
        return Ok(new { message = "Hello from WeatherController!", timestamp = DateTime.Now });
    }
}

/// <summary>
/// Represents a weather forecast
/// </summary>
public class WeatherForecast
{
    public DateOnly Date { get; set; }
    public int TemperatureC { get; set; }
    public string? Summary { get; set; }
    public int TemperatureF => 32 + (int)(TemperatureC / 0.5556);
}
