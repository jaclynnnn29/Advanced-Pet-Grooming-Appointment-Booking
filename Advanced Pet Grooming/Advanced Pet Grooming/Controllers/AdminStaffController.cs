using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Advanced_Pet_Grooming.Data;
using Advanced_Pet_Grooming.Models;

namespace Advanced_Pet_Grooming.Controllers
{
    public class AdminStaffController : Controller
    {
        private readonly ApplicationDbContext _context;

        public AdminStaffController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Helper: Verify Admin session (matches "UserRole" in _Layout.cshtml & AccountController)
        private bool IsAdmin()
        {
            return HttpContext.Session.GetString("UserRole") == "Admin";
        }

        // ADMIN DASHBOARD OVERVIEW
        [HttpGet]
        public async Task<IActionResult> Dashboard()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var today = DateTime.Today;

            int totalActiveCustomers = await _context.Customers
                .CountAsync(c => c.account_status == "Active");

            int totalActiveStaff = await _context.Staffs
                .CountAsync(s => s.account_status == "Active");

            int totalActivePets = await _context.Pets
                .CountAsync(p => !p.is_deleted);

            int totalAppointments = await _context.Appointments
                .CountAsync();

            int pendingAppointments = await _context.Appointments
                .CountAsync(a => a.appointment_status == "Pending");

            int completedAppointments = await _context.Appointments
                .CountAsync(a => a.appointment_status == "Completed");

            int cancelledAppointments = await _context.Appointments
                .CountAsync(a => a.appointment_status == "Cancelled");

            int activeAnnouncements = await _context.Announcements
                .CountAsync(a => a.Status == "Active" && a.StartDate <= today && a.EndDate >= today);

            var validPaidStatuses = new[] { "paid", "completed", "success" };

            var paidPayments = await _context.Payments
                .Where(p => p.payment_status != null &&
                            validPaidStatuses.Contains(p.payment_status.Trim().ToLower()))
                .ToListAsync();

            decimal totalRevenue = paidPayments.Sum(p => p.total_amount);
            int paidPaymentsCount = paidPayments.Count;

            // Parse "Method: Cash" / "Method: Card" and "Discount: RM 15.00" from Payment.invoice_details
            decimal totalDiscount = 0m;
            int cashPaymentCount = 0;
            int cardPaymentCount = 0;

            foreach (var p in paidPayments)
            {
                if (string.IsNullOrWhiteSpace(p.invoice_details))
                    continue;

                // Extract Discount: RM XX.XX
                var discountMatch = System.Text.RegularExpressions.Regex.Match(
                    p.invoice_details,
                    @"Discount:\s*RM\s*(\d+(?:\.\d{1,2})?)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (discountMatch.Success && decimal.TryParse(discountMatch.Groups[1].Value, out decimal disc))
                {
                    totalDiscount += disc;
                }

                // Extract Method: Cash or Method: Card
                var methodMatch = System.Text.RegularExpressions.Regex.Match(
                    p.invoice_details,
                    @"Method:\s*([^|]+)",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);

                if (methodMatch.Success)
                {
                    string method = methodMatch.Groups[1].Value.Trim();
                    if (method.StartsWith("Cash", StringComparison.OrdinalIgnoreCase))
                    {
                        cashPaymentCount++;
                    }
                    else if (method.Contains("Card", StringComparison.OrdinalIgnoreCase))
                    {
                        cardPaymentCount++;
                    }
                }
            }

            var recentAppointments = await _context.Appointments
                .Include(a => a.Customer)
                .Include(a => a.Pet)
                .OrderByDescending(a => a.appointment_id)
                .Take(5)
                .ToListAsync();

            var activeAnnouncementList = await _context.Announcements
                .Where(a => a.Status == "Active" && a.StartDate <= today && a.EndDate >= today)
                .OrderByDescending(a => a.AnnouncementId)
                .Take(3)
                .ToListAsync();

            var vm = new AdminDashboardViewModel
            {
                TotalActiveCustomers = totalActiveCustomers,
                TotalActiveStaff = totalActiveStaff,
                TotalActivePets = totalActivePets,
                TotalAppointments = totalAppointments,
                PendingAppointments = pendingAppointments,
                CompletedAppointments = completedAppointments,
                CancelledAppointments = cancelledAppointments,
                ActiveAnnouncements = activeAnnouncements,
                TotalRevenue = totalRevenue,
                PaidPaymentsCount = paidPaymentsCount,
                TotalDiscount = totalDiscount,
                CashPaymentCount = cashPaymentCount,
                CardPaymentCount = cardPaymentCount,
                RecentAppointments = recentAppointments,
                ActiveAnnouncementList = activeAnnouncementList
            };

            return View("~/Views/AdminStaff/Dashboard.cshtml", vm);
        }

        // 4.2 READ: View Staff & Groomer Profile Directory
        public async Task<IActionResult> Index(
            string? searchString,
            string? roleFilter,
            string? statusFilter,
            string? sortOrder,
            int page = 1)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            int pageSize = 9;
            if (page < 1) page = 1;

            // 1. Summary KPI Counts (across all accounts)
            var allStaff = await _context.Staffs.ToListAsync();
            ViewBag.TotalStaff = allStaff.Count;
            ViewBag.AdminCount = allStaff.Count(s => s.role == "Admin");
            ViewBag.StaffCount = allStaff.Count(s => s.role == "Staff");
            ViewBag.GroomerCount = allStaff.Count(s => s.role == "Groomer");

            // 2. Filtered Query
            var query = _context.Staffs.AsQueryable();

            if (!string.IsNullOrWhiteSpace(searchString))
            {
                query = query.Where(s =>
                    s.staff_name.Contains(searchString) ||
                    s.email.Contains(searchString));
            }

            if (!string.IsNullOrWhiteSpace(roleFilter))
            {
                query = query.Where(s => s.role == roleFilter);
            }

            if (!string.IsNullOrWhiteSpace(statusFilter))
            {
                query = query.Where(s => s.account_status == statusFilter);
            }

            // 3. Sort by Role (Ascending / Descending)
            query = sortOrder switch
            {
                "role_asc" => query.OrderBy(s => s.role).ThenBy(s => s.staff_name),
                "role_desc" => query.OrderByDescending(s => s.role).ThenBy(s => s.staff_name),
                _ => query.OrderBy(s => s.staff_id)
            };

            int totalFiltered = await query.CountAsync();
            int totalPages = (int)Math.Ceiling(totalFiltered / (double)pageSize);
            if (totalPages > 0 && page > totalPages) page = totalPages;

            var pagedList = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            // 4. ViewBag State for Filters, Sorting & Pagination Footer
            ViewBag.SearchString = searchString;
            ViewBag.RoleFilter = roleFilter;
            ViewBag.StatusFilter = statusFilter;
            ViewBag.SortOrder = sortOrder;
            ViewBag.CurrentPage = page;
            ViewBag.PageSize = pageSize;
            ViewBag.TotalFiltered = totalFiltered;
            ViewBag.TotalPages = totalPages;

            return View(pagedList);
        }

