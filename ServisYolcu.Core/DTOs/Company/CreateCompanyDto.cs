using System.ComponentModel.DataAnnotations;

namespace ServisYolcu.Core.DTOs.Company;

public class CreateCompanyDto
{
    [Required]
    [MaxLength(100)]
    public string Name { get; set; } = string.Empty;
}
