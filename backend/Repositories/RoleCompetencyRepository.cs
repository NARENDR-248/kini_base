using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Repositories
{
    /// <summary>
    /// A role-competency link belongs to the organization of its role. Queries are
    /// limited to the caller's organization; the controller checks that both the role
    /// and the competency are the caller's before creating or changing a link.
    /// </summary>
    public class RoleCompetencyRepository : IRoleCompetencyRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantGuard _tenant;

        public RoleCompetencyRepository(ApplicationDbContext context, ITenantGuard tenant)
        {
            _context = context;
            _tenant = tenant;
        }

        private int Org => _tenant.OrganizationId ?? -1;

        public async Task<IEnumerable<RoleCompetency>> GetAllAsync()
        {
            return await _context.RoleCompetencies
                .Include(x => x.Role)
                .Include(x => x.Competency)
                .Where(x => x.Role!.OrganizationId == Org)
                .ToListAsync();
        }

        public async Task<RoleCompetency?> GetByIdAsync(int id)
        {
            return await _context.RoleCompetencies
                .Include(x => x.Role)
                .Include(x => x.Competency)
                .FirstOrDefaultAsync(x => x.RoleCompetencyId == id && x.Role!.OrganizationId == Org);
        }

        public async Task AddAsync(RoleCompetency roleCompetency)
        {
            await _context.RoleCompetencies.AddAsync(roleCompetency);
        }

        public void Update(RoleCompetency roleCompetency)
        {
            _context.RoleCompetencies.Update(roleCompetency);
        }

        public void Delete(RoleCompetency roleCompetency)
        {
            _context.RoleCompetencies.Remove(roleCompetency);
        }

        public async Task SaveAsync()
        {
            await _context.SaveChangesAsync();
        }
    }
}
