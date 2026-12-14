namespace TalentSphereAPI.Models

{

    public class Role

    {

        public int RoleId { get; set; }

        public string RoleName { get; set; } = string.Empty;

        public string? Description { get; set; }

        /// <summary>Owning organization (Phase 3 tenant isolation). Set from the caller's token, never the request.</summary>
        public int? OrganizationId { get; set; }

        public ICollection<RoleCompetency>? RoleCompetencies { get; set; }

    }

}
