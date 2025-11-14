using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ABCRetailers.Data;
using ABCRetailers.Models;
using ABCRetailers.Models.ViewModels;
using ABCRetailers.Services;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Linq;
using System; // Add this for Console.WriteLine
using System.Text.Json; // Add this line

namespace ABCRetailers.Controllers
{
    [Authorize(Roles = "Customer")] // Restrict to logged-in customers only
    public class CartController : Controller
    {
        private readonly AuthDbContext _db;
        private readonly IFunctionsApi _api;

        public CartController(AuthDbContext db, IFunctionsApi api)
        {
            _db = db;
            _api = api;
        }

        // GET: /Cart/Index - Display items in cart
        public async Task<IActionResult> Index()
        {
            var username = User.Identity?.Name;
            if (string.IsNullOrEmpty(username))
                return RedirectToAction("Login", "Account");

            var cartItems = await _db.Cart
                .Where(c => c.CustomerUsername == username)
                .ToListAsync();

            var viewModelList = new List<CartItemViewModel>();

            // Convert cart items to view models with product details
            foreach (var cartItem in cartItems)
            {
                // Get product details from your API or database
                var product = await _api.GetProductAsync(cartItem.ProductId);
                var viewModel = new CartItemViewModel
                {
                    ProductId = cartItem.ProductId,
                    ProductName = product?.ProductName ?? "Unknown Product",
                    Quantity = cartItem.Quantity,
                    UnitPrice = product?.Price ?? 0,
                    CartItemId = cartItem.Id
                };
                viewModelList.Add(viewModel);
            }

            var cartPageViewModel = new CartPageViewModel
            {
                CartItems = viewModelList,
                CustomerUsername = username
            };

            return View(cartPageViewModel);
        }

        // POST: /Cart/Add - Add product to cart
        [HttpPost]
        public async Task<IActionResult> Add(string productId, int quantity = 1)
        {
            var username = User.Identity?.Name;
            if (string.IsNullOrEmpty(username))
                return RedirectToAction("Login", "Account");

            if (quantity <= 0)
            {
                TempData["Error"] = "Quantity must be at least 1";
                return RedirectToAction("Index", "Product");
            }

            // Check if product exists
            var product = await _api.GetProductAsync(productId);
            if (product == null)
            {
                TempData["Error"] = "Product not found";
                return RedirectToAction("Index", "Product");
            }

            // Check if item already in cart
            var existingItem = await _db.Cart
                .FirstOrDefaultAsync(c => c.CustomerUsername == username && c.ProductId == productId);

            if (existingItem != null)
            {
                existingItem.Quantity += quantity;
            }
            else
            {
                var newCartItem = new Cart
                {
                    CustomerUsername = username,
                    ProductId = productId,
                    Quantity = quantity
                };
                _db.Cart.Add(newCartItem);
            }

            await _db.SaveChangesAsync();
            TempData["Success"] = $"{product.ProductName} added to cart.";
            return RedirectToAction("Index", "Product");
        }

        // POST: /Cart/Remove - Remove item from cart
        [HttpPost]
        public async Task<IActionResult> Remove(int cartItemId)
        {
            var username = User.Identity?.Name;
            if (string.IsNullOrEmpty(username))
                return RedirectToAction("Login", "Account");

            var item = await _db.Cart
                .FirstOrDefaultAsync(c => c.Id == cartItemId && c.CustomerUsername == username);

            if (item != null)
            {
                _db.Cart.Remove(item);
                await _db.SaveChangesAsync();
                TempData["Success"] = "Item removed from cart.";
            }
            else
            {
                TempData["Error"] = "Item not found in cart.";
            }

            return RedirectToAction("Index");
        }

        // POST: /Cart/UpdateQuantities - Update multiple quantities
        [HttpPost]
        public async Task<IActionResult> UpdateQuantities(List<CartItemViewModel> items)
        {
            var username = User.Identity?.Name;
            if (string.IsNullOrEmpty(username))
                return RedirectToAction("Login", "Account");

            foreach (var item in items)
            {
                var cartItem = await _db.Cart
                    .FirstOrDefaultAsync(c => c.Id == item.CartItemId && c.CustomerUsername == username);

                if (cartItem != null)
                {
                    if (item.Quantity <= 0)
                    {
                        _db.Cart.Remove(cartItem);
                    }
                    else
                    {
                        cartItem.Quantity = item.Quantity;
                    }
                }
            }

            await _db.SaveChangesAsync();
            TempData["Success"] = "Cart updated successfully";
            return RedirectToAction("Index");
        }

