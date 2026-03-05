namespace WasmMvcRuntime.Client.Models;

/// <summary>
/// Model for displaying weather information
/// </summary>
public class WeatherViewModel
{
    public string? City { get; set; }
    public double Temperature { get; set; }
    public string? Condition { get; set; }
    public DateTime Date { get; set; }
    public int Humidity { get; set; }
    public double WindSpeed { get; set; }
}
