using Advanced_Pet_Grooming.Data;
using Advanced_Pet_Grooming.Models;
using Microsoft.AspNetCore.Mvc;

namespace Advanced_Pet_Grooming.Controllers
{
    public class CustomerProfileController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CustomerProfileController(ApplicationDbContext context)
        {
            _context = context;
        }

        private UnifiedProfileViewModel BuildCustomerViewModel(Customer customer)
        {
            return new UnifiedProfileViewModel
            {
                UserId = customer.customer_id,
                Name = customer.name,
                Email = customer.email,
                PhoneNo = customer.phone_no,
                PhotoUrl = string.IsNullOrEmpty(customer.profile_photo)
                    ? "/images/default-avatar.png"
                    : customer.profile_photo,
                Role = "Customer",
                AccountStatus = customer.account_status
            };
        }

        // Redirect /CustomerProfile directly to the unified /Account/Profile page
        public IActionResult Index()
        {
            int? customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null ||
                HttpContext.Session.GetString("UserRole") != "Customer")
            {
                return RedirectToAction("Login", "Account");
            }

            return RedirectToAction("Profile", "Account");
        }

        // GET: Edit Customer Profile
        [HttpGet]
        public IActionResult Edit()
        {
            int? customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null ||
                HttpContext.Session.GetString("UserRole") != "Customer")
            {
                return RedirectToAction("Login", "Account");
            }

            var customer = _context.Customers
                .FirstOrDefault(c => c.customer_id == customerId);

            if (customer == null || customer.account_status != "Active")
            {
                return RedirectToAction("Login", "Account");
            }

            var vm = BuildCustomerViewModel(customer);
            return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
        }

        // POST: Save Customer Profile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(string name, string email, string phone_no, IFormFile? profilePhoto)
        {
            int? customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null ||
                HttpContext.Session.GetString("UserRole") != "Customer")
            {
                return RedirectToAction("Login", "Account");
            }

            var customer = _context.Customers
                .FirstOrDefault(c => c.customer_id == customerId);

            if (customer == null || customer.account_status != "Active")
            {
                return RedirectToAction("Login", "Account");
            }

            // Keep entered values when validation fails
            customer.name = name?.Trim() ?? "";
            customer.email = email?.Trim() ?? "";
            customer.phone_no = phone_no?.Trim() ?? "";

            var vm = BuildCustomerViewModel(customer);

            // Check required fields
            if (string.IsNullOrWhiteSpace(customer.name) ||
                string.IsNullOrWhiteSpace(customer.email) ||
                string.IsNullOrWhiteSpace(customer.phone_no))
            {
                ViewBag.Error = "All fields are required.";
                return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
            }

            // Check email format
            if (!new System.ComponentModel.DataAnnotations.EmailAddressAttribute()
                .IsValid(customer.email))
            {
                ViewBag.Error = "Please enter a valid email address.";
                return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
            }

            // Check phone number
            if (customer.phone_no.Length < 10 ||
                customer.phone_no.Length > 11 ||
                !customer.phone_no.All(char.IsDigit))
            {
                ViewBag.Error = "Phone number must contain 10 to 11 digits only.";
                return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
            }

            // Check duplicate Customer email (excluding soft-deleted accounts)
            bool customerEmailExists = _context.Customers.Any(c =>
                c.customer_id != customerId &&
                c.account_status != "Deleted" &&
                c.email.ToLower() == customer.email.ToLower());

            // Check duplicate Staff email
            bool staffEmailExists = _context.Staffs.Any(s =>
                s.email.ToLower() == customer.email.ToLower());

            if (customerEmailExists || staffEmailExists)
            {
                ViewBag.Error = "This email address is already registered.";
                return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
            }

            // Save uploaded profile photo if provided
            if (profilePhoto != null && profilePhoto.Length > 0)
            {
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                var ext = Path.GetExtension(profilePhoto.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(ext))
                {
                    ViewBag.Error = "Invalid image format. Please upload a JPG, PNG, WEBP, or GIF file.";
                    return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
                }

                var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "profiles");
                Directory.CreateDirectory(uploadsFolder);

                var uniqueFileName = $"{Guid.NewGuid()}{ext}";
                var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await profilePhoto.CopyToAsync(stream);
                }

                customer.profile_photo = $"/uploads/profiles/{uniqueFileName}";
            }

            // Save updated information
            await _context.SaveChangesAsync();

            // Update Session username and photo so navbar refreshes immediately
            HttpContext.Session.SetString("UserName", customer.name);
            HttpContext.Session.SetString("UserPhoto", string.IsNullOrEmpty(customer.profile_photo)
                ? "/images/default-avatar.png"
                : customer.profile_photo);

            TempData["SuccessMessage"] = "Profile updated successfully!";
            return RedirectToAction("Profile", "Account");
        }

        // GET: Change Password
        [HttpGet]
        public IActionResult ChangePassword()
        {
            int? customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null ||
                HttpContext.Session.GetString("UserRole") != "Customer")
            {
                return RedirectToAction("Login", "Account");
            }

            var customer = _context.Customers
                .FirstOrDefault(c => c.customer_id == customerId);

            if (customer == null || customer.account_status != "Active")
            {
                return RedirectToAction("Login", "Account");
            }

            var vm = BuildCustomerViewModel(customer);
            return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
        }

        // POST: Change Password
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(
            string currentPassword,
            string newPassword,
            string confirmPassword)
        {
            int? customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null ||
                HttpContext.Session.GetString("UserRole") != "Customer")
            {
                return RedirectToAction("Login", "Account");
            }

            var customer = _context.Customers
                .FirstOrDefault(c => c.customer_id == customerId);

            if (customer == null || customer.account_status != "Active")
            {
                return RedirectToAction("Login", "Account");
            }

            var vm = BuildCustomerViewModel(customer);

            if (string.IsNullOrWhiteSpace(currentPassword) ||
                string.IsNullOrWhiteSpace(newPassword) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                ViewBag.Error = "All password fields are required.";
                return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
            }

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, customer.password_hash))
            {
                ViewBag.Error = "Current password is incorrect.";
                return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
            }

            if (newPassword.Length < 6)
            {
                ViewBag.Error = "New password must be at least 6 characters long.";
                return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
            }

            if (newPassword != confirmPassword)
            {
                ViewBag.Error = "New password and confirm password do not match.";
                return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
            }

            if (currentPassword == newPassword)
            {
                ViewBag.Error = "New password cannot be the same as your current password.";
                return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
            }

            customer.password_hash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Password changed successfully!";
            return RedirectToAction("Profile", "Account");
        }

        // GET: Confirm Delete Account
        [HttpGet]
        public IActionResult Delete()
        {
            int? customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null ||
                HttpContext.Session.GetString("UserRole") != "Customer")
            {
                return RedirectToAction("Login", "Account");
            }

            var customer = _context.Customers
                .FirstOrDefault(c => c.customer_id == customerId);

            if (customer == null || customer.account_status != "Active")
            {
                return RedirectToAction("Login", "Account");
            }

            return View(customer);
        }

        // POST: Delete Customer Account
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult DeleteConfirmed(string confirmText)
        {
            int? customerId = HttpContext.Session.GetInt32("UserId");

            if (customerId == null ||
                HttpContext.Session.GetString("UserRole") != "Customer")
            {
                return RedirectToAction("Login", "Account");
            }

            if (string.IsNullOrWhiteSpace(confirmText) ||
                !confirmText.Trim().Equals("CONFIRM", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Please type CONFIRM to delete your account.";
                return RedirectToAction("Delete");
            }

            var customer = _context.Customers
                .FirstOrDefault(c => c.customer_id == customerId);

            if (customer == null || customer.account_status != "Active")
            {
                return RedirectToAction("Login", "Account");
            }

            // Soft Delete: Keep Customer records in Database
            customer.account_status = "Deleted";

            _context.SaveChanges();

            // Clear login session
            HttpContext.Session.Clear();

            return RedirectToAction("Login", "Account");
        }
    }
}