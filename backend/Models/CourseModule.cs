using System.ComponentModel.DataAnnotations;

namespace TalentSphereAPI.Models
{
    public class CourseModule
    {
        [Key]
        public int ModuleId { get; set; }

        [Required]
        public int CourseId { get; set; }

        [Required]
        public int ModuleNumber { get; set; }

        [Required]
        [MaxLength(200)]
        public string ModuleName { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        // Module progress: planned teaching time; null = not specified.
        public int? EstimatedDurationMinutes { get; set; }

        // Course planning: how many class sessions this module is planned to take; null = not planned yet.
        public int? PlannedClassCount { get; set; }

        // A module that is still referenced (classes, reports, published syllabus versions)
        // is archived instead of deleted when it is removed from the syllabus.
        public bool IsArchived { get; set; }

        public Course Course { get; set; } = null!;

        public ICollection<CourseTopic> Topics { get; set; }
            = new List<CourseTopic>();
    }
}