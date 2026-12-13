using ServisYolcu.Core.DTOs.Company;

namespace ServisYolcu.Core.Interfaces;

public interface ICompanyService
{
    Task<IEnumerable<CompanyDto>> GetAllAsync(bool? isActive = null);
    Task<CompanyDto?> GetByIdAsync(int id);
    Task<CompanyDto> CreateAsync(CreateCompanyDto dto);
    Task<CompanyDto> UpdateAsync(int id, UpdateCompanyDto dto, bool preserveCode = false);
    Task ActivateAsync(int id);
    Task DeactivateAsync(int id);
}
