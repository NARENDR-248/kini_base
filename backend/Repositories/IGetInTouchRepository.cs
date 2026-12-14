using TalentSphereAPI.DTOs;
using TalentSphereAPI.Models;

namespace TalentSphereAPI.Repositories.Interfaces
{
    public interface IGetInTouchRepository
    {
        /// <param name="organizationId">The institute whose site the form is on (server-decided).</param>
        Task<GetInTouch> CreateAsync(GetInTouchDto dto, int? organizationId = null, string? source = null);
        Task<List<GetInTouch>> GetAllAsync();
        Task<GetInTouch?> GetByIdAsync(int id);
    }
}

