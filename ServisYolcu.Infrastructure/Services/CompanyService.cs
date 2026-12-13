using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using ServisYolcu.Core.DTOs.Company;
using ServisYolcu.Core.Entities;
using ServisYolcu.Core.Interfaces;
using ServisYolcu.Infrastructure.Data;

namespace ServisYolcu.Infrastructure.Services;

public class CompanyService : ICompanyService
{
    private readonly AppDbContext _context;

    public CompanyService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<IEnumerable<CompanyDto>> GetAllAsync(bool? isActive = null)
    {
        var query = _context.Companies.AsQueryable();

        if (isActive.HasValue)
            query = query.Where(c => c.IsActive == isActive.Value);

        return await query
            .OrderBy(c => c.Name)
            .Select(MapToDtoExpression())
            .ToListAsync();
    }

    public async Task<CompanyDto?> GetByIdAsync(int id)
    {
        return await _context.Companies
            .Where(c => c.Id == id)
            .Select(MapToDtoExpression())
            .FirstOrDefaultAsync();
    }

    public async Task<CompanyDto> CreateAsync(CreateCompanyDto dto)
    {
        var normalizedName = NormalizeName(dto.Name);
        var companyCode = await GenerateUniqueCompanyCodeAsync(normalizedName);

        var company = new Company
        {
            Name = normalizedName,
            CompanyCode = companyCode,
            IsActive = true,
        };

        _context.Companies.Add(company);
        await _context.SaveChangesAsync();

        return MapToDto(company);
    }

    public async Task<CompanyDto> UpdateAsync(int id, UpdateCompanyDto dto, bool preserveCode = false)
    {
        var company = await _context.Companies.FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new KeyNotFoundException("Şirket bulunamadı.");

        var normalizedName = NormalizeName(dto.Name);
        var normalizedCurrentName = NormalizeName(company.Name);
        var companyCode = preserveCode || normalizedName == normalizedCurrentName
            ? company.CompanyCode
            : await GenerateUniqueCompanyCodeAsync(normalizedName, id);

        company.Name = normalizedName;
        company.CompanyCode = companyCode;

        await _context.SaveChangesAsync();

        return MapToDto(company);
    }

    public async Task ActivateAsync(int id)
    {
        var company = await _context.Companies.FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new KeyNotFoundException("Şirket bulunamadı.");

        company.IsActive = true;
        await _context.SaveChangesAsync();
    }

    public async Task DeactivateAsync(int id)
    {
        var company = await _context.Companies.FirstOrDefaultAsync(c => c.Id == id)
            ?? throw new KeyNotFoundException("Şirket bulunamadı.");

        company.IsActive = false;
        await _context.SaveChangesAsync();
    }

    private async Task<string> GenerateUniqueCompanyCodeAsync(string companyName, int? excludeCompanyId = null)
    {
        var prefix = BuildPrefix(companyName);
        var alternatePrefix = BuildAlternatePrefix(companyName, prefix);

        var prefixes = new[] { prefix, alternatePrefix }
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct()
            .Cast<string>()
            .ToList();

        var existingCodes = await _context.Companies
            .Where(c => (!excludeCompanyId.HasValue || c.Id != excludeCompanyId.Value)
                        && prefixes.Any(p => EF.Functions.Like(c.CompanyCode, p + "%")))
            .Select(c => c.CompanyCode)
            .ToListAsync();

        var usedCodes = existingCodes.ToHashSet(StringComparer.OrdinalIgnoreCase);

        var digits = 4;
        while (true)
        {
            var triesForCurrentDigits = 0;
            var maxTries = Math.Max(2000, prefixes.Count * 1200);

            while (triesForCurrentDigits < maxTries)
            {
                var selectedPrefix = prefixes[Random.Shared.Next(prefixes.Count)];
                var minValue = digits == 4
                    ? 1000
                    : (int)Math.Min(int.MaxValue, Math.Pow(10, digits - 1));
                var upperExclusive = (int)Math.Min(int.MaxValue, Math.Pow(10, digits));
                var value = Random.Shared.Next(minValue, upperExclusive);
                var candidate = $"{selectedPrefix}{value}";

                if (usedCodes.Add(candidate))
                    return candidate;

                triesForCurrentDigits++;
            }

            // Aynı hane aralığında çakışma yoğunlaşırsa kod alanını büyüt.
            digits++;
        }
    }

    private static string NormalizeName(string value)
    {
        var name = value.Trim();
        if (string.IsNullOrWhiteSpace(name))
            throw new InvalidOperationException("Şirket adı boş olamaz.");

        return name;
    }

    private static string BuildPrefix(string companyName)
    {
        var words = ExtractWords(companyName);
        if (words.Count == 0)
            return "CP";

        string prefix;
        if (words.Count >= 2)
        {
            prefix = string.Concat(words.Take(3).Select(w => w[0]));
        }
        else
        {
            prefix = words[0].Length >= 3 ? words[0][..3] : words[0];
        }

        if (prefix.Length < 2)
            prefix = (prefix + "CP")[..2];

        return prefix[..Math.Min(3, prefix.Length)].ToUpperInvariant();
    }

    private static string? BuildAlternatePrefix(string companyName, string currentPrefix)
    {
        var letters = string.Concat(ExtractWords(companyName));
        if (letters.Length < 3)
            return null;

        var alt = letters[..3].ToUpperInvariant();
        return alt == currentPrefix ? null : alt;
    }

    private static List<string> ExtractWords(string text)
    {
        var normalized = text.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normalized.Length);

        foreach (var ch in normalized)
        {
            var category = CharUnicodeInfo.GetUnicodeCategory(ch);
            if (category == UnicodeCategory.NonSpacingMark)
                continue;

            sb.Append(ch);
        }

        return sb.ToString()
            .ToUpperInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(word => new string(word.Where(char.IsLetter).ToArray()))
            .Where(word => word.Length > 0)
            .ToList();
    }

    private static CompanyDto MapToDto(Company c) => new()
    {
        Id = c.Id,
        Name = c.Name,
        CompanyCode = c.CompanyCode,
        IsActive = c.IsActive,
        CreatedAt = c.CreatedAt,
    };

    private static System.Linq.Expressions.Expression<Func<Company, CompanyDto>> MapToDtoExpression() => c => new CompanyDto
    {
        Id = c.Id,
        Name = c.Name,
        CompanyCode = c.CompanyCode,
        IsActive = c.IsActive,
        CreatedAt = c.CreatedAt,
    };
}