        // POST: /Cart/Checkout - Place orders for all items in cart
        [HttpPost]
        public async Task<IActionResult> Checkout(CartPageViewModel model)
        {
            var username = User.Identity?.Name;
            if (string.IsNullOrEmpty(username))
                return RedirectToAction("Login", "Account");

            // Step 1: Get cart items
            var cartItems = await _db.Cart
                .Where(c => c.CustomerUsername == username)
                .ToListAsync();

            if (!cartItems.Any())
            {
                TempData["Error"] = "Your cart is empty";
                return RedirectToAction("Index");
            }

            try
            {
                Console.WriteLine($"=== CHECKOUT STARTED ===");
                Console.WriteLine($"User: {username}");
                Console.WriteLine($"Cart items: {cartItems.Count}");

                // Step 2: Ensure customer exists in Azure Table Storage
                Console.WriteLine($"=== ENSURING CUSTOMER EXISTS IN AZURE ===");

                // Get user details from your local database
                var localUser = await _db.Users.FirstOrDefaultAsync(u => u.Username == username);
                if (localUser == null)
                {
                    Console.WriteLine($"❌ LOCAL USER NOT FOUND: {username}");
                    TempData["Error"] = "Customer profile not found. Please contact support.";
                    return RedirectToAction("Index");
                }
                Console.WriteLine($"✅ Local user found: {localUser.Username}");

                // Find customer by username (not RowKey)
                Console.WriteLine($"Looking for customer in Azure Table Storage...");
                var azureCustomer = await _api.GetCustomerByUsernameAsync(username);
                string customerRowKey;

                if (azureCustomer == null)
                {
                    Console.WriteLine($"❌ CUSTOMER NOT FOUND IN AZURE - CREATING...");

                    // Create customer in Azure Table Storage
                    var newCustomer = new Customer
                    {
                        Username = localUser.Username,
                        Email = localUser.Email,
                        Name = localUser.FirstName,
                        Surname = localUser.LastName,
                        ShippingAddress = localUser.ShippingAddress ?? "Not provided"
                    };

                    Console.WriteLine($"Creating customer: {JsonSerializer.Serialize(newCustomer)}");
                    var createdCustomer = await _api.CreateCustomerAsync(newCustomer);
                    customerRowKey = createdCustomer.Id;
                    Console.WriteLine($"✅ CUSTOMER CREATED - RowKey: {customerRowKey}");
                }
                else
                {
                    customerRowKey = azureCustomer.Id;
                    Console.WriteLine($"✅ CUSTOMER FOUND - RowKey: {customerRowKey}");
                }

                // Step 3: Process orders
                var orderIds = new List<string>();
                Console.WriteLine($"=== PROCESSING {cartItems.Count} CART ITEMS ===");

                foreach (var cartItem in cartItems)
                {
                    Console.WriteLine($"Processing cart item: ProductId={cartItem.ProductId}, Quantity={cartItem.Quantity}");

                    var product = await _api.GetProductAsync(cartItem.ProductId);
                    if (product != null)
                    {
                        Console.WriteLine($"✅ PRODUCT FOUND: {product.ProductName}, Stock: {product.StockAvailable}, Price: {product.Price}");

                        Console.WriteLine($"=== CREATING ORDER ===");
                        Console.WriteLine($"CustomerId (RowKey): {customerRowKey}");
                        Console.WriteLine($"ProductId: {cartItem.ProductId}");
                        Console.WriteLine($"Quantity: {cartItem.Quantity}");

                        try
                        {
                            // Create order - use the GUID RowKey as CustomerId
                            Console.WriteLine($"Calling CreateOrderAsync...");
                            var savedOrder = await _api.CreateOrderAsync(
                                customerId: customerRowKey,
                                productId: cartItem.ProductId,
                                quantity: cartItem.Quantity
                            );

                            Console.WriteLine($"✅ ORDER CREATED SUCCESSFULLY:");
                            Console.WriteLine($"   - Order ID: {savedOrder.Id}");
                            Console.WriteLine($"   - Order Username: {savedOrder.Username}");
                            Console.WriteLine($"   - CustomerId: {savedOrder.CustomerId}");
                            Console.WriteLine($"   - Product: {savedOrder.ProductName}");
                            Console.WriteLine($"   - Quantity: {savedOrder.Quantity}");
                            Console.WriteLine($"   - Total: {savedOrder.TotalAmount}");

                            orderIds.Add(savedOrder.Id);
                        }
                        catch (Exception orderEx)
                        {
                            Console.WriteLine($"❌ ORDER CREATION FAILED:");
                            Console.WriteLine($"   - Error: {orderEx.Message}");
                            Console.WriteLine($"   - Stack: {orderEx.StackTrace}");
                            throw;
                        }
                    }
                    else
                    {
                        Console.WriteLine($"❌ PRODUCT NOT FOUND: {cartItem.ProductId}");
                    }
                }

                Console.WriteLine($"=== CHECKOUT COMPLETED ===");
                Console.WriteLine($"Created {orderIds.Count} orders: {string.Join(", ", orderIds)}");

                // Clear the cart after successful checkout
                _db.Cart.RemoveRange(cartItems);
                await _db.SaveChangesAsync();
                Console.WriteLine($"Cart cleared successfully");

                TempData["SuccessMessage"] = $"Order{(orderIds.Count > 1 ? "s" : "")} placed successfully!";
                TempData["CheckoutUsername"] = username;

                if (orderIds.Any())
                {
                    Console.WriteLine($"Redirecting to confirmation with orders: {string.Join(",", orderIds)}");
                    return Redirect($"/Cart/Confirmation?id={string.Join(",", orderIds)}");
                }
                else
                {
                    Console.WriteLine($"❌ NO ORDERS CREATED - redirecting to cart");
                    TempData["Error"] = "No orders were created. Please try again.";
                    return RedirectToAction("Index");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"=== CHECKOUT ERROR ===");
                Console.WriteLine($"Error: {ex.Message}");
                Console.WriteLine($"Inner Exception: {ex.InnerException?.Message}");
                Console.WriteLine($"Stack Trace: {ex.StackTrace}");

                TempData["Error"] = $"Checkout failed: {ex.Message}. Please try again or contact support.";
                return RedirectToAction("Index");
            }
        }
        // GET: /Cart/Confirmation - For single or multiple orders
        // GET: /Cart/Confirmation

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Confirmation(string id)
        {
            var username = User.Identity?.Name ?? TempData["CheckoutUsername"]?.ToString();

            if (string.IsNullOrEmpty(username))
            {
                ViewBag.Message = "Please log in to view your order confirmation.";
                return View(new List<Order>());
            }

            // Get customer RowKey to search by CustomerId
            var customer = await _api.GetCustomerByUsernameAsync(username);
            if (customer == null)
            {
                ViewBag.Message = "Customer profile not found.";
                return View(new List<Order>());
            }

            var orders = new List<Order>();

            if (!string.IsNullOrEmpty(id))
            {
                var orderIds = id.Contains(',') ? id.Split(',').ToList() : new List<string> { id };

                Console.WriteLine($"Looking for {orderIds.Count} orders for CustomerId: {customer.Id}");

                foreach (var orderId in orderIds)
                {
                    var order = await _api.GetOrderAsync(orderId);
                    if (order != null && order.CustomerId == customer.Id) // Use CustomerId instead of Username
                    {
                        orders.Add(order);
                        Console.WriteLine($"Order found and added: {order.Id}");
                    }
                    else
                    {
                        Console.WriteLine($"Order not found or CustomerId mismatch: {orderId}");
                    }
                }
            }

            if (!orders.Any())
            {
                ViewBag.Message = "No orders found. Please check your order ID or contact support.";
                return View(new List<Order>());
            }

            ViewBag.Message = TempData["SuccessMessage"] ?? "Thank you for your purchase!";
            return View(orders);
        }
    }
}