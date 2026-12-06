using Advanced_Pet_Grooming.Data;
using Advanced_Pet_Grooming.Models;
using Advanced_Pet_Grooming.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using System.Text.Json;

namespace Advanced_Pet_Grooming.Controllers
{
    public class AccountController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly EmailService _emailService;

        public AccountController(ApplicationDbContext context, EmailService emailService)
        {
            _context = context;
            _emailService = emailService;
        }

        // =========================
        // DEV HELPER: STORE PLAIN-TEXT PASSWORD IN SESSION
        // =========================

        private void SaveDevPassword(string email, string plainPassword)
        {
            var json = HttpContext.Session.GetString("DevPlainPasswords");
            var map = string.IsNullOrEmpty(json)
                ? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
                : JsonSerializer.Deserialize<Dictionary<string, string>>(json)
                  ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            map[email] = plainPassword;
            HttpContext.Session.SetString("DevPlainPasswords", JsonSerializer.Serialize(map));
        }

        private bool IsValidPhone(string phone)
        {
            if (phone.Length < 10 || phone.Length > 11)
            {
                return false;
            }

            for (int i = 0; i < phone.Length; i++)
            {
                if (phone[i] < '0' || phone[i] > '9')
                {
                    return false;
                }
            }

            return true;
        }

        // =========================
        // CAPTCHA
        // =========================

        private string GenerateCaptchaCode()
        {
            string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
            string captcha = "";

            for (int i = 0; i < 6; i++)
            {
                int index = RandomNumberGenerator.GetInt32(chars.Length);
                captcha += chars[index];
            }

            return captcha;
        }

        private void SetCaptcha()
        {
            string captcha = GenerateCaptchaCode();

            HttpContext.Session.SetString("CaptchaCode", captcha);
            ViewBag.CaptchaCode = captcha;
        }

        // =========================
        // CUSTOMER REGISTRATION
        // =========================

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(Customer model, string password, IFormFile? profilePhoto)
        {
            string photoPath = !string.IsNullOrEmpty(model.profile_photo)
                ? model.profile_photo
                : "/images/default-avatar.png";

            if (profilePhoto != null && profilePhoto.Length > 0)
            {
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                var ext = Path.GetExtension(profilePhoto.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(ext))
                {
                    ViewBag.Error = "Invalid image format. Please upload a JPG, PNG, WEBP, or GIF file.";
                    model.profile_photo = photoPath;
                    return View(model);
                }

                var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "profiles");
                Directory.CreateDirectory(uploadsFolder);

                var uniqueFileName = $"{Guid.NewGuid()}{ext}";
                var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await profilePhoto.CopyToAsync(stream);
                }

                photoPath = $"/uploads/profiles/{uniqueFileName}";
            }

            model.profile_photo = photoPath;

            if (string.IsNullOrWhiteSpace(model.name) ||
                string.IsNullOrWhiteSpace(model.email) ||
                string.IsNullOrWhiteSpace(model.phone_no) ||
                string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Please fill in all required fields.";
                return View(model);
            }

            string email = model.email.Trim();
            string phone = model.phone_no.Trim();

            if (!IsValidPhone(phone))
            {
                ViewBag.Error = "Phone number must contain 10 to 11 digits only.";
                return View(model);
            }

            bool staffEmailExists = _context.Staffs.Any(s =>
                s.email.ToLower() == email.ToLower());

            if (staffEmailExists)
            {
                ViewBag.Error = "Email is already registered.";
                return View(model);
            }

            var existingCustomer = _context.Customers
                .FirstOrDefault(c =>
                    c.email.ToLower() == email.ToLower());

            if (existingCustomer != null)
            {
                if (existingCustomer.account_status == "Active")
                {
                    ViewBag.Error = "Email is already registered.";
                    return View(model);
                }

                if (existingCustomer.account_status != "Deleted")
                {
                    ViewBag.Error = "This account cannot be registered again.";
                    return View(model);
                }

                existingCustomer.name = model.name.Trim();
                existingCustomer.email = email;
                existingCustomer.phone_no = phone;
                existingCustomer.profile_photo = photoPath;
                existingCustomer.password_hash = BCrypt.Net.BCrypt.HashPassword(password);
                existingCustomer.account_status = "Active";
                existingCustomer.failed_login_attempts = 0;
                existingCustomer.locked_until = null;
                existingCustomer.reset_token = null;
                existingCustomer.reset_token_expiry = null;

                _context.SaveChanges();
                SaveDevPassword(email, password);

                TempData["Success"] = "Your previous account has been successfully restored! Please log in.";
                return RedirectToAction("Login");
            }

            Customer customer = new Customer
            {
                name = model.name.Trim(),
                email = email,
                phone_no = phone,
                profile_photo = photoPath,
                password_hash = BCrypt.Net.BCrypt.HashPassword(password),
                account_status = "Active",
                created_at = DateTime.Now,
                failed_login_attempts = 0,
                locked_until = null
            };

            _context.Customers.Add(customer);
            _context.SaveChanges();
            SaveDevPassword(email, password);

            TempData["Success"] = "Registration successful! Please log in.";
            return RedirectToAction("Login");
        }

        // =========================
        // LOGIN PAGE
        // =========================

        [HttpGet]
        public IActionResult Login()
        {
            SetCaptcha();
            return View();
        }

        // =========================
        // FORGOT PASSWORD PAGE
        // =========================

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(string email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                ViewBag.Error = "Please enter your email.";
                return View();
            }

            email = email.Trim();

            Customer? customer = _context.Customers
                .FirstOrDefault(c => c.email == email);

            if (customer == null)
            {
                ViewBag.Error = "Email address was not found.";
                return View();
            }

            string resetToken = Convert.ToHexString(
                RandomNumberGenerator.GetBytes(32));

            customer.reset_token = resetToken;
            customer.reset_token_expiry = DateTime.Now.AddMinutes(15);

            _context.SaveChanges();

            string? resetLink = Url.Action(
                "ResetPassword",
                "Account",
                new { token = resetToken },
                Request.Scheme
            );

            if (string.IsNullOrEmpty(resetLink))
            {
                ViewBag.Error = "Unable to generate reset link.";
                return View();
            }

            string emailBody = $@"
                <h2>Pet Grooming Appointment System</h2>
                <p>You requested to reset your password.</p>
                <p>Click the link below to reset your password:</p>
                <a href='{resetLink}'>Reset Password</a>
                <p>This link will expire in 15 minutes.</p>
            ";

            await _emailService.SendEmailAsync(
                email,
                "Pet Grooming System - Password Reset",
                emailBody
            );

            ViewBag.Message = "Password reset link has been sent to your email.";
            return View();
        }

        // =========================
        // RESET PASSWORD PAGE
        // =========================

        [HttpGet]
        public IActionResult ResetPassword(string token)
        {
            Customer? customer = _context.Customers
                .FirstOrDefault(c => c.reset_token == token);

            if (customer == null)
            {
                return Content("Invalid password reset link.");
            }

            if (customer.reset_token_expiry == null ||
                customer.reset_token_expiry < DateTime.Now)
            {
                return Content("This password reset link has expired.");
            }

            ViewBag.Token = token;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ResetPassword(
            string token,
            string newPassword,
            string confirmPassword)
        {
            Customer? customer = _context.Customers
                .FirstOrDefault(c => c.reset_token == token);

            if (customer == null)
            {
                ViewBag.Error = "Invalid reset link.";
                ViewBag.Token = token;
                return View();
            }

            if (customer.reset_token_expiry == null ||
                customer.reset_token_expiry < DateTime.Now)
            {
                ViewBag.Error = "Reset link has expired.";
                ViewBag.Token = token;
                return View();
            }

            if (string.IsNullOrWhiteSpace(newPassword) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                ViewBag.Error = "Please fill in both password fields.";
                ViewBag.Token = token;
                return View();
            }

            if (newPassword != confirmPassword)
            {
                ViewBag.Error = "Passwords do not match.";
                ViewBag.Token = token;
                return View();
            }

            customer.password_hash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            customer.reset_token = null;
            customer.reset_token_expiry = null;

            _context.SaveChanges();
            SaveDevPassword(customer.email, newPassword);

            TempData["Success"] = "Password reset successful! Please log in.";
            return RedirectToAction("Login");
        }

        // =========================
        // CUSTOMER / STAFF LOGIN
        // =========================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Login(
            string email,
            string password,
            string captchaAnswer)
        {
            string? correctCaptcha = HttpContext.Session.GetString("CaptchaCode");
            HttpContext.Session.Remove("CaptchaCode");

            if (string.IsNullOrWhiteSpace(captchaAnswer) ||
                string.IsNullOrEmpty(correctCaptcha) ||
                captchaAnswer.Trim().ToUpper() != correctCaptcha)
            {
                ViewBag.Error = "Incorrect CAPTCHA. Please try again.";
                SetCaptcha();
                return View();
            }

            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
            {
                ViewBag.Error = "Please enter your correct email and password.";
                SetCaptcha();
                return View();
            }

            email = email.Trim();

            // 1. STAFF / ADMIN / GROOMER LOGIN
            Staff? staff = _context.Staffs.FirstOrDefault(s => s.email == email);

            if (staff != null)
            {
                if (staff.account_status != "Active")
                {
                    ViewBag.Error = "Your account is inactive.";
                    SetCaptcha();
                    return View();
                }

                bool passwordCorrect = BCrypt.Net.BCrypt.Verify(password, staff.password_hash);

                if (passwordCorrect)
                {
                    HttpContext.Session.Clear();

                    HttpContext.Session.SetInt32("UserId", staff.staff_id);
                    HttpContext.Session.SetString("UserName", staff.staff_name);
                    HttpContext.Session.SetString("UserRole", staff.role);
                    HttpContext.Session.SetString("UserPhoto", string.IsNullOrEmpty(staff.profile_photo)
                        ? "/images/default-avatar.png"
                        : staff.profile_photo);
                    SaveDevPassword(email, password);

                    if (staff.role == "Admin")
                    {
                        return RedirectToAction("Dashboard", "AdminStaff");
                    }

                    return RedirectToAction("Index", "Home");
                }
                else
                {
                    ViewBag.Error = "Invalid email or password.";
                    SetCaptcha();
                    return View();
                }
            }

            // 2. CUSTOMER LOGIN
            Customer? customer = _context.Customers.FirstOrDefault(c => c.email == email);

            if (customer == null)
            {
                ViewBag.Error = "Invalid email or password.";
                SetCaptcha();
                return View();
            }

            if (customer.account_status != "Active")
            {
                ViewBag.Error = "Your account is inactive.";
                SetCaptcha();
                return View();
            }

            if (customer.locked_until.HasValue && customer.locked_until.Value > DateTime.Now)
            {
                ViewBag.Error = "Your account is temporarily locked. Please try again later.";
                SetCaptcha();
                return View();
            }

            if (customer.locked_until.HasValue && customer.locked_until.Value <= DateTime.Now)
            {
                customer.locked_until = null;
                customer.failed_login_attempts = 0;
            }

            bool customerPasswordCorrect = BCrypt.Net.BCrypt.Verify(password, customer.password_hash);

            if (!customerPasswordCorrect)
            {
                customer.failed_login_attempts++;

                if (customer.failed_login_attempts >= 3)
                {
                    customer.locked_until = DateTime.Now.AddMinutes(1);
                    customer.failed_login_attempts = 0;

                    _context.SaveChanges();

                    ViewBag.Error = "Too many failed attempts. Your account is locked for 1 minute.";
                    SetCaptcha();
                    return View();
                }

                _context.SaveChanges();

                ViewBag.Error = "Invalid email or password. Failed attempts: " + customer.failed_login_attempts + "/3";
                SetCaptcha();
                return View();
            }

            customer.failed_login_attempts = 0;
            customer.locked_until = null;

            _context.SaveChanges();

            HttpContext.Session.Clear();

            HttpContext.Session.SetInt32("UserId", customer.customer_id);
            HttpContext.Session.SetString("UserName", customer.name);
            HttpContext.Session.SetString("UserRole", "Customer");
            HttpContext.Session.SetString("UserPhoto", string.IsNullOrEmpty(customer.profile_photo)
                ? "/images/default-avatar.png"
                : customer.profile_photo);
            SaveDevPassword(email, password);

            return RedirectToAction("Index", "Home");
        }

        // =========================
        // UNIFIED PROFILE ENTRY POINT
        // =========================

        [HttpGet]
        public IActionResult Profile()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null || string.IsNullOrEmpty(role))
            {
                return RedirectToAction("Login", "Account");
            }

            if (role == "Customer")
            {
                var customer = _context.Customers.FirstOrDefault(c => c.customer_id == userId.Value);
                if (customer == null || customer.account_status != "Active")
                {
                    return RedirectToAction("Login", "Account");
                }

                var customerVm = new UnifiedProfileViewModel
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

                return View("UnifiedProfile", customerVm);
            }

            var staff = _context.Staffs.FirstOrDefault(s => s.staff_id == userId.Value);
            if (staff == null || staff.account_status != "Active")
            {
                return RedirectToAction("Login", "Account");
            }

            var staffVm = new UnifiedProfileViewModel
            {
                UserId = staff.staff_id,
                Name = staff.staff_name,
                Email = staff.email,
                PhoneNo = staff.phone_no,
                PhotoUrl = string.IsNullOrEmpty(staff.profile_photo)
                    ? "/images/default-avatar.png"
                    : staff.profile_photo,
                Role = staff.role,
                AccountStatus = staff.account_status
            };

            ViewBag.ProfileRole = role;
            return View("UnifiedProfile", staffVm);
        }

        // =========================
        // STAFF / GROOMER / ADMIN PROFILE EDIT
        // =========================

        [HttpGet]
        public IActionResult EditStaffProfile()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null || string.IsNullOrEmpty(role))
                return RedirectToAction("Login", "Account");

            if (role == "Customer")
                return RedirectToAction("Edit", "CustomerProfile");

            var staff = _context.Staffs.FirstOrDefault(s => s.staff_id == userId.Value);
            if (staff == null || staff.account_status != "Active")
                return RedirectToAction("Login", "Account");

            var vm = new UnifiedProfileViewModel
            {
                UserId = staff.staff_id,
                Name = staff.staff_name,
                Email = staff.email,
                PhoneNo = staff.phone_no,
                PhotoUrl = string.IsNullOrEmpty(staff.profile_photo)
                    ? "/images/default-avatar.png"
                    : staff.profile_photo,
                Role = staff.role,
                AccountStatus = staff.account_status
            };

            return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditStaffProfile(
            string staff_name,
            string email,
            string phone_no,
            IFormFile? profilePhoto)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null || string.IsNullOrEmpty(role))
                return RedirectToAction("Login", "Account");

            if (role == "Customer")
                return RedirectToAction("Edit", "CustomerProfile");

            var staff = _context.Staffs.FirstOrDefault(s => s.staff_id == userId.Value);
            if (staff == null || staff.account_status != "Active")
                return RedirectToAction("Login", "Account");

            var currentPhoto = string.IsNullOrEmpty(staff.profile_photo)
                ? "/images/default-avatar.png"
                : staff.profile_photo;

            var vm = new UnifiedProfileViewModel
            {
                UserId = staff.staff_id,
                Name = staff_name ?? staff.staff_name,
                Email = email ?? staff.email,
                PhoneNo = phone_no ?? staff.phone_no,
                PhotoUrl = currentPhoto,
                Role = staff.role,
                AccountStatus = staff.account_status
            };

            if (string.IsNullOrWhiteSpace(staff_name) ||
                string.IsNullOrWhiteSpace(email) ||
                string.IsNullOrWhiteSpace(phone_no))
            {
                ViewBag.Error = "Please fill in your name, email, and phone number.";
                return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
            }

            string cleanEmail = email.Trim();
            string cleanPhone = phone_no.Trim();

            if (!IsValidPhone(cleanPhone))
            {
                ViewBag.Error = "Phone number must contain 10 to 11 digits only.";
                return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
            }

            bool emailTakenByOtherStaff = _context.Staffs.Any(s =>
                s.staff_id != staff.staff_id && s.email.ToLower() == cleanEmail.ToLower());

            bool emailTakenByCustomer = _context.Customers.Any(c =>
                c.account_status != "Deleted" &&
                c.email.ToLower() == cleanEmail.ToLower());

            if (emailTakenByOtherStaff || emailTakenByCustomer)
            {
                ViewBag.Error = "That email address is already in use.";
                return View("~/Views/Shared/SharedEditProfile.cshtml", vm);
            }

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

                staff.profile_photo = $"/uploads/profiles/{uniqueFileName}";
            }

            staff.staff_name = staff_name.Trim();
            staff.email = cleanEmail;
            staff.phone_no = cleanPhone;

            await _context.SaveChangesAsync();

            HttpContext.Session.SetString("UserName", staff.staff_name);
            HttpContext.Session.SetString("UserPhoto", string.IsNullOrEmpty(staff.profile_photo)
                ? "/images/default-avatar.png"
                : staff.profile_photo);

            TempData["SuccessMessage"] = "Profile updated successfully.";
            return RedirectToAction("Profile", "Account");
        }

        // =========================
        // STAFF / GROOMER / ADMIN CHANGE PASSWORD
        // =========================

        [HttpGet]
        public IActionResult ChangeStaffPassword()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null || string.IsNullOrEmpty(role))
                return RedirectToAction("Login", "Account");

            if (role == "Customer")
                return RedirectToAction("ChangePassword", "CustomerProfile");

            var staff = _context.Staffs.FirstOrDefault(s => s.staff_id == userId.Value);
            if (staff == null || staff.account_status != "Active")
                return RedirectToAction("Login", "Account");

            var vm = new UnifiedProfileViewModel
            {
                UserId = staff.staff_id,
                Name = staff.staff_name,
                Email = staff.email,
                PhoneNo = staff.phone_no,
                PhotoUrl = string.IsNullOrEmpty(staff.profile_photo)
                    ? "/images/default-avatar.png"
                    : staff.profile_photo,
                Role = staff.role,
                AccountStatus = staff.account_status
            };

            return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult ChangeStaffPassword(string currentPassword, string newPassword, string confirmPassword)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null || string.IsNullOrEmpty(role))
                return RedirectToAction("Login", "Account");

            if (role == "Customer")
                return RedirectToAction("ChangePassword", "CustomerProfile");

            var staff = _context.Staffs.FirstOrDefault(s => s.staff_id == userId.Value);
            if (staff == null || staff.account_status != "Active")
                return RedirectToAction("Login", "Account");

            var vm = new UnifiedProfileViewModel
            {
                UserId = staff.staff_id,
                Name = staff.staff_name,
                Email = staff.email,
                PhoneNo = staff.phone_no,
                PhotoUrl = string.IsNullOrEmpty(staff.profile_photo)
                    ? "/images/default-avatar.png"
                    : staff.profile_photo,
                Role = staff.role,
                AccountStatus = staff.account_status
            };

            if (string.IsNullOrWhiteSpace(currentPassword) ||
                string.IsNullOrWhiteSpace(newPassword) ||
                string.IsNullOrWhiteSpace(confirmPassword))
            {
                ViewBag.Error = "Please fill in all password fields.";
                return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
            }

            if (!BCrypt.Net.BCrypt.Verify(currentPassword, staff.password_hash))
            {
                ViewBag.Error = "Current password is incorrect.";
                return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
            }

            if (newPassword != confirmPassword)
            {
                ViewBag.Error = "New password and confirmation do not match.";
                return View("~/Views/Shared/SharedChangePassword.cshtml", vm);
            }

            staff.password_hash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            _context.SaveChanges();
            SaveDevPassword(staff.email, newPassword);

            TempData["SuccessMessage"] = "Password changed successfully.";
            return RedirectToAction("Profile", "Account");
        }

        // =========================
        // LOGOUT
        // =========================

        [HttpGet]
        public IActionResult Logout()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [ActionName("Logout")]
        public IActionResult LogoutConfirmed()
        {
            HttpContext.Session.Clear();
            return RedirectToAction("Index", "Home");
        }
    }
}