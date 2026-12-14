namespace TalentSphereAPI.DTOs.Batch
{
    public class MentorBatchesResponseDto
    {
        public int EmployeeId { get; set; }
        public string EmployeeName { get; set; } = string.Empty;

        public string? ProfilePhotoUrl { get; set; }
        public int TotalRecords { get; set; }
        /// <summary>Distinct students across all matching batches (not just this page); a student in two batches counts once.</summary>
        public int TotalStudents { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int TotalPages { get; set; }

        public List<MentorBatchDto> Batches { get; set; }
            = new List<MentorBatchDto>();
    }
}