using System.ComponentModel.DataAnnotations;

namespace WasmMvcRuntime.Client.Models;

/// <summary>
/// Entity model for weather data stored in database
/// </summary>
public class WeatherData
{
    /// <summary>
    /// Unique identifier
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// City name
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string City { get; set; } = string.Empty;

    /// <summary>
    /// Temperature in Celsius
    /// </summary>
    [Range(-50, 60)]
    public double Temperature { get; set; }

    /// <summary>
    /// Weather condition (e.g., Sunny, Cloudy, Rainy)
    /// </summary>
    [MaxLength(50)]
    public string? Condition { get; set; }

    /// <summary>
    /// Humidity percentage
    /// </summary>
    [Range(0, 100)]
    public int Humidity { get; set; }

    /// <summary>
    /// Wind speed in km/h
    /// </summary>
    [Range(0, 200)]
    public double WindSpeed { get; set; }

    /// <summary>
    /// Date and time of the weather record
    /// </summary>
    public DateTime Date { get; set; } = DateTime.Now;

    /// <summary>
    /// Converts to WeatherViewModel
    /// </summary>
    public WeatherViewModel ToViewModel()
    {
        return new WeatherViewModel
        {
            City = City,
            Temperature = Temperature,
            Condition = Condition,
            Date = Date,
            Humidity = Humidity,
            WindSpeed = WindSpeed
        };
    }
}

/// <summary>
/// Entity model for cities
/// </summary>
public class City
{
    /// <summary>
    /// Unique identifier
    /// </summary>
    public int Id { get; set; }

    /// <summary>
    /// City name
    /// </summary>
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Country name
    /// </summary>
    [MaxLength(100)]
    public string? Country { get; set; }

    /// <summary>
    /// Latitude coordinate
    /// </summary>
    public double Latitude { get; set; }

    /// <summary>
    /// Longitude coordinate
    /// </summary>
    public double Longitude { get; set; }

    /// <summary>
    /// Population (optional)
    /// </summary>
    public long? Population { get; set; }
}
