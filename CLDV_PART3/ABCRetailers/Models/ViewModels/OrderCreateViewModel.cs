

using System.ComponentModel.DataAnnotations;
using System.Collections.Generic;

namespace ABCRetailers.Models.ViewModels
{
    public class OrderCreateViewModel
    {
        [Required]
        [Display(Name = "Customer")]
        public string CustomerUsername { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Customer ID")]
        public string CustomerId { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Product")]
        public string ProductId { get; set; } = string.Empty;

        [Required]
        [Display(Name = "Quantity")]
        [Range(1, int.MaxValue, ErrorMessage = "Quantity must be at least 1")]
        public int Quantity { get; set; }

        [Required]
        [Display(Name = "Shipping Address")]
        public string ShippingAddress { get; set; } = string.Empty;

        [Display(Name = "Order Status")]
        public string Status { get; set; } = "PENDING";

        // For dropdown lists
        public List<User> Customers { get; set; } = new List<User>();
        public List<Product> Products { get; set; } = new List<Product>();

        // Additional useful properties
        [Display(Name = "Special Instructions")]
        public string SpecialInstructions { get; set; } = string.Empty;

        [Display(Name = "Contact Phone")]
        [Phone(ErrorMessage = "Invalid phone number")]
        public string ContactPhone { get; set; } = string.Empty;
    }

    public class OrderViewModel
    {
        public int OrderId { get; set; }

        [Display(Name = "Customer Username")]
        public string CustomerUsername { get; set; } = string.Empty;

        [Display(Name = "Order Date")]
        public DateTime OrderDate { get; set; }

        [Display(Name = "Total Amount")]
        [DataType(DataType.Currency)]
        public decimal TotalAmount { get; set; }

        public string Status { get; set; } = string.Empty;

        [Display(Name = "Shipping Address")]
        public string ShippingAddress { get; set; } = string.Empty;

        public List<OrderItemViewModel> OrderItems { get; set; } = new List<OrderItemViewModel>();

        // Status tracking
        [Display(Name = "Processed Date")]
        public DateTime? ProcessedDate { get; set; }

        [Display(Name = "Shipped Date")]
        public DateTime? ShippedDate { get; set; }

        [Display(Name = "Delivered Date")]
        public DateTime? DeliveredDate { get; set; }
    }

    public class OrderItemViewModel
    {
        public string ProductId { get; set; } = string.Empty;

        [Display(Name = "Product Name")]
        public string ProductName { get; set; } = string.Empty;

        public int Quantity { get; set; }

        [Display(Name = "Unit Price")]
        [DataType(DataType.Currency)]
        public decimal UnitPrice { get; set; }

        [Display(Name = "Subtotal")]
        [DataType(DataType.Currency)]
        public decimal Subtotal => Quantity * UnitPrice;

        public string ImageUrl { get; set; } = string.Empty;
    }
}