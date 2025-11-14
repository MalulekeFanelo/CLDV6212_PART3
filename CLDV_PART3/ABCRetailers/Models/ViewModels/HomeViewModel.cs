namespace ABCRetailers.Models.ViewModels
{
    public class HomeViewModel
    {
        public List<Product> FeaturedProducts { get; set; } = new List<Product>();
        public int CustomerCount { get; set; }
        public int ProductCount { get; set; }
        public int OrderCount { get; set; }

        // Additional properties for enhanced dashboard
        public int PendingOrdersCount { get; set; }
        public decimal MonthlyRevenue { get; set; }
        public int LowStockProductsCount { get; set; }

        // Recent activity
        public List<Order> RecentOrders { get; set; } = new List<Order>();
        public List<Product> NewArrivals { get; set; } = new List<Product>();

        // For admin vs customer view
        public bool IsAdmin { get; set; }
        public string WelcomeMessage { get; set; } = string.Empty;
    }
}