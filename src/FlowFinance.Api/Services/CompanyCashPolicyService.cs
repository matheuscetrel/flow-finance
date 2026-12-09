using FlowFinance.Api.Data;
using FlowFinance.Api.Domain;
using FlowFinance.Api.Dtos;
using Microsoft.EntityFrameworkCore;

namespace FlowFinance.Api.Services;

public interface ICompanyCashPolicyService
{
    Task<CompanyCashPolicyResponse?> GetAsync(Guid companyId, CancellationToken cancellationToken);

    Task<CompanyCashPolicyResponse?> UpdateAsync(
        Guid companyId,
        UpdateCompanyCashPolicyRequest request,
        CancellationToken cancellationToken);
}

public sealed class CompanyCashPolicyService(FlowFinanceDbContext db) : ICompanyCashPolicyService
{
    public async Task<CompanyCashPolicyResponse?> GetAsync(Guid companyId, CancellationToken cancellationToken)
    {
        var company = await db.Companies.AsNoTracking()
            .Where(x => x.Id == companyId)
            .Select(x => new { x.Id, x.Name })
            .FirstOrDefaultAsync(cancellationToken);
        if (company is null)
            return null;

        var policy = await db.CompanyCashPolicies.AsNoTracking()
            .FirstOrDefaultAsync(x => x.CompanyId == companyId, cancellationToken);
        return new CompanyCashPolicyResponse(
            company.Id,
            company.Name,
            policy?.CarryForwardBalance ?? false,
            policy?.CycleGenerationStartCompetence ?? new DateOnly(2026, 12, 1));
    }

    public async Task<CompanyCashPolicyResponse?> UpdateAsync(
        Guid companyId,
        UpdateCompanyCashPolicyRequest request,
        CancellationToken cancellationToken)
    {
        if (request.CycleGenerationStartCompetence.Day != 1)
            throw new ArgumentException("A competência inicial deve ser o primeiro dia do mês.");

        var company = await db.Companies.FirstOrDefaultAsync(x => x.Id == companyId, cancellationToken);
        if (company is null)
            return null;

        var policy = await db.CompanyCashPolicies
            .FirstOrDefaultAsync(x => x.CompanyId == companyId, cancellationToken);
        if (policy is null)
        {
            policy = new CompanyCashPolicy { CompanyId = companyId };
            db.CompanyCashPolicies.Add(policy);
        }

        policy.CarryForwardBalance = request.CarryForwardBalance;
        policy.CycleGenerationStartCompetence = request.CycleGenerationStartCompetence;
        policy.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(companyId, cancellationToken);
    }
}
