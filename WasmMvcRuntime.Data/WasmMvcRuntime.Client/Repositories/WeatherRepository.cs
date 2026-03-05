using Microsoft.EntityFrameworkCore;
using WasmMvcRuntime.Client.Data;
using WasmMvcRuntime.Client.Models;

namespace WasmMvcRuntime.Client.Repositories;

/// <summary>
/// Repository interface for weather data
/// </summary>
public interface IWeatherRepository
{
    Task<IEnumerable<WeatherData>> GetAllAsync();
    Task<WeatherData?> GetByIdAsync(int id);
    Task<IEnumerable<WeatherData>> GetByCityAsync(string city);
    Task<IEnumerable<WeatherData>> GetRecentAsync(int count = 10);
    Task<WeatherData> AddAsync(WeatherData weatherData);
    Task UpdateAsync(WeatherData weatherData);
    Task DeleteAsync(int id);
    Task<bool> ExistsAsync(int id);
}

/// <summary>
/// Implementation of weather repository
/// </summary>
public class WeatherRepository : IWeatherRepository
{
    private readonly ApplicationDbContext _context;

    public WeatherRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<WeatherData>> GetAllAsync()
    {
        return await _context.WeatherData
            .OrderByDescending(w => w.Date)
            .ToListAsync();
    }

    public async Task<WeatherData?> GetByIdAsync(int id)
    {
        return await _context.WeatherData.FindAsync(id);
    }

    public async Task<IEnumerable<WeatherData>> GetByCityAsync(string city)
    {
        return await _context.WeatherData
            .Where(w => w.City == city)
            .OrderByDescending(w => w.Date)
            .ToListAsync();
    }

    public async Task<IEnumerable<WeatherData>> GetRecentAsync(int count = 10)
    {
        return await _context.WeatherData
            .OrderByDescending(w => w.Date)
            .Take(count)
            .ToListAsync();
    }

    public async Task<WeatherData> AddAsync(WeatherData weatherData)
    {
        _context.WeatherData.Add(weatherData);
        await _context.SaveChangesAsync();
        return weatherData;
    }

    public async Task UpdateAsync(WeatherData weatherData)
    {
        _context.Entry(weatherData).State = EntityState.Modified;
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var weatherData = await _context.WeatherData.FindAsync(id);
        if (weatherData != null)
        {
            _context.WeatherData.Remove(weatherData);
            await _context.SaveChangesAsync();
        }
    }

    public async Task<bool> ExistsAsync(int id)
    {
        return await _context.WeatherData.AnyAsync(e => e.Id == id);
    }
}

/// <summary>
/// Repository interface for cities
/// </summary>
public interface ICityRepository
{
    Task<IEnumerable<City>> GetAllAsync();
    Task<City?> GetByIdAsync(int id);
    Task<City?> GetByNameAsync(string name);
    Task<City> AddAsync(City city);
    Task UpdateAsync(City city);
    Task DeleteAsync(int id);
}

/// <summary>
/// Implementation of city repository
/// </summary>
public class CityRepository : ICityRepository
{
    private readonly ApplicationDbContext _context;

    public CityRepository(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<City>> GetAllAsync()
    {
        return await _context.Cities
            .OrderBy(c => c.Name)
            .ToListAsync();
    }

    public async Task<City?> GetByIdAsync(int id)
    {
        return await _context.Cities.FindAsync(id);
    }

    public async Task<City?> GetByNameAsync(string name)
    {
        return await _context.Cities
            .FirstOrDefaultAsync(c => c.Name == name);
    }

    public async Task<City> AddAsync(City city)
    {
        _context.Cities.Add(city);
        await _context.SaveChangesAsync();
        return city;
    }

    public async Task UpdateAsync(City city)
    {
        _context.Entry(city).State = EntityState.Modified;
        await _context.SaveChangesAsync();
    }

    public async Task DeleteAsync(int id)
    {
        var city = await _context.Cities.FindAsync(id);
        if (city != null)
        {
            _context.Cities.Remove(city);
            await _context.SaveChangesAsync();
        }
    }
}
