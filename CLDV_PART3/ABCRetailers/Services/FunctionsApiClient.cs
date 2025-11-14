using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ABCRetailers.Models;

namespace ABCRetailers.Services;

public class FunctionsApiClient : IFunctionsApi
{
    private readonly HttpClient _http;
    private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

    // Centralize your Function routes here
    private const string CustomersRoute = "customers";
    private const string ProductsRoute = "products";
    private const string OrdersRoute = "orders";
    private const string UploadsRoute = "uploads/proof-of-payment"; // multipart

    public FunctionsApiClient(IHttpClientFactory factory)
    {
        _http = factory.CreateClient("Functions"); // BaseAddress set in Program.cs
    }

    // ---------- Helpers ----------
    private static HttpContent JsonBody(object obj)
        => new StringContent(JsonSerializer.Serialize(obj, _json), Encoding.UTF8, "application/json");

    private static async Task<T> ReadJsonAsync<T>(HttpResponseMessage resp)
    {
        if (!resp.IsSuccessStatusCode)
        {
            // Read the error response from the Azure Function
            var errorContent = await resp.Content.ReadAsStringAsync();
            Console.WriteLine($"=== AZURE FUNCTION ERROR ===");
            Console.WriteLine($"Status Code: {resp.StatusCode}");
            Console.WriteLine($"Error Response: {errorContent}");
            Console.WriteLine($"Request URL: {resp.RequestMessage?.RequestUri}");
            throw new HttpRequestException($"Azure Function returned {resp.StatusCode}: {errorContent}");
        }

        var stream = await resp.Content.ReadAsStreamAsync();
        var data = await JsonSerializer.DeserializeAsync<T>(stream, _json);
        return data!;
    }

    // ---------- Customers ----------
    public async Task<List<Customer>> GetCustomersAsync()
        => await ReadJsonAsync<List<Customer>>(await _http.GetAsync(CustomersRoute));

    public async Task<Customer?> GetCustomerAsync(string id)
    {
        var resp = await _http.GetAsync($"{CustomersRoute}/{id}");
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        return await ReadJsonAsync<Customer>(resp);
    }

    public async Task<Customer> CreateCustomerAsync(Customer c)
        => await ReadJsonAsync<Customer>(await _http.PostAsync(CustomersRoute, JsonBody(new
        {
            name = c.Name,
            surname = c.Surname,
            username = c.Username,
            email = c.Email,
            shippingAddress = c.ShippingAddress
        })));

    public async Task<Customer> UpdateCustomerAsync(string id, Customer c)
        => await ReadJsonAsync<Customer>(await _http.PutAsync($"{CustomersRoute}/{id}", JsonBody(new
        {
            name = c.Name,
            surname = c.Surname,
            username = c.Username,
            email = c.Email,
            shippingAddress = c.ShippingAddress
        })));

    public async Task DeleteCustomerAsync(string id)
        => (await _http.DeleteAsync($"{CustomersRoute}/{id}")).EnsureSuccessStatusCode();

    // ---------- Products ----------
    public async Task<List<Product>> GetProductsAsync()
        => await ReadJsonAsync<List<Product>>(await _http.GetAsync(ProductsRoute));

    public async Task<Product?> GetProductAsync(string id)
    {
        var resp = await _http.GetAsync($"{ProductsRoute}/{id}");
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        return await ReadJsonAsync<Product>(resp);
    }

