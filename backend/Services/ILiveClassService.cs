using TalentSphereAPI.DTOs.LiveClass;
using TalentSphereAPI.Services.ModuleProgress;

namespace TalentSphereAPI.Services

{

    public interface ILiveClassService

    {

        Task<(IEnumerable<LiveClassResponseDto> Classes, int TotalCount)>

            GetAllAsync(LiveClassQueryParameters query, ProgressActor? actor = null);

        Task<LiveClassResponseDto?> GetByIdAsync(int id, ProgressActor? actor = null);

        Task<LiveClassResponseDto> CreateAsync(
    CreateLiveClassDto dto, ProgressActor? actor = null);

        Task<bool> UpdateAsync(int id, UpdateLiveClassDto dto, ProgressActor? actor = null);

        Task<bool> DeleteAsync(int id, ProgressActor? actor = null);

        Task<bool> StartClassAsync(int id, ProgressActor? actor = null);

        Task<bool> EndClassAsync(int id, DateTime? endedAtUtc = null, ProgressActor? actor = null);

        Task<bool> CancelClassAsync(int id, ProgressActor? actor = null);

        Task<IEnumerable<LiveClassListDto>> GetTodaysClassesAsync(ProgressActor? actor = null);

        Task<JoinLiveClassResponseDto> JoinLiveClassAsync(int liveClassId);

    }

}
