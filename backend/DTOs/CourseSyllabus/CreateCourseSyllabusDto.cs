namespace TalentSphereAPI.DTOs.CourseSyllabus
{
    public class CreateCourseSyllabusDto
    {
        public string Description { get; set; } = string.Empty;

        public List<CreateCourseModuleDto> Modules { get; set; }
            = new();
    }

    public class CreateCourseModuleDto
    {
        // Existing module to update (keeps its id, classes and progress). Null = match by ModuleNumber, else new.
        public int? ModuleId { get; set; }

        public int? EstimatedDurationMinutes { get; set; }
        // Planned class sessions for the module. Null keeps the current value (screens that don't send it
        // leave it unchanged); 0 clears the plan.
        public int? PlannedClassCount { get; set; }

        public int ModuleNumber { get; set; }

        public string ModuleName { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public List<CreateCourseTopicDto> Topics { get; set; }
            = new();
    }

    public class CreateCourseTopicDto
    {
        // Existing topic to update. Null = match by TopicNumber within the module, else new.
        public int? TopicId { get; set; }

        // Null keeps the current value (new topics are mandatory).
        public bool? IsMandatory { get; set; }

        public int TopicNumber { get; set; }

        public string TopicName { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public List<CreateCourseLessonDto> Lessons { get; set; }
            = new();
    }

    public class CreateCourseLessonDto
    {
        public int? LessonId { get; set; }

        public int LessonNumber { get; set; }

        public string LessonName { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;
    }
}