using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ServisYolcu.Core.DTOs.Company;
using ServisYolcu.Core.Interfaces;

namespace ServisYolcu.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class CompaniesController : ControllerBase
{
    private readonly ICompanyService _companyService;

    public CompaniesController(ICompanyService companyService)
    {
        _companyService = companyService;
    }

    private int CompanyId => int.Parse(User.FindFirstValue("CompanyId")!);

    [HttpGet]
    public async Task<ActionResult<IEnumerable<CompanyDto>>> GetAll([FromQuery] bool? isActive)
    {
        if (CompanyId != 0)
        {
            var company = await _companyService.GetByIdAsync(CompanyId);
            return Ok(company is not null && (!isActive.HasValue || company.IsActive == isActive.Value)
                ? new[] { company }
                : Array.Empty<CompanyDto>());
        }

        var companies = await _companyService.GetAllAsync(isActive);
        return Ok(companies);
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<CompanyDto>> GetById(int id)
    {
        if (CompanyId != 0 && CompanyId != id) return NotFound();

        var company = await _companyService.GetByIdAsync(id);
        if (company is null) return NotFound();

        return Ok(company);
    }

    [HttpPost]
    public async Task<ActionResult<CompanyDto>> Create([FromBody] CreateCompanyDto dto)
    {
        if (CompanyId != 0) return Forbid();

        var company = await _companyService.CreateAsync(dto);
        return CreatedAtAction(nameof(GetById), new { id = company.Id }, company);
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<CompanyDto>> Update(int id, [FromBody] UpdateCompanyDto dto)
    {
        if (CompanyId != 0 && CompanyId != id) return NotFound();

        var company = await _companyService.UpdateAsync(id, dto, preserveCode: CompanyId != 0);
        return Ok(company);
    }

    [HttpPatch("{id:int}/activate")]
    public async Task<IActionResult> Activate(int id)
    {
        if (CompanyId != 0) return Forbid();

        await _companyService.ActivateAsync(id);
        return NoContent();
    }

    [HttpPatch("{id:int}/deactivate")]
    public async Task<IActionResult> Deactivate(int id)
    {
        if (CompanyId != 0) return Forbid();

        await _companyService.DeactivateAsync(id);
        return NoContent();
    }
}