    public async Task<Product> CreateProductAsync(Product p, IFormFile? imageFile)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(p.ProductName), "ProductName");
        form.Add(new StringContent(p.Description ?? string.Empty), "Description");
        form.Add(new StringContent(p.Price.ToString(System.Globalization.CultureInfo.InvariantCulture)), "Price");
        form.Add(new StringContent(p.StockAvailable.ToString(System.Globalization.CultureInfo.InvariantCulture)), "StockAvailable");
        if (!string.IsNullOrWhiteSpace(p.ImageUrl)) form.Add(new StringContent(p.ImageUrl), "ImageUrl");
        if (imageFile is not null && imageFile.Length > 0)
        {
            var file = new StreamContent(imageFile.OpenReadStream());
            file.Headers.ContentType = new MediaTypeHeaderValue(imageFile.ContentType ?? "application/octet-stream");
            form.Add(file, "ImageFile", imageFile.FileName);
        }
        return await ReadJsonAsync<Product>(await _http.PostAsync(ProductsRoute, form));
    }

    public async Task<Product> UpdateProductAsync(string id, Product p, IFormFile? imageFile)
    {
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(p.ProductName), "ProductName");
        form.Add(new StringContent(p.Description ?? string.Empty), "Description");
        form.Add(new StringContent(p.Price.ToString(System.Globalization.CultureInfo.InvariantCulture)), "Price");
        form.Add(new StringContent(p.StockAvailable.ToString(System.Globalization.CultureInfo.InvariantCulture)), "StockAvailable");
        if (!string.IsNullOrWhiteSpace(p.ImageUrl)) form.Add(new StringContent(p.ImageUrl), "ImageUrl");
        if (imageFile is not null && imageFile.Length > 0)
        {
            var file = new StreamContent(imageFile.OpenReadStream());
            file.Headers.ContentType = new MediaTypeHeaderValue(imageFile.ContentType ?? "application/octet-stream");
            form.Add(file, "ImageFile", imageFile.FileName);
        }
        return await ReadJsonAsync<Product>(await _http.PutAsync($"{ProductsRoute}/{id}", form));
    }


    // Add this method to find customer by username (not RowKey)
    public async Task<Customer?> GetCustomerByUsernameAsync(string username)
    {
        try
        {
            var customers = await GetCustomersAsync();
            return customers.FirstOrDefault(c =>
                c.Username.Equals(username, StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error finding customer by username '{username}': {ex.Message}");
            return null;
        }
    }

    public async Task DeleteProductAsync(string id)
        => (await _http.DeleteAsync($"{ProductsRoute}/{id}")).EnsureSuccessStatusCode();

    // ---------- Orders (use DTOs → map to enum) ----------
    public async Task<List<Order>> GetOrdersAsync()
    {
        var dtos = await ReadJsonAsync<List<OrderDto>>(await _http.GetAsync(OrdersRoute));
        return dtos.Select(ToOrder).ToList();
    }

    public async Task<Order?> GetOrderAsync(string id)
    {
        var resp = await _http.GetAsync($"{OrdersRoute}/{id}");
        if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        var dto = await ReadJsonAsync<OrderDto>(resp);
        return ToOrder(dto);
    }

    public async Task<Order> CreateOrderAsync(string customerId, string productId, int quantity)
    {
        try
        {
            Console.WriteLine($"=== SENDING ORDER REQUEST ===");
            Console.WriteLine($"CustomerId: {customerId}");
            Console.WriteLine($"ProductId: {productId}");
            Console.WriteLine($"Quantity: {quantity}");

            // Try approach 1: camelCase (current)
            try
            {
                var payload1 = new { customerId, productId, quantity };
                var jsonPayload = JsonSerializer.Serialize(payload1, _json);
                Console.WriteLine($"Payload JSON (camelCase): {jsonPayload}");

                var content = JsonBody(payload1);
                var response = await _http.PostAsync(OrdersRoute, content);

                Console.WriteLine($"Response Status: {response.StatusCode}");

                var dto = await ReadJsonAsync<OrderDto>(response);
                Console.WriteLine($"Order created successfully: {dto.Id}");
                return ToOrder(dto);
            }
            catch (HttpRequestException ex) when (ex.Message.Contains("400"))
            {
                Console.WriteLine("Approach 1 (camelCase) failed, trying Approach 2 (PascalCase)...");

                // Try approach 2: PascalCase
                var payload2 = new { CustomerId = customerId, ProductId = productId, Quantity = quantity };
                var jsonPayload2 = JsonSerializer.Serialize(payload2, _json);
                Console.WriteLine($"Payload JSON (PascalCase): {jsonPayload2}");

                var dto = await ReadJsonAsync<OrderDto>(await _http.PostAsync(OrdersRoute, JsonBody(payload2)));
                Console.WriteLine($"Order created successfully with PascalCase: {dto.Id}");
                return ToOrder(dto);
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"=== CREATE ORDER EXCEPTION ===");
            Console.WriteLine($"Exception: {ex.Message}");
            Console.WriteLine($"Stack Trace: {ex.StackTrace}");
            throw;
        }
    }

    public async Task UpdateOrderStatusAsync(string id, string newStatus)
    {
        var payload = new { status = newStatus };
        (await _http.PatchAsync($"{OrdersRoute}/{id}/status", JsonBody(payload))).EnsureSuccessStatusCode();
    }

    public async Task DeleteOrderAsync(string id)
        => (await _http.DeleteAsync($"{OrdersRoute}/{id}")).EnsureSuccessStatusCode();

    // ---------- Uploads ----------
    public async Task<string> UploadProofOfPaymentAsync(IFormFile file, string? orderId, string? customerName)
    {
        using var form = new MultipartFormDataContent();
        var sc = new StreamContent(file.OpenReadStream());
        sc.Headers.ContentType = new MediaTypeHeaderValue(file.ContentType ?? "application/octet-stream");
        form.Add(sc, "ProofOfPayment", file.FileName);
        if (!string.IsNullOrWhiteSpace(orderId)) form.Add(new StringContent(orderId), "OrderId");
        if (!string.IsNullOrWhiteSpace(customerName)) form.Add(new StringContent(customerName), "CustomerName");

        var resp = await _http.PostAsync(UploadsRoute, form);
        resp.EnsureSuccessStatusCode();

        var doc = await ReadJsonAsync<Dictionary<string, string>>(resp);
        return doc.TryGetValue("fileName", out var name) ? name : file.FileName;
    }

    // ---------- Test Method ----------
    public async Task<string> TestOrderEndpoint()
    {
        try
        {
            // Simple test request
            var testPayload = new { test = "hello" };
            var response = await _http.PostAsync(OrdersRoute, JsonBody(testPayload));
            var content = await response.Content.ReadAsStringAsync();
            return $"Status: {response.StatusCode}, Response: {content}";
        }
        catch (Exception ex)
        {
            return $"Error: {ex.Message}";
        }
    }

    // ---------- Mapping ----------
    private static Order ToOrder(OrderDto d)
    {
        var status = Enum.TryParse<OrderStatus>(d.Status, ignoreCase: true, out var s)
            ? s : OrderStatus.Submitted;

        return new Order
        {
            Id = d.Id,
            CustomerId = d.CustomerId,
            Username = d.Username, // ADD THIS LINE
            ProductId = d.ProductId,
            ProductName = d.ProductName,
            Quantity = d.Quantity,
            UnitPrice = d.UnitPrice,
            OrderDateUtc = d.OrderDateUtc,
            Status = status
        };
    }

    // Update the OrderDto to include Username
    private sealed record OrderDto(
        string Id,
        string CustomerId,
        string Username, // ADD THIS LINE
        string ProductId,
        string ProductName,
        int Quantity,
        decimal UnitPrice,
        DateTimeOffset OrderDateUtc,
        string Status);
}
