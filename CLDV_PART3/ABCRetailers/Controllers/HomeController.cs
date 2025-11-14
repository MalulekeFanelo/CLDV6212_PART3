using ABCRetailers.Models;
using ABCRetailers.Models.ViewModels;
using ABCRetailers.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using Microsoft.AspNetCore.Authorization;

namespace ABCRetailers.Controllers
{
    public class HomeController : Controller
    {
        private readonly IFunctionsApi _api;
        private readonly ILogger<HomeController> _logger;

        public HomeController(IFunctionsApi api, ILogger<HomeController> logger)
        {
            _api = api;
            _logger = logger;
        }

        // MAIN HOME PAGE (Public)
        [AllowAnonymous]
        public async Task<IActionResult> Index()
        {
            try
            {
                var products = await _api.GetProductsAsync() ?? new List<Product>();
                var vm = new HomeViewModel
                {
                    FeaturedProducts = products.Take(8).ToList(),
                    ProductCount = products.Count
                };
                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load home page data from Functions API.");
                return View(new HomeViewModel());
            }
        }

        // ADMIN DASHBOARD
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AdminDashboard()
        {
            try
            {
                var customers = await _api.GetCustomersAsync() ?? new List<Customer>();
                var orders = await _api.GetOrdersAsync() ?? new List<Order>();
                var products = await _api.GetProductsAsync() ?? new List<Product>();

                var model = new HomeViewModel
                {
                    CustomerCount = customers.Count,
                    OrderCount = orders.Count,
                    ProductCount = products.Count,
                    FeaturedProducts = products.Take(8).ToList(),
                    IsAdmin = true,
                    WelcomeMessage = "Admin Dashboard"
                };

                // Calculate additional stats for admin dashboard
                model.PendingOrdersCount = orders.Count(o => o.Status == OrderStatus.Submitted || o.Status == OrderStatus.Processing);
                model.RecentOrders = orders.OrderByDescending(o => o.OrderDateUtc).Take(5).ToList();
                model.NewArrivals = products.OrderByDescending(p => p.Id).Take(5).ToList();

                ViewBag.AdminSummary = model;
                return View(model);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load Admin Dashboard data.");
                TempData["Error"] = "Could not load Admin Dashboard data";
                return View(new HomeViewModel());
            }
        }

        // CUSTOMER DASHBOARD
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> CustomerDashboard()
        {
            try
            {
                var products = await _api.GetProductsAsync() ?? new List<Product>();
                var orders = await _api.GetOrdersAsync() ?? new List<Order>();
                var username = User.Identity?.Name;

                // Get customer's RowKey to filter orders by CustomerId
                var customer = await _api.GetCustomerByUsernameAsync(username);
                List<Order> customerOrders = new List<Order>();

                if (customer != null)
                {
                    // Filter orders by CustomerId (GUID) instead of Username
                    customerOrders = orders.Where(o => o.CustomerId == customer.Id).ToList();
                }

                var vm = new HomeViewModel
                {
                    FeaturedProducts = products.Take(8).ToList(),
                    ProductCount = products.Count,
                    OrderCount = customerOrders.Count, // This will now show the correct count
                    IsAdmin = false,
                    WelcomeMessage = $"Welcome back, {username}!",
                    RecentOrders = customerOrders.OrderByDescending(o => o.OrderDateUtc).Take(5).ToList(),
                    NewArrivals = products.OrderByDescending(p => p.Id).Take(5).ToList()
                };

                // Debug logging
                Console.WriteLine($"=== CUSTOMER DASHBOARD ===");
                Console.WriteLine($"Username: {username}");
                Console.WriteLine($"Customer RowKey: {customer?.Id}");
                Console.WriteLine($"Total orders in system: {orders.Count}");
                Console.WriteLine($"Customer orders found: {customerOrders.Count}");

                return View(vm);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load Customer Dashboard data.");
                return View(new HomeViewModel());
            }
        }

        public IActionResult Privacy() => View();

        // NEW: Contact Us action method
        public IActionResult Contact() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
            => View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}