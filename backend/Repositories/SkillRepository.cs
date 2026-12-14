using Microsoft.EntityFrameworkCore;
using TalentSphereAPI.Authorization;
using TalentSphereAPI.Data;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Repositories
{
    /// <summary>
    /// Skill records belong to one organization. Every query is limited to the caller's
    /// organization (from the token, via ITenantGuard); callers without one see nothing.
    /// </summary>
    public class SkillRepository : ISkillRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantGuard _tenant;

        public SkillRepository(ApplicationDbContext context, ITenantGuard tenant)
        {
            _context = context;
            _tenant = tenant;
        }

        // -1 matches no row: no organization means no data.
        private int Org => _tenant.OrganizationId ?? -1;

        public async Task<IEnumerable<Skill>> GetAllAsync()
        {
            return await _context.Skills.Where(x => x.OrganizationId == Org).ToListAsync();
        }

        public async Task<Skill?> GetByIdAsync(int id)
        {
            return await _context.Skills
                .FirstOrDefaultAsync(x => x.SkillId == id && x.OrganizationId == Org);
        }

        public async Task AddAsync(Skill skill)
        {
            // Never taken from the request body.
            skill.OrganizationId = _tenant.OrganizationId
                ?? throw new InvalidOperationException("Only organization users can create this record.");

            await _context.Skills.AddAsync(skill);
        }

        public void Update(Skill skill)
        {
            _context.Skills.Update(skill);
        }

        public void Delete(Skill skill)
        {
            _context.Skills.Remove(skill);
        }

        public async Task SaveAsync()
        {
            await _context.SaveChangesAsync();
        }
    }
}
