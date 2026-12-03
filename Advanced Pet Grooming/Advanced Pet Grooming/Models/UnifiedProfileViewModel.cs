namespace Advanced_Pet_Grooming.Models
{
    public class UnifiedProfileViewModel
    {
        public int UserId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNo { get; set; } = string.Empty;
        public string PhotoUrl { get; set; } = "/images/default-avatar.png";
        public string Role { get; set; } = string.Empty;
        public string AccountStatus { get; set; } = "Active";
        public bool IsCustomer => Role == "Customer";
    }
}