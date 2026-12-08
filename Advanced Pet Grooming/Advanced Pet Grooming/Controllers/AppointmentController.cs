using Advanced_Pet_Grooming.Data;
using Advanced_Pet_Grooming.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Advanced_Pet_Grooming.Controllers
{
    public class AppointmentController : Controller
    {
        private readonly ApplicationDbContext _context;
        private const int MaxBookingsPerSlot = 5;

        public static readonly List<(string Label, TimeSpan StartTime)> SlotSchedule = new()
        {
            ("10:00 AM - 12:00 PM", new TimeSpan(10, 0, 0)),
            ("12:00 PM - 02:00 PM", new TimeSpan(12, 0, 0)),
            ("02:00 PM - 04:00 PM", new TimeSpan(14, 0, 0)),
            ("04:00 PM - 06:00 PM", new TimeSpan(16, 0, 0)),
            ("06:00 PM - 07:30 PM", new TimeSpan(18, 0, 0))
        };

        public static List<string> StandardTimeSlots => SlotSchedule.Select(s => s.Label).ToList();

        public AppointmentController(ApplicationDbContext context)
        {
            _context = context;
        }

        private IQueryable<Staff> GetActiveGroomersQuery()
        {
            return _context.Staffs
                .Where(s => s.account_status == "Active" && s.role == "Groomer")
                .OrderBy(s => s.staff_id);
        }

        private bool IsSlotInPast(DateTime appointmentDate, string? timeSlot)
        {
            var now = DateTime.Now;
            if (appointmentDate.Date < now.Date)
                return true;

            if (appointmentDate.Date == now.Date)
            {
                var matchedSlot = SlotSchedule.FirstOrDefault(s =>
                    string.Equals(s.Label, timeSlot, StringComparison.OrdinalIgnoreCase));

                if (!string.IsNullOrEmpty(matchedSlot.Label) &&
                    now.TimeOfDay.Add(TimeSpan.FromMinutes(30)) >= matchedSlot.StartTime)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool IsPetVaccinationExpired(Pet pet)
        {
            return !pet.is_vaccinated ||
                   (pet.vaccination_expiry_date.HasValue && pet.vaccination_expiry_date.Value.Date < DateTime.Today);
        }

        // ==========================================
        // DFD 3.3: VIEW APPOINTMENTS (Customer & Staff/Admin)
        // ==========================================
        [HttpGet]
        public IActionResult Index(DateTime? filterDate, string? status, bool showAll = false)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null)
                return RedirectToAction("Login", "Account");

            var query = _context.Appointments
                .Include(a => a.Customer)
                .Include(a => a.Pet)
                .Include(a => a.Staff)
                .AsQueryable();

            if (role == "Customer")
            {
                query = query.Where(a => a.customer_id == userId.Value);
            }
            else
            {
                // Admin / Staff default to today's appointments unless they pick a date or click "Show All"
                if (!filterDate.HasValue && !showAll)
                {
                    filterDate = DateTime.Today;
                }

                if (filterDate.HasValue)
                {
                    query = query.Where(a => a.appointment_date.Date == filterDate.Value.Date);
                }
            }

            if (!string.IsNullOrEmpty(status))
            {
                query = query.Where(a => a.appointment_status == status);
            }

            ViewBag.FilterDate = filterDate?.ToString("yyyy-MM-dd");
            ViewBag.SelectedStatus = status;
            return View(query.OrderByDescending(a => a.appointment_date).ThenBy(a => a.time_slot).ToList());
        }

        // ==========================================
        // LIVE SLOT AVAILABILITY (Max 5 per date + time_slot & blocks past slots)
        // ==========================================
        [HttpGet]
        public IActionResult GetSlotAvailability(DateTime date)
        {
            var slotCounts = _context.Appointments
                .Where(a => a.appointment_date.Date == date.Date && a.appointment_status != "Cancelled")
                .GroupBy(a => a.time_slot)
                .Select(g => new { TimeSlot = g.Key, Count = g.Count() })
                .ToDictionary(x => x.TimeSlot, x => x.Count);

            var result = SlotSchedule.Select(slot =>
            {
                int booked = slotCounts.TryGetValue(slot.Label, out int c) ? c : 0;
                bool isFull = booked >= MaxBookingsPerSlot;
                bool isPassed = IsSlotInPast(date, slot.Label);

                return new
                {
                    timeSlot = slot.Label,
                    bookedCount = booked,
                    remaining = Math.Max(0, MaxBookingsPerSlot - booked),
                    isFull = isFull,
                    isPassed = isPassed
                };
            });

            return Json(result);
        }

        // ==========================================
        // LIVE GROOMER AVAILABILITY (1 booking per groomer per date + time_slot)
        // ==========================================
        [HttpGet]
        public IActionResult GetBookedGroomers(DateTime date, string timeSlot, int? excludeAppointmentId = null)
        {
            if (string.IsNullOrWhiteSpace(timeSlot))
                return Json(new List<int>());

            var query = _context.Appointments
                .Where(a => a.appointment_date.Date == date.Date &&
                            a.time_slot == timeSlot &&
                            a.appointment_status != "Cancelled");

            if (excludeAppointmentId.HasValue)
            {
                query = query.Where(a => a.appointment_id != excludeAppointmentId.Value);
            }

            var bookedStaffIds = query
                .Select(a => a.staff_id)
                .Distinct()
                .ToList();

            return Json(bookedStaffIds);
        }

        // ==========================================
        // DFD 3.1: STAFF SEARCH CUSTOMER & PETS (Walk-in)
        // ==========================================
        [HttpGet]
        public IActionResult SearchCustomerPets(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return Json(new List<object>());

            query = query.Trim().ToLower();
            var customers = _context.Customers
                .Where(c => c.account_status == "Active" &&
                           (c.name.ToLower().Contains(query) ||
                            c.phone_no.Contains(query) ||
                            c.email.ToLower().Contains(query)))
                .Select(c => new
                {
                    customerId = c.customer_id,
                    name = c.name,
                    phone = c.phone_no,
                    pets = _context.Pets
                        .Where(p => p.customer_id == c.customer_id && !p.is_deleted)
                        .Select(p => new
                        {
                            petId = p.pet_id,
                            petName = p.pet_name,
                            petType = p.pet_type,
                            sizeCategory = p.size_category,
                            isVaccinationExpired = !p.is_vaccinated ||
                                                   (p.vaccination_expiry_date.HasValue && p.vaccination_expiry_date.Value.Date < DateTime.Today)
                        })
                        .ToList()
                })
                .Take(10)
                .ToList();

            return Json(customers);
        }

        // ==========================================
        // DFD 3.2: CREATE ONLINE & WALK-IN APPOINTMENT
        // ==========================================
        [HttpGet]
        public IActionResult Create()
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null)
                return RedirectToAction("Login", "Account");

            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Admins have view-only access and cannot create appointments.";
                return RedirectToAction(nameof(Index));
            }

            ReloadCreateViewBags(role, userId.Value);
            return View(new Appointment { appointment_date = DateTime.Today });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(Appointment model)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");

            if (userId == null)
                return RedirectToAction("Login", "Account");

            if (string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase))
            {
                TempData["Error"] = "Admins have view-only access and cannot create appointments.";
                return RedirectToAction(nameof(Index));
            }

            if (role == "Customer")
            {
                model.customer_id = userId.Value;
                model.booking_type = "Online";
            }
            else
            {
                model.booking_type = "Walk-in";
            }

            model.appointment_status = "Pending";

            if (model.customer_id == 0 || model.pet_id == 0 ||
                string.IsNullOrWhiteSpace(model.time_slot) ||
                string.IsNullOrWhiteSpace(model.service_package))
            {
                ViewBag.Error = "Please select a pet, grooming package, date, and available time slot.";
                ReloadCreateViewBags(role, userId.Value);
                return View(model);
            }

            // Block booking if the pet's vaccination is expired
            var selectedPet = _context.Pets.FirstOrDefault(p => p.pet_id == model.pet_id && !p.is_deleted);
            if (selectedPet == null)
            {
                ViewBag.Error = "Selected pet was not found.";
                ReloadCreateViewBags(role, userId.Value);
                return View(model);
            }

            if (IsPetVaccinationExpired(selectedPet))
            {
                ViewBag.Error = $"Unable to book: {selectedPet.pet_name}'s vaccination has expired. Please update their vaccination record first.";
                ReloadCreateViewBags(role, userId.Value);
                return View(model);
            }

            if (IsSlotInPast(model.appointment_date, model.time_slot))
            {
                ViewBag.Error = $"Time slot ({model.time_slot}) on {model.appointment_date:dd/MM/yyyy} has already passed. Please choose an upcoming slot.";
                ReloadCreateViewBags(role, userId.Value);
                return View(model);
            }

            int activeCount = _context.Appointments.Count(a =>
                a.appointment_date.Date == model.appointment_date.Date &&
                a.time_slot == model.time_slot &&
                a.appointment_status != "Cancelled");

            if (activeCount >= MaxBookingsPerSlot)
            {
                ViewBag.Error = $"The selected time slot ({model.time_slot}) is full (5/5 bookings). Please select another slot.";
                ReloadCreateViewBags(role, userId.Value);
                return View(model);
            }

            var activeGroomers = GetActiveGroomersQuery().ToList();
            if (!activeGroomers.Any())
            {
                ViewBag.Error = "No active groomers are available in the system.";
                ReloadCreateViewBags(role, userId.Value);
                return View(model);
            }

            // Prevent assigning the same groomer twice in the same date & time slot
            var bookedGroomerIds = _context.Appointments
                .Where(a => a.appointment_date.Date == model.appointment_date.Date &&
                            a.time_slot == model.time_slot &&
                            a.appointment_status != "Cancelled")
                .Select(a => a.staff_id)
                .ToHashSet();

            if (model.staff_id == 0)
            {
                var availableGroomer = activeGroomers
                    .FirstOrDefault(g => !bookedGroomerIds.Contains(g.staff_id));

                if (availableGroomer == null)
                {
                    ViewBag.Error = $"All groomers are already booked for {model.time_slot} on {model.appointment_date:dd/MM/yyyy}. Please choose another slot.";
                    ReloadCreateViewBags(role, userId.Value);
                    return View(model);
                }

                model.staff_id = availableGroomer.staff_id;
            }
            else
            {
                if (!activeGroomers.Any(g => g.staff_id == model.staff_id))
                {
                    ViewBag.Error = "Selected groomer is not available. Please choose another groomer or auto-assign.";
                    ReloadCreateViewBags(role, userId.Value);
                    return View(model);
                }

                if (bookedGroomerIds.Contains(model.staff_id))
                {
                    var chosenGroomer = activeGroomers.First(g => g.staff_id == model.staff_id);
                    ViewBag.Error = $"{chosenGroomer.staff_name} is already assigned to another booking on {model.appointment_date:dd/MM/yyyy} ({model.time_slot}). Please choose another groomer or time slot.";
                    ReloadCreateViewBags(role, userId.Value);
                    return View(model);
                }
            }

            _context.Appointments.Add(model);
            _context.SaveChanges();

            TempData["Success"] = "Appointment booked successfully!";
            return RedirectToAction("Index");
        }

        // ==========================================
        // DFD 3.3: UPDATE / RESCHEDULE APPOINTMENT (Customer & Staff/Admin)
        // ==========================================
        [HttpGet]
        public IActionResult Edit(int id)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");
            if (userId == null) return RedirectToAction("Login", "Account");

            var appointment = _context.Appointments
                .Include(a => a.Customer)
                .Include(a => a.Pet)
                .FirstOrDefault(a => a.appointment_id == id);

            if (appointment == null) return NotFound();
            if (role == "Customer" && appointment.customer_id != userId.Value) return Forbid();

            ViewBag.TimeSlots = StandardTimeSlots;
            ViewBag.Groomers = GetActiveGroomersQuery().ToList();
            return View(appointment);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Edit(int id, DateTime appointment_date, string time_slot, string? service_package, string? appointment_status, int? staff_id)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");
            if (userId == null) return RedirectToAction("Login", "Account");

            var appointment = _context.Appointments.FirstOrDefault(a => a.appointment_id == id);
            if (appointment == null) return NotFound();
            if (role == "Customer" && appointment.customer_id != userId.Value) return Forbid();

            bool slotChanged = appointment.appointment_date.Date != appointment_date.Date ||
                               !string.Equals(appointment.time_slot, time_slot, StringComparison.OrdinalIgnoreCase);

            if (appointment_status != "Cancelled")
            {
                if (slotChanged && IsSlotInPast(appointment_date, time_slot))
                {
                    TempData["Error"] = $"Cannot move to {time_slot} on {appointment_date:dd/MM/yyyy} — that slot has already passed.";
                    return RedirectToAction("Edit", new { id });
                }

                int slotCount = _context.Appointments.Count(a =>
                    a.appointment_id != id &&
                    a.appointment_date.Date == appointment_date.Date &&
                    a.time_slot == time_slot &&
                    a.appointment_status != "Cancelled");

                if (slotCount >= MaxBookingsPerSlot)
                {
                    TempData["Error"] = $"Cannot reschedule to {time_slot} on {appointment_date:yyyy-MM-dd} — slot is full (5/5).";
                    return RedirectToAction("Edit", new { id });
                }

                int targetStaffId = (role != "Customer" && staff_id.HasValue && staff_id.Value > 0)
                    ? staff_id.Value
                    : appointment.staff_id;

                bool groomerBusy = _context.Appointments.Any(a =>
                    a.appointment_id != id &&
                    a.staff_id == targetStaffId &&
                    a.appointment_date.Date == appointment_date.Date &&
                    a.time_slot == time_slot &&
                    a.appointment_status != "Cancelled");

                if (groomerBusy)
                {
                    TempData["Error"] = $"Cannot reschedule to {time_slot} on {appointment_date:dd/MM/yyyy} — the assigned groomer is already booked for that slot.";
                    return RedirectToAction("Edit", new { id });
                }
            }

            appointment.appointment_date = appointment_date;
            appointment.time_slot = time_slot;
            if (!string.IsNullOrWhiteSpace(service_package))
            {
                appointment.service_package = service_package;
            }

            if (role != "Customer")
            {
                if (!string.IsNullOrWhiteSpace(appointment_status))
                {
                    appointment.appointment_status = appointment_status;
                }
                if (staff_id.HasValue && staff_id.Value > 0)
                {
                    appointment.staff_id = staff_id.Value;
                }
            }

            _context.SaveChanges();
            TempData["Success"] = "Appointment updated successfully.";
            return RedirectToAction("Index");
        }

        // ==========================================
        // DFD 3.3: CANCEL APPOINTMENT (Releases Slot - Customer, Staff & Admin)
        // ==========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Cancel(int id)
        {
            int? userId = HttpContext.Session.GetInt32("UserId");
            string? role = HttpContext.Session.GetString("UserRole");
            if (userId == null) return RedirectToAction("Login", "Account");

            var appointment = _context.Appointments.FirstOrDefault(a => a.appointment_id == id);
            if (appointment == null) return NotFound();

            if (role == "Customer" && appointment.customer_id != userId.Value)
                return Forbid();

            if (appointment.appointment_status == "Completed")
            {
                TempData["Error"] = "Completed appointments cannot be cancelled.";
                return RedirectToAction("Index");
            }

            if (appointment.appointment_status == "Cancelled")
            {
                TempData["Error"] = "This appointment is already cancelled.";
                return RedirectToAction("Index");
            }

            appointment.appointment_status = "Cancelled";
            _context.SaveChanges();

            TempData["Success"] = $"Appointment #{appointment.appointment_id} has been cancelled and the time slot is released.";
            return RedirectToAction("Index");
        }

        private void ReloadCreateViewBags(string? role, int userId)
        {
            ViewBag.TimeSlots = StandardTimeSlots;
            ViewBag.Groomers = GetActiveGroomersQuery().ToList();

            if (role == "Customer")
            {
                ViewBag.Pets = _context.Pets
                    .Where(p => p.customer_id == userId && !p.is_deleted)
                    .ToList();
            }
        }
    }
}