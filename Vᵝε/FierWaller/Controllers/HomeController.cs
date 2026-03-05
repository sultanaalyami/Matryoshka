using System.Diagnostics;
using FierWaller.Models;
using FierWaller.Services;
using Microsoft.AspNetCore.Mvc;

namespace FierWaller.Controllers
{
    public class HomeController : Controller
    {
        private readonly ProxyService _proxyService;

        public HomeController(ProxyService proxyService)
        {
            _proxyService = proxyService;
        }

        /// <summary>
        /// الصفحة الرئيسية - لوحة التحكم
        /// </summary>
        public IActionResult Index()
        {
            ViewBag.IsRunning = _proxyService.IsRunning;
            ViewBag.LogsCount = _proxyService.RequestLogs.Count;
            ViewBag.Statistics = _proxyService.GetStatistics();
            return View();
        }

        /// <summary>
        /// صفحة السجلات التفصيلية
        /// </summary>
        public IActionResult Logs()
        {
            ViewBag.IsRunning = _proxyService.IsRunning;
            return View();
        }

        /// <summary>
        /// صفحة الإعدادات
        /// </summary>
        public IActionResult Settings()
        {
            var settings = new MonitorSettings();
            return View(settings);
        }

        /// <summary>
        /// صفحة الإحصائيات
        /// </summary>
        public IActionResult Statistics()
        {
            ViewBag.Statistics = _proxyService.GetStatistics();
            return View();
        }

        /// <summary>
        /// صفحة المساعدة
        /// </summary>
        public IActionResult Help()
        {
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
