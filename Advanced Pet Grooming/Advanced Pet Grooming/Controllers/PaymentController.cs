using Advanced_Pet_Grooming.Data;
using Advanced_Pet_Grooming.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace Advanced_Pet_Grooming.Controllers
{
    public class PosLineItem
    {
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
    }

    public class PaymentController : Controller
    {
        private readonly ApplicationDbContext _context;

        public PaymentController(ApplicationDbContext context)
        {
            _context = context;
        }

        // Helper: Extracts "280" from "... - RM 280"
        private decimal ExtractPackagePrice(string? servicePackage)
        {
            if (string.IsNullOrWhiteSpace(servicePackage))
                return 0m;

            var match = Regex.Match(servicePackage, @"RM\s*(\d+(?:\.\d{1,2})?)", RegexOptions.IgnoreCase);
            if (match.Success && decimal.TryParse(match.Groups[1].Value, out decimal price))
            {
                return price;
            }
            return 0m;
        }

        // Helper: Splits into itemized lines matching appointment-create.js menu & add-on prices
        private List<PosLineItem> ParseServiceLineItems(string? servicePackage, decimal totalPackagePrice)
        {
            var items = new List<PosLineItem>();
            if (string.IsNullOrWhiteSpace(servicePackage))
                return items;

            // Strip the trailing " - RM 380" portion
            string cleanText = Regex.Replace(servicePackage, @"\s*-\s*RM\s*\d+(?:\.\d{1,2})?\s*$", "", RegexOptions.IgnoreCase).Trim();

            // Split main package and add-ons
            var parts = cleanText.Split('+', 2, StringSplitOptions.TrimEntries);
            string mainPackage = parts[0];

            var addOns = parts.Length > 1
                ? parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : Array.Empty<string>();

            var addOnPrices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                // Dog Extras (matches appointment-create.js)
                { "Functioning Shampoo", 20m },
                { "Detick", 45m },
                { "Deshedding", 50m },
                { "Detangle", 50m },

                // Cat Extras (matches appointment-create.js)
                { "Oatmeal Shampoo", 20m },
                { "Degreasing Care", 30m },
                { "Deflea Treatment", 40m },
                { "De-Shedding & Detangle", 45m }
            };

            decimal addOnSum = 0m;
            var parsedAddOns = new List<PosLineItem>();

            foreach (var addon in addOns)
            {
                decimal price = addOnPrices.TryGetValue(addon, out decimal p) ? p : 0m;
                addOnSum += price;
                parsedAddOns.Add(new PosLineItem { Name = addon, Price = price });
            }

            // Main package price = Total stored RM minus sum of add-ons
            decimal mainPrice = Math.Max(0m, totalPackagePrice - addOnSum);
            items.Add(new PosLineItem { Name = mainPackage, Price = mainPrice });
            items.AddRange(parsedAddOns);

            return items;
        }

        // Helper: Validates discount limits and ensures payable total never drops below RM 0.00
        private (decimal PayableTotal, decimal AppliedDiscount, string? ValidationMessage) ApplyDiscountLimits(
            decimal currentTotalAmount,
            decimal? rawDiscountValue,
            string? discountType)
        {
            decimal discountInput = rawDiscountValue ?? 0m;

            // Reconstruct pre-discount subtotal when discountAmount was already subtracted client-side
            decimal subtotal = Math.Max(0m, currentTotalAmount + Math.Max(0m, discountInput));

            if (string.Equals(discountType, "Percentage", StringComparison.OrdinalIgnoreCase))
            {
                // Enforce 0% minimum and 100% maximum limit
                decimal clampedPercent = Math.Clamp(discountInput, 0m, 100m);
                decimal discountRm = Math.Round(subtotal * (clampedPercent / 100m), 2, MidpointRounding.AwayFromZero);
                decimal payableTotal = Math.Max(0m, subtotal - discountRm);

                string? message = (discountInput < 0m || discountInput > 100m)
                    ? "Percentage discount must be between 0% and 100%. Discount has been clamped and Payable Total cannot drop below RM 0.00."
                    : null;

                return (payableTotal, discountRm, message);
            }

            // Fixed RM discount: enforce 0 minimum and subtotal maximum
            decimal clampedRmDiscount = Math.Clamp(discountInput, 0m, subtotal);
            decimal finalTotal = Math.Max(0m, subtotal - clampedRmDiscount);

            string? rmMessage = (discountInput < 0m || discountInput > subtotal)
                ? "Discount is outside allowed limits. Payable Total has been set to RM 0.00."
                : null;

            return (finalTotal, clampedRmDiscount, rmMessage);
        }

        // ==========================================
        // POS CHECKOUT SCREEN (GET /Payment/Create?appointmentId=9)
        // ==========================================
        [HttpGet]
        public IActionResult Create(int appointmentId)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null)
                return RedirectToAction("Login", "Account");

            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Admins have view-only access and cannot process POS payments.";
                return RedirectToAction("Index", "Appointment");
            }

            var appointment = _context.Appointments
                .Include(a => a.Customer)
                .Include(a => a.Pet)
                .Include(a => a.Staff)
                .FirstOrDefault(a => a.appointment_id == appointmentId);

            if (appointment == null)
                return NotFound();

            if (appointment.appointment_status == "Cancelled" || appointment.appointment_status == "Completed")
            {
                TempData["Error"] = $"Appointment #{appointment.appointment_id} is already {appointment.appointment_status}.";
                return RedirectToAction("Index", "Appointment");
            }

            decimal baseAmount = ExtractPackagePrice(appointment.service_package);
            ViewBag.BaseAmount = baseAmount;
            ViewBag.ServiceItems = ParseServiceLineItems(appointment.service_package, baseAmount);

            return View(appointment);
        }

        // ==========================================
        // PROCESS POS PAYMENT (POST)
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ProcessPosPayment(
            int appointmentId,
            decimal totalAmount,
            string paymentMethod,
            decimal? cashReceived,
            decimal? discountAmount,
            string? discountType,
            string? transactionReference,
            string? remarks)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null)
                return RedirectToAction("Login", "Account");

            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Admins have view-only access and cannot process POS payments.";
                return RedirectToAction("Index", "Appointment");
            }

            var appointment = _context.Appointments
                .Include(a => a.Customer)
                .Include(a => a.Pet)
                .FirstOrDefault(a => a.appointment_id == appointmentId);

            if (appointment == null)
                return NotFound();

            var discountResult = ApplyDiscountLimits(totalAmount, discountAmount, discountType);
            totalAmount = discountResult.PayableTotal;
            discountAmount = discountResult.AppliedDiscount;

            if (!string.IsNullOrEmpty(discountResult.ValidationMessage))
            {
                TempData["Error"] = discountResult.ValidationMessage;
                return RedirectToAction("Create", new { appointmentId });
            }

            totalAmount = Math.Max(0m, totalAmount);

            if (paymentMethod == "Cash" && (cashReceived ?? 0) < totalAmount)
            {
                TempData["Error"] = "Cash tendered cannot be less than the total payable amount.";
                return RedirectToAction("Create", new { appointmentId });
            }

            if (paymentMethod != "Cash" && string.IsNullOrWhiteSpace(transactionReference))
            {
                TempData["Error"] = "Please enter the card terminal invoice / reference number.";
                return RedirectToAction("Create", new { appointmentId });
            }

            // Prevent duplicate payment records for the same appointment
            bool alreadyPaid = await _context.Payments
                .AnyAsync(p => p.appointment_id == appointmentId && p.payment_status == "Paid");
            if (alreadyPaid)
            {
                TempData["Error"] = $"Appointment #{appointmentId} already has a recorded payment.";
                return RedirectToAction("Index", "Appointment");
            }

            // Resolve a valid staff_id for Payment.staff_id (required FK)
            int staffId = appointment.staff_id > 0
                ? appointment.staff_id
                : await _context.Staffs.Select(s => s.staff_id).FirstOrDefaultAsync();

            if (staffId == 0)
            {
                TempData["Error"] = "No staff record available to log this payment.";
                return RedirectToAction("Create", new { appointmentId });
            }

            // 1. Update Appointment Status to Completed
            appointment.appointment_status = "Completed";

            // 2. Save Paid Payment record to Payments table
            var invoiceParts = new List<string>
            {
                $"Method: {paymentMethod}"
            };
            if (discountAmount.HasValue && discountAmount.Value > 0)
            {
                invoiceParts.Add($"Discount: RM {discountAmount.Value:F2}");
            }
            if (!string.IsNullOrWhiteSpace(remarks))
            {
                invoiceParts.Add($"Remarks: {remarks.Trim()}");
            }

            string finalTransactionId = !string.IsNullOrWhiteSpace(transactionReference)
                ? transactionReference.Trim()
                : $"POS-{DateTime.Now:yyyyMMddHHmmss}-{appointment.appointment_id}";

            var payment = new Payment
            {
                appointment_id = appointment.appointment_id,
                staff_id = staffId,
                invoice_details = string.Join(" | ", invoiceParts),
                total_amount = totalAmount,
                transaction_id = finalTransactionId,
                payment_status = "Paid",
                paid_at = DateTime.Now
            };

            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            decimal changeDue = paymentMethod == "Cash"
                ? Math.Max(0, (cashReceived ?? totalAmount) - totalAmount)
                : 0m;

            TempData["Success"] = $"POS Payment of RM {totalAmount:F2} via {paymentMethod} recorded for Appointment #{appointment.appointment_id}!"
                + (paymentMethod == "Cash" ? $" (Change Due: RM {changeDue:F2})" : "");

            return RedirectToAction("Invoice", new { appointmentId = appointment.appointment_id });
        }

        // ==========================================
        // VIEW / PRINT E-INVOICE (GET /Payment/Invoice?appointmentId=2)
        // ==========================================
        [HttpGet]
        public IActionResult Invoice(int appointmentId)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null)
                return RedirectToAction("Login", "Account");

            var appointment = _context.Appointments
                .Include(a => a.Customer)
                .Include(a => a.Pet)
                .Include(a => a.Staff)
                .FirstOrDefault(a => a.appointment_id == appointmentId);

            if (appointment == null)
                return NotFound();

            // Customers can only view their own e-invoices
            if (role == "Customer" && appointment.customer_id != userId.Value)
                return Forbid();

            var payment = _context.Payments
                .Where(p => p.appointment_id == appointmentId && p.payment_status == "Paid")
                .OrderByDescending(p => p.paid_at)
                .FirstOrDefault();

            if (payment == null && appointment.appointment_status != "Completed")
            {
                TempData["Error"] = $"Appointment #{appointmentId} has not been paid yet.";
                return RedirectToAction("Index", "Appointment");
            }

            decimal baseSubtotal = ExtractPackagePrice(appointment.service_package);
            ViewBag.Payment = payment;
            ViewBag.LineItems = ParseServiceLineItems(appointment.service_package, baseSubtotal);
            ViewBag.BaseSubtotal = baseSubtotal;

            return View(appointment);
        }

        // ==========================================
        // VOID PAYMENT (POST /Payment/VoidPayment) — Staff Only
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VoidPayment(int appointmentId, string? voidReason)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null)
                return RedirectToAction("Login", "Account");

            // Block Customers and view-only Admins
            if (string.Equals(role, "Customer", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "You do not have permission to void payments.";
                return RedirectToAction("Index", "Appointment");
            }

            if (string.IsNullOrWhiteSpace(voidReason))
            {
                TempData["Error"] = "Please provide a reason before voiding a payment.";
                return RedirectToAction("Index", "Appointment");
            }

            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.appointment_id == appointmentId);

            if (appointment == null)
                return NotFound();

            var payment = await _context.Payments
                .Where(p => p.appointment_id == appointmentId && p.payment_status == "Paid")
                .OrderByDescending(p => p.paid_at)
                .FirstOrDefaultAsync();

            if (payment == null)
            {
                TempData["Error"] = $"No active paid record was found for Appointment #{appointmentId}.";
                return RedirectToAction("Index", "Appointment");
            }

            string staffName = HttpContext.Session.GetString("UserName") ?? $"Staff #{userId}";

            // 1. Mark payment record as Voided (preserves audit trail & excludes from Paid revenue)
            payment.payment_status = "Voided";
            payment.invoice_details = $"{payment.invoice_details} | VOIDED on {DateTime.Now:dd/MM/yyyy HH:mm} by {staffName} (Reason: {voidReason.Trim()})";

            // 2. Revert appointment status back to Pending so it can be re-billed or cancelled
            appointment.appointment_status = "Pending";

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Payment ({payment.transaction_id}) for Appointment #{appointmentId} has been voided. Status reverted to Pending.";
            return RedirectToAction("Index", "Appointment");
        }

        // ==========================================
        // ONE-TIME HELPER: BACKFILL MISSING PAYMENTS FOR COMPLETED APPOINTMENTS
        // Visit /Payment/SyncCompletedAppointments while logged in as Admin
        // ==========================================
        [HttpGet]
        public async Task<IActionResult> SyncCompletedAppointments()
        {
            if (HttpContext.Session.GetString("UserRole") != "Admin")
                return RedirectToAction("Login", "Account");

            var paidAppointmentIds = await _context.Payments
                .Select(p => p.appointment_id)
                .ToListAsync();

            var unloggedCompleted = await _context.Appointments
                .Where(a => a.appointment_status == "Completed" && !paidAppointmentIds.Contains(a.appointment_id))
                .ToListAsync();

            int fallbackStaffId = await _context.Staffs
                .Select(s => s.staff_id)
                .FirstOrDefaultAsync();

            foreach (var appt in unloggedCompleted)
            {
                decimal amount = ExtractPackagePrice(appt.service_package);
                _context.Payments.Add(new Payment
                {
                    appointment_id = appt.appointment_id,
                    staff_id = appt.staff_id > 0 ? appt.staff_id : fallbackStaffId,
                    invoice_details = "Method: Cash (Synced)",
                    total_amount = amount,
                    transaction_id = $"SYNC-{appt.appointment_date:yyyyMMdd}-{appt.appointment_id}",
                    payment_status = "Paid",
                    paid_at = appt.appointment_date
                });
            }

            await _context.SaveChangesAsync();
            return RedirectToAction("Dashboard", "AdminStaff");
        }
    }
}