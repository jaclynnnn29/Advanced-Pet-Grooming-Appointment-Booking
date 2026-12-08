namespace Advanced_Pet_Grooming.Models
{
    public class AdminDashboardViewModel
    {
        // Summary Counts
        public int TotalActiveCustomers { get; set; }
        public int TotalActiveStaff { get; set; }
        public int TotalActivePets { get; set; }
        public int TotalAppointments { get; set; }
        public int PendingAppointments { get; set; }
        public int CompletedAppointments { get; set; }
        public int CancelledAppointments { get; set; }
        public int ActiveAnnouncements { get; set; }
        public decimal TotalRevenue { get; set; }
        public int PaidPaymentsCount { get; set; }

        // Discount & Payment Method Ratio Metrics
        public decimal TotalDiscount { get; set; }
        public int CashPaymentCount { get; set; }
        public int CardPaymentCount { get; set; }

        // Recent Lists for Quick Overview
        public List<Appointment> RecentAppointments { get; set; } = new();
        public List<Announcement> ActiveAnnouncementList { get; set; } = new();
    }
}