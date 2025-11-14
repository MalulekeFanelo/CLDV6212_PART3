using System.ComponentModel.DataAnnotations;

namespace ABCRetailers.Models.ViewModels
{
    public class CartItemViewModel
    {
        public string ProductId { get; set; } = string.Empty;

        [Display(Name = "Product Name")]
        public string ProductName { get; set; } = string.Empty;

        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1")]
        public int Quantity { get; set; }

        [Display(Name = "Price")]
        [DataType(DataType.Currency)]
        public decimal UnitPrice { get; set; }

        [Display(Name = "Subtotal")]
        [DataType(DataType.Currency)]
        public decimal Subtotal => Quantity * UnitPrice;

        // Additional properties that might be useful
        public string ImageUrl { get; set; } = string.Empty;
        public int AvailableStock { get; set; }
        public int CartItemId { get; set; } // For identifying cart items for removal
    }

    public class CartPageViewModel
    {
        public List<CartItemViewModel> CartItems { get; set; } = new List<CartItemViewModel>();

        [Display(Name = "Total Amount")]
        [DataType(DataType.Currency)]
        public decimal TotalAmount => CartItems.Sum(item => item.Subtotal);

        public int TotalItems => CartItems.Sum(item => item.Quantity);

        [Required(ErrorMessage = "Shipping address is required")]
        [Display(Name = "Shipping Address")]
        public string ShippingAddress { get; set; } = string.Empty;

        // Customer information
        public string CustomerUsername { get; set; } = string.Empty;
        public string CustomerEmail { get; set; } = string.Empty;
    }
}