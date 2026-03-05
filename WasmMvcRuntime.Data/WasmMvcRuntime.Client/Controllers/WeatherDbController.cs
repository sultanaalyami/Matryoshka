using WasmMvcRuntime.Abstractions;
using WasmMvcRuntime.Client.Models;
using WasmMvcRuntime.Client.Repositories;

namespace WasmMvcRuntime.Client.Controllers;

/// <summary>
/// Controller for managing weather data from database
/// </summary>
public class WeatherDbController : Controller
{
    private readonly IWeatherRepository _weatherRepository;
    private readonly ICityRepository _cityRepository;

    public WeatherDbController(IWeatherRepository weatherRepository, ICityRepository cityRepository)
    {
        _weatherRepository = weatherRepository;
        _cityRepository = cityRepository;
    }

    /// <summary>
    /// Lists all weather data from database
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var weatherData = await _weatherRepository.GetAllAsync();
        var viewModels = weatherData.Select(w => w.ToViewModel()).ToList();
        
        ViewData["Title"] = "قاعدة بيانات الطقس";
        ViewData["Count"] = viewModels.Count;
        
        return View(viewModels);
    }

    /// <summary>
    /// Shows weather for a specific city from database
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> City(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return View("Error", new ErrorViewModel { RequestId = "City name is required" });
        }

        var weatherData = await _weatherRepository.GetByCityAsync(name);
        var viewModels = weatherData.Select(w => w.ToViewModel()).ToList();
        
        ViewData["Title"] = $"طقس {name}";
        ViewData["CityName"] = name;
        
        return View("CityWeather", viewModels);
    }

    /// <summary>
    /// Gets recent weather data
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Recent(int count = 10)
    {
        var weatherData = await _weatherRepository.GetRecentAsync(count);
        var viewModels = weatherData.Select(w => w.ToViewModel()).ToList();
        
        return Json(viewModels);
    }

    /// <summary>
    /// Lists all cities
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Cities()
    {
        var cities = await _cityRepository.GetAllAsync();
        
        ViewData["Title"] = "المدن";
        ViewData["Count"] = cities.Count();
        
        return View(cities);
    }

    /// <summary>
    /// Adds new weather data
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Add(WeatherData weatherData)
    {
        if (weatherData == null)
        {
            return Json(new { success = false, message = "Invalid data" });
        }

        try
        {
            weatherData.Date = DateTime.Now;
            var result = await _weatherRepository.AddAsync(weatherData);
            return Json(new { success = true, id = result.Id, message = "Weather data added successfully" });
        }
        catch (Exception ex)
        {
            return Json(new { success = false, message = ex.Message });
        }
    }

    /// <summary>
    /// Gets database statistics
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Stats()
    {
        var weatherCount = (await _weatherRepository.GetAllAsync()).Count();
        var citiesCount = (await _cityRepository.GetAllAsync()).Count();
        
        var stats = new
        {
            WeatherRecords = weatherCount,
            Cities = citiesCount,
            LastUpdate = DateTime.Now
        };
        
        return Json(stats);
    }
}
