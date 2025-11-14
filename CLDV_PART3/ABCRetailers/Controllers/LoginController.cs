using ABCRetailers.Data;
using ABCRetailers.Models;
using ABCRetailers.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using System.Security.Claims;

namespace ABCRetailers.Controllers
{
    public class LoginController : Controller
    {
        private readonly AuthDbContext _context;

        public LoginController(AuthDbContext context)
        {
            _context = context;
        }

        // GET: /Login/Register
        [AllowAnonymous]
        public IActionResult Register()
        {
            return View(new RegistrationViewModel());
        }

        // POST: /Login/Register
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegistrationViewModel model)
        {
            if (!ModelState.IsValid)
            {
                Console.WriteLine("Model validation failed");
                foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                {
                    Console.WriteLine($"Validation error: {error.ErrorMessage}");
                }
                return View(model);
            }

            try
            {
                Console.WriteLine($"Starting registration for user: {model.Username}");

                // Check if username already exists
                var existingUser = await _context.Users
                    .FirstOrDefaultAsync(u => u.Username == model.Username);

                if (existingUser != null)
                {
                    ModelState.AddModelError("Username", "Username already exists");
                    Console.WriteLine("Username already exists");
                    return View(model);
                }

                // Check if email already exists
                var existingEmail = await _context.Users
                    .FirstOrDefaultAsync(u => u.Email == model.Email);

                if (existingEmail != null)
                {
                    ModelState.AddModelError("Email", "Email already registered");
                    Console.WriteLine("Email already exists");
                    return View(model);
                }

                // Create new user with ALL fields
                var user = new User
                {
                    Username = model.Username,
                    Email = model.Email,
                    FirstName = model.FirstName,
                    LastName = model.LastName,
                    PasswordHash = model.Password, // TODO: Hash this password
                    Role = model.Role,
                    PhoneNumber = model.PhoneNumber,
                    ShippingAddress = model.ShippingAddress,
                    City = model.City,
                    ZipCode = model.ZipCode,
                    
                };

                Console.WriteLine($"Creating user: {user.Username} with role: {user.Role}");

                _context.Users.Add(user);
                var result = await _context.SaveChangesAsync();

                Console.WriteLine($"SaveChangesAsync completed. Result: {result}");

                if (result > 0)
                {
                    TempData["Success"] = "Registration successful! Please login with your credentials.";
                    Console.WriteLine("Registration successful - redirecting to login");
                    return RedirectToAction("Login", "Login");
                }
                else
                {
                    TempData["Error"] = "Registration failed. Please try again.";
                    Console.WriteLine("Registration failed - no rows affected");
                    return View(model);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during registration: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                Console.WriteLine($"Inner exception: {ex.InnerException?.Message}");

                TempData["Error"] = $"Error during registration: {ex.Message}";
                return View(model);
            }
        }
        // GET: /Login/Login
        [AllowAnonymous]
        public IActionResult Login()
        {
            return View(new LoginViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            Console.WriteLine($"=== LOGIN ATTEMPT ===");
            Console.WriteLine($"Username: {model.Username}");
            Console.WriteLine($"Password: {model.Password}");
            Console.WriteLine($"ModelState IsValid: {ModelState.IsValid}");

            if (!ModelState.IsValid)
            {
                Console.WriteLine("Model validation failed");
                foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                {
                    Console.WriteLine($"Validation error: {error.ErrorMessage}");
                }
                return View(model);
            }

            try
            {
                Console.WriteLine("Searching for user in database...");

                // Find user by username and password
                var user = await _context.Users
                    .FirstOrDefaultAsync(u => u.Username == model.Username && u.PasswordHash == model.Password);

                if (user != null)
                {
                    Console.WriteLine($"User found: {user.Username}, Role: {user.Role}");

                    // Set session variables
                    HttpContext.Session.SetString("Username", user.Username);
                    HttpContext.Session.SetString("Role", user.Role);

                    // Create claims and sign in with authentication cookie
                    var claims = new List<Claim>
            {
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role)
            };

                    var claimsIdentity = new ClaimsIdentity(claims, "Cookies");
                    var claimsPrincipal = new ClaimsPrincipal(claimsIdentity);

                    await HttpContext.SignInAsync("Cookies", claimsPrincipal);

                    Console.WriteLine("Authentication successful, redirecting...");
                    TempData["Success"] = $"Welcome back, {user.Username}!";

                    // Redirect based on role
                    if (user.Role == "Admin")
                        return RedirectToAction("AdminDashboard", "Home");
                    else
                        return RedirectToAction("CustomerDashboard", "Home");
                }
                else
                {
                    Console.WriteLine("User not found or invalid credentials");
                    ModelState.AddModelError("", "Invalid username or password");
                    return View(model);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error during login: {ex.Message}");
                Console.WriteLine($"Stack trace: {ex.StackTrace}");
                ModelState.AddModelError("", $"Error during login: {ex.Message}");
                return View(model);
            }
        }








        // POST: /Login/Logout
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Logout()
        {
            HttpContext.Session.Clear();
            TempData["Success"] = "You have been logged out successfully.";
            return RedirectToAction("Index", "Home");
        }
        // GET: /Login/AccessDenied
        [AllowAnonymous]
        public IActionResult AccessDenied()
        {
            return View();
        }
    }
}