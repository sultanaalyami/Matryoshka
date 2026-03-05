using Microsoft.AspNetCore.Components.Forms;
using WasmMvcRuntime.Abstractions;
using WasmMvcRuntime.Client.Services;

namespace WasmMvcRuntime.Client.Controllers;

/// <summary>
/// Controller for database management (Import/Export/Delete)
/// </summary>
public class DbManagementController : Controller
{
    private readonly DatabaseManagementService _dbManagement;

    public DbManagementController(DatabaseManagementService dbManagement)
    {
        _dbManagement = dbManagement;
    }

    /// <summary>
    /// Shows database management page
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var info = await _dbManagement.GetDatabaseInfoAsync();
        
        ViewData["Title"] = "إدارة قاعدة البيانات";
        ViewData["Info"] = info;
        
        return View(info);
    }

    /// <summary>
    /// Exports database to JSON file
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Export()
    {
        var result = await _dbManagement.ExportDatabaseAsync();
        return Json(result);
    }

    /// <summary>
    /// Gets database info as JSON
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Info()
    {
        var info = await _dbManagement.GetDatabaseInfoAsync();
        return Json(info);
    }

    /// <summary>
    /// Deletes all data from database
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> DeleteAll()
    {
        var result = await _dbManagement.DeleteAllDataAsync();
        return Json(result);
    }

    /// <summary>
    /// Resets database with seed data
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Reset()
    {
        var result = await _dbManagement.ResetDatabaseAsync();
        return Json(result);
    }
}