        // 4.1 CREATE: Add New Staff / Groomer (GET)
        public IActionResult Create()
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");
            return View();
        }

        // 4.1 CREATE: Add New Staff / Groomer (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Staff model, string plainPassword)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            // Remove password_hash from ModelState validation since we hash plainPassword manually
            ModelState.Remove("password_hash");

            // Check duplicate email (Activity Diagram 4.1)
            bool emailExists = await _context.Staffs.AnyAsync(s => s.email == model.email);
            if (emailExists)
            {
                ModelState.AddModelError("email", "This email is already registered to another staff account.");
            }

            if (string.IsNullOrWhiteSpace(plainPassword) || plainPassword.Length < 6)
            {
                ModelState.AddModelError("plainPassword", "Password must be at least 6 characters long.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            model.password_hash = BCrypt.Net.BCrypt.HashPassword(plainPassword);
            model.account_status = "Active";

            _context.Staffs.Add(model);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Staff profile for {model.staff_name} created successfully!";
            return RedirectToAction(nameof(Index));
        }

        // 4.3 UPDATE: Edit Staff / Groomer Profile (GET)
        public async Task<IActionResult> Edit(int id)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var staff = await _context.Staffs.FindAsync(id);
            if (staff == null) return NotFound();
            return View(staff);
        }

        // 4.3 UPDATE: Edit Staff / Groomer Profile (POST)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, Staff updatedStaff, string? newPassword, IFormFile? profilePhoto)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            if (id != updatedStaff.staff_id) return BadRequest();

            ModelState.Remove("password_hash");

            // Ensure edited email doesn't collide with another staff member
            bool emailTaken = await _context.Staffs
                .AnyAsync(s => s.email == updatedStaff.email && s.staff_id != id);
            if (emailTaken)
            {
                ModelState.AddModelError("email", "Another staff member is already using this email.");
            }

            if (!ModelState.IsValid)
            {
                return View(updatedStaff);
            }

            var existingStaff = await _context.Staffs.FindAsync(id);
            if (existingStaff == null) return NotFound();

            // Save uploaded profile photo if provided
            if (profilePhoto != null && profilePhoto.Length > 0)
            {
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
                var ext = Path.GetExtension(profilePhoto.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(ext))
                {
                    ModelState.AddModelError("", "Invalid image format. Please upload a JPG, PNG, WEBP, or GIF file.");
                    updatedStaff.profile_photo = existingStaff.profile_photo;
                    return View(updatedStaff);
                }

                var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "profiles");
                Directory.CreateDirectory(uploadsFolder);

                var uniqueFileName = $"{Guid.NewGuid()}{ext}";
                var filePath = Path.Combine(uploadsFolder, uniqueFileName);

                using (var stream = new FileStream(filePath, FileMode.Create))
                {
                    await profilePhoto.CopyToAsync(stream);
                }

                existingStaff.profile_photo = $"/uploads/profiles/{uniqueFileName}";
            }

            existingStaff.staff_name = updatedStaff.staff_name;
            existingStaff.role = updatedStaff.role;
            existingStaff.email = updatedStaff.email;
            existingStaff.phone_no = updatedStaff.phone_no;
            existingStaff.account_status = updatedStaff.account_status;

            // Optional password reset by Admin
            if (!string.IsNullOrWhiteSpace(newPassword))
            {
                existingStaff.password_hash = BCrypt.Net.BCrypt.HashPassword(newPassword);
            }

            await _context.SaveChangesAsync();

            // Refresh session avatar & name if Admin edited their own account
            if (HttpContext.Session.GetInt32("UserId") == existingStaff.staff_id)
            {
                HttpContext.Session.SetString("UserName", existingStaff.staff_name);
                HttpContext.Session.SetString("UserPhoto", string.IsNullOrEmpty(existingStaff.profile_photo)
                    ? "/images/default-avatar.png"
                    : existingStaff.profile_photo);
            }

            TempData["SuccessMessage"] = $"Updated profile for {existingStaff.staff_name}.";
            return RedirectToAction(nameof(Index));
        }

        // 4.4 DELETE / DEACTIVATE: Remove / Deactivate Groomer Profile
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(int id)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var staff = await _context.Staffs.FindAsync(id);
            if (staff == null) return NotFound();

            // Check Active Appointments for Groomer/Staff (Activity Diagram 4.4)
            bool hasActiveAppointments = await _context.Appointments
                .AnyAsync(a => a.staff_id == id &&
                              (a.appointment_status == "Pending" || a.appointment_status == "Confirmed"));

            if (hasActiveAppointments)
            {
                TempData["ErrorMessage"] = $"Unable to deactivate {staff.staff_name}: They still have Pending or Confirmed appointments assigned.";
                return RedirectToAction(nameof(Index));
            }

            staff.account_status = "Inactive";
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"{staff.staff_name} has been deactivated.";
            return RedirectToAction(nameof(Index));
        }

        // Toggle Active / Inactive Status from Index table
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleStatus(int id)
        {
            if (!IsAdmin()) return RedirectToAction("Login", "Account");

            var staff = await _context.Staffs.FindAsync(id);
            if (staff == null) return NotFound();

            if (string.Equals(staff.account_status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                bool hasActiveAppointments = await _context.Appointments
                    .AnyAsync(a => a.staff_id == id &&
                                  (a.appointment_status == "Pending" || a.appointment_status == "Confirmed"));

                if (hasActiveAppointments)
                {
                    TempData["ErrorMessage"] = $"Unable to deactivate {staff.staff_name}: They still have Pending or Confirmed appointments assigned.";
                    return RedirectToAction(nameof(Index));
                }

                staff.account_status = "Inactive";
                TempData["SuccessMessage"] = $"{staff.staff_name} has been deactivated.";
            }
            else
            {
                staff.account_status = "Active";
                TempData["SuccessMessage"] = $"{staff.staff_name} has been activated.";
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }
    }
}