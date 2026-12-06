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

        // Helper: Splits into itemized lines
        private List<PosLineItem> ParseServiceLineItems(string? servicePackage, decimal totalPackagePrice)
        {
            var items = new List<PosLineItem>();
            if (string.IsNullOrWhiteSpace(servicePackage))
                return items;

            // Strip the trailing " - RM 160" portion
            string cleanText = Regex.Replace(servicePackage, @"\s*-\s*RM\s*\d+(?:\.\d{1,2})?\s*$", "", RegexOptions.IgnoreCase).Trim();

            // Split main package and add-ons: "Dog Basic Grooming (Size S) + Detick, Deshedding"
            var parts = cleanText.Split('+', 2, StringSplitOptions.TrimEntries);
            string mainPackage = parts[0];

            var addOns = parts.Length > 1
                ? parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                : Array.Empty<string>();

            // Standard add-on prices (adjust these numbers if your shop charges different add-on rates)
            var addOnPrices = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase)
            {
                { "Detick", 45m },
                { "Deshedding", 50m },
                { "Degreasing Care", 40m },
                { "Functioning Shampoo", 35m }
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

        // ==========================================
        // POS CHECKOUT SCREEN (GET /Payment/Create?appointmentId=9)
        // ==========================================
        [HttpGet]
        public IActionResult Create(int appointmentId)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
                return RedirectToAction("Login", "Account");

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
            string? remarks)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            if (userId == null)
                return RedirectToAction("Login", "Account");

            var appointment = _context.Appointments
                .Include(a => a.Customer)
                .Include(a => a.Pet)
                .FirstOrDefault(a => a.appointment_id == appointmentId);

            if (appointment == null)
                return NotFound();

            if (totalAmount < 0)
                totalAmount = 0;

            if (paymentMethod == "Cash" && (cashReceived ?? 0) < totalAmount)
            {
                TempData["Error"] = "Cash tendered cannot be less than the total payable amount.";
                return RedirectToAction("Create", new { appointmentId });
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

            var payment = new Payment
            {
                appointment_id = appointment.appointment_id,
                staff_id = staffId,
                invoice_details = string.Join(" | ", invoiceParts),
                total_amount = totalAmount,
                transaction_id = $"POS-{DateTime.Now:yyyyMMddHHmmss}-{appointment.appointment_id}",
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

            return RedirectToAction("Index", "Appointment");
        }
    }
}