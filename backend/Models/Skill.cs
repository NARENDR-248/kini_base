namespace TalentSphereAPI.Models

{

    public class Skill

    {

        public int SkillId { get; set; }

        public string Name { get; set; } = string.Empty;

        public string Category { get; set; } = string.Empty;

        public string Type { get; set; } = string.Empty;

        /// <summary>Owning organization (Phase 3 tenant isolation). Set from the caller's token, never the request.</summary>
        public int? OrganizationId { get; set; }

    }

}
