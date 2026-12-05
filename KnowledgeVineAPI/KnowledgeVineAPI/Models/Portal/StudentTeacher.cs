namespace KnowledgeVineAPI.Models.Portal;

public sealed class StudentTeacher
{
    public Guid StudentId { get; set; }
    public Guid TeacherUserId { get; set; }
    public Guid? AssignedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
}
