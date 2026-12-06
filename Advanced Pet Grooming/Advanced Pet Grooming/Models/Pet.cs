using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Advanced_Pet_Grooming.Models
{
    public class Pet
    {
        [Key]
        [Column("PetID")]
        public int pet_id { get; set; }

        [Required]
        [Column("CustomerID")]
        public int customer_id { get; set; }

        [Required, StringLength(100)]
        [Column("PetName")]
        public string pet_name { get; set; } = string.Empty;

        [Required, StringLength(50)]
        [Column("PetType")]
        public string pet_type { get; set; } = string.Empty;

        [Column("Breed")]
        public string? breed { get; set; }

        [Required, StringLength(20)]
        [Column("Gender")]
        public string gender { get; set; } = string.Empty;

        [Required]
        [Column("Age")]
        public int age { get; set; }

        [Required, StringLength(30)]
        [Column("SizeCategory")]
        public string size_category { get; set; } = string.Empty;

        // Vaccination Information
        [Column("IsVaccinated")]
        public bool is_vaccinated { get; set; } = false;

        [StringLength(100)]
        [Column("VaccineName")]
        public string? vaccine_name { get; set; }

        [Column("VaccinationDate")]
        public DateTime? vaccination_date { get; set; }

        [Column("VaccinationExpiryDate")]
        public DateTime? vaccination_expiry_date { get; set; }

        // Medical Information
        [StringLength(1000, ErrorMessage = "Medical notes cannot exceed 1000 characters.")]
        [RegularExpression(@"^[a-zA-Z0-9\s.,!?'\""()\-:;\/&+#%]*$",
                    ErrorMessage = "Medical notes may only contain letters, numbers, spaces, and normal punctuation.")]
        [Column("MedicalNotes")]
        public string? medical_record { get; set; }

        [StringLength(500, ErrorMessage = "Pet remark cannot exceed 500 characters.")]
        [RegularExpression(@"^[a-zA-Z0-9\s.,!?'\""()\-:;\/&+#%]*$",
            ErrorMessage = "Pet remark may only contain letters, numbers, spaces, and normal punctuation.")]
        [Column("PetRemark")]
        public string? pet_remark { get; set; }

        // Soft Delete Flag
        [Column("IsDeleted")]
        public bool is_deleted { get; set; } = false;

        // Navigation properties
        [ForeignKey("customer_id")]
        public Customer? Customer { get; set; }
        public ICollection<PetPhoto>? PetPhotos { get; set; }
        public ICollection<Appointment>? Appointments { get; set; }
    }
}