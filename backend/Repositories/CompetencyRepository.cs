using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Repositories
{
    /// <summary>
    /// Competency records belong to one organization. Every query is limited to the caller's
    /// organization (from the token, via ITenantGuard); callers without one see nothing.
    /// </summary>
    public class CompetencyRepository : ICompetencyRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantGuard _tenant;

        public CompetencyRepository(ApplicationDbContext context, ITenantGuard tenant)
        {
            _context = context;
            _tenant = tenant;
        }

        // -1 matches no row: no organization means no data.
        private int Org => _tenant.OrganizationId ?? -1;

        public async Task<IEnumerable<Competency>> GetAllAsync()
        {
            return await _context.Competencies.Where(x => x.OrganizationId == Org).ToListAsync();
        }

        public async Task<Competency?> GetByIdAsync(int id)
        {
            return await _context.Competencies
                .FirstOrDefaultAsync(x => x.CompetencyId == id && x.OrganizationId == Org);
        }

        public async Task AddAsync(Competency competency)
        {
            // Never taken from the request body.
            competency.OrganizationId = _tenant.OrganizationId
                ?? throw new InvalidOperationException("Only organization users can create this record.");

            await _context.Competencies.AddAsync(competency);
        }

        public void Update(Competency competency)
        {
            _context.Competencies.Update(competency);
        }

        public void Delete(Competency competency)
        {
            _context.Competencies.Remove(competency);
        }

        public async Task SaveAsync()
        {
            await _context.SaveChangesAsync();
        }

        // Dashboard Methods (organization-scoped)

        public async Task<int> GetCompetencyCountAsync()
        {
            return await _context.Competencies.CountAsync(x => x.OrganizationId == Org);
        }

        public async Task<int> GetRoleCountAsync()
        {
            return await _context.Roles.CountAsync(x => x.OrganizationId == Org);
        }

        public async Task<int> GetRoleCompetencyCountAsync()
        {
            return await _context.RoleCompetencies.CountAsync(rc => rc.Role!.OrganizationId == Org);
        }

        // Role Competency Page

        public async Task<List<RoleCompetency>> GetRoleCompetenciesAsync(int roleId)
        {
            return await _context.RoleCompetencies
                .Include(rc => rc.Role)
                .Include(rc => rc.Competency)
                .Where(rc => rc.RoleId == roleId && rc.Role!.OrganizationId == Org)
                .ToListAsync();
        }
    }
}
