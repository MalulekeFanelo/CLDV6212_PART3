using Microsoft.AspNetCore.Mvc;
using ABCRetailers.Models;
using ABCRetailers.Models.ViewModels;
using ABCRetailers.Services;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace ABCRetailers.Controllers
{
    [Authorize]
    public class OrderController : Controller
    {
        private readonly IFunctionsApi _api;
        public OrderController(IFunctionsApi api) => _api = api;

        // ADMIN: Manage all orders
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Manage()
        {
            var orders = await _api.GetOrdersAsync();
            return View(orders.OrderByDescending(o => o.OrderDateUtc).ToList());
        }

        // LIST (for both Admin and Customer)
        [Authorize(Roles = "Admin, Customer")]
        public async Task<IActionResult> Index()
        {
            // If customer, show only their orders
            if (User.IsInRole("Customer"))
            {
                return RedirectToAction(nameof(MyOrders));
            }

            // If admin, show all orders
            var orders = await _api.GetOrdersAsync();
            return View(orders.OrderByDescending(o => o.OrderDateUtc).ToList());
        }

        // CUSTOMER: My orders only
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> MyOrders()
        {
            // Get username from identity
            var username = User.Identity?.Name;
            if (string.IsNullOrEmpty(username))
            {
                TempData["Error"] = "User not found in session.";
                return RedirectToAction("Index", "Login");
            }

            // Get the customer's RowKey (GUID) from Azure Table Storage
            var customer = await _api.GetCustomerByUsernameAsync(username);
            if (customer == null)
            {
                TempData["Error"] = "Customer profile not found in Azure Table Storage.";
                return View(new List<Order>());
            }

            Console.WriteLine($"=== MYORDERS ===");
            Console.WriteLine($"Username: {username}");
            Console.WriteLine($"Customer RowKey: {customer.Id}");

            // Get all orders and filter by CustomerId (GUID)
            var allOrders = await _api.GetOrdersAsync();
            Console.WriteLine($"Total orders in system: {allOrders.Count}");

            var userOrders = allOrders.Where(o => o.CustomerId == customer.Id).ToList();
            Console.WriteLine($"Orders found for customer: {userOrders.Count}");

            // Debug: Show all orders for this customer
            foreach (var order in userOrders)
            {
                Console.WriteLine($"Order: {order.Id}, CustomerId: {order.CustomerId}, Username: {order.Username}, Product: {order.ProductName}");
            }

            return View(userOrders.OrderByDescending(o => o.OrderDateUtc).ToList());
        }
        // CREATE (GET)
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> Create()
        {
            var products = await _api.GetProductsAsync();

            var vm = new OrderCreateViewModel
            {
                Products = products,
                CustomerId = User.Identity?.Name // Pre-populate with current user
            };
            return View(vm);
        }

        // CREATE (POST)
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Customer")]
        public async Task<IActionResult> Create(OrderCreateViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateDropdowns(model);
                return View(model);
            }

            try
            {
                // For customers, always use their own username as CustomerId
                var customerId = User.Identity?.Name;
                if (string.IsNullOrEmpty(customerId))
                {
                    TempData["Error"] = "User not authenticated.";
                    return RedirectToAction("Login", "Account");
                }

                var product = await _api.GetProductAsync(model.ProductId);

                if (product is null)
                {
                    ModelState.AddModelError(string.Empty, "Invalid product selected.");
                    await PopulateDropdowns(model);
                    return View(model);
                }

                if (product.StockAvailable < model.Quantity)
                {
                    ModelState.AddModelError("Quantity", $"Insufficient stock. Available: {product.StockAvailable}");
                    await PopulateDropdowns(model);
                    return View(model);
                }

                // Create order using current user as customer
                var saved = await _api.CreateOrderAsync(customerId, model.ProductId, model.Quantity);

                TempData["Success"] = "Order created successfully!";
                return RedirectToAction(nameof(MyOrders));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, $"Error creating order: {ex.Message}");
                await PopulateDropdowns(model);
                return View(model);
            }
        }

        // DETAILS
        [Authorize(Roles = "Admin, Customer")]
        public async Task<IActionResult> Details(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return NotFound();
            var order = await _api.GetOrderAsync(id);

            // If customer, verify they own this order
            if (User.IsInRole("Customer"))
            {
                var username = User.Identity?.Name;
                if (order?.Username != username)
                {
                    return Forbid();
                }
            }

            return order is null ? NotFound() : View(order);
        }

        // EDIT (GET) - typically only status is editable
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return NotFound();
            var order = await _api.GetOrderAsync(id);
            return order is null ? NotFound() : View(order);
        }

        // EDIT (POST) - status only
        [HttpPost, ValidateAntiForgeryToken]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Edit(Order posted)
        {
            if (!ModelState.IsValid) return View(posted);

            try
            {
                await _api.UpdateOrderStatusAsync(posted.Id, posted.Status.ToString());
                TempData["Success"] = "Order updated successfully!";
                return RedirectToAction(nameof(Manage));
            }
            catch (Exception ex)
            {
                ModelState.AddModelError(string.Empty, $"Error updating order: {ex.Message}");
                return View(posted);
            }
        }

        // DELETE
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(string id)
        {
            try
            {
                await _api.DeleteOrderAsync(id);
                TempData["Success"] = "Order deleted successfully!";
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Error deleting order: {ex.Message}";
            }
            return RedirectToAction(nameof(Manage));
        }

        // AJAX: price/stock lookup
        [HttpGet]
        [Authorize(Roles = "Admin, Customer")]
        public async Task<JsonResult> GetProductPrice(string productId)
        {
            try
            {
                var product = await _api.GetProductAsync(productId);
                if (product is not null)
                {
                    return Json(new
                    {
                        success = true,
                        price = product.Price,
                        stock = product.StockAvailable,
                        productName = product.ProductName
                    });
                }
                return Json(new { success = false });
            }
            catch
            {
                return Json(new { success = false });
            }
        }

        // AJAX: status update
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateOrderStatus(string id, string newStatus)
        {
            try
            {
                await _api.UpdateOrderStatusAsync(id, newStatus);
                return Json(new { success = true, message = $"Order status updated to {newStatus}" });
            }
            catch (Exception ex)
            {
                return Json(new { success = false, message = ex.Message });
            }
        }

        private async Task PopulateDropdowns(OrderCreateViewModel model)
        {
            model.Products = await _api.GetProductsAsync();
        }
    }
}