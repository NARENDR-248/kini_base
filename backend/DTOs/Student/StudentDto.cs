namespace TalentSphereAPI.DTOs.Student

{

    public class StudentDto

    {

        public int StudentId { get; set; }

        public string FirstName { get; set; } = string.Empty;

        public string LastName { get; set; } = string.Empty;

        public string Email { get; set; } = string.Empty;

        public string Phone { get; set; } = string.Empty;
        public int CourseId { get; set; }
        public string CourseName { get; set; } = string.Empty;

        public int BatchId { get; set; }
        public string BatchName { get; set; } = string.Empty;

        public int? MentorId { get; set; }
        public string MentorName { get; set; } = string.Empty;

        // Batch details for the profile's Enrollment Details card (mode, dates).
        public string? BatchType { get; set; }
        public DateTime? BatchStartDate { get; set; }
        public DateTime? BatchEndDate { get; set; }

        /// <summary>When the student was enrolled in this course (StudentEnrollments); detail responses only.</summary>
        public DateTime? EnrolledAt { get; set; }

        public string CourseDates { get; set; } = string.Empty;

        public decimal Attendance { get; set; }

        public int AssessmentsCleared { get; set; }

        public string Status { get; set; } = string.Empty;

        public string? ProfilePhotoUrl { get; set; }
    }
}

    


