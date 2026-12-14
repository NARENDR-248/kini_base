using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Repositories
{
    /// <summary>
    /// Role records belong to one organization. Every query is limited to the caller's
    /// organization (from the token, via ITenantGuard); callers without one see nothing.
    /// </summary>
    public class RoleRepository : IRoleRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantGuard _tenant;

        public RoleRepository(ApplicationDbContext context, ITenantGuard tenant)
        {
            _context = context;
            _tenant = tenant;
        }

        // -1 matches no row: no organization means no data.
        private int Org => _tenant.OrganizationId ?? -1;

        public async Task<IEnumerable<Role>> GetAllAsync()
        {
            return await _context.Roles.Where(x => x.OrganizationId == Org).ToListAsync();
        }

        public async Task<Role?> GetByIdAsync(int id)
        {
            return await _context.Roles
                .FirstOrDefaultAsync(x => x.RoleId == id && x.OrganizationId == Org);
        }

        public async Task AddAsync(Role role)
        {
            // Never taken from the request body.
            role.OrganizationId = _tenant.OrganizationId
                ?? throw new InvalidOperationException("Only organization users can create this record.");

            await _context.Roles.AddAsync(role);
        }

        public void Update(Role role)
        {
            _context.Roles.Update(role);
        }

        public void Delete(Role role)
        {
            _context.Roles.Remove(role);
        }

        public async Task SaveAsync()
        {
            await _context.SaveChangesAsync();
        }
    }
}
