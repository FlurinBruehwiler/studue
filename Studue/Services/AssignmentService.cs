namespace Studue.Services;

public class AssignmentRuleException(string message) : Exception(message);

public class AssignmentService(DatabaseContext context)
{
    public Assignment Create(Student student, AssignmentModel model)
    {
        var assignment = new Assignment { CreatedBy = student, CreatedTime = Helper.Now() };

        SetValues(assignment, model, student);

        context.EditLog.Add(
            new EditLogEntry
            {
                Assignment = assignment,
                Student = student,
                Type = "add",
                DateTime = Helper.Now(),
            }
        );
        context.Assignements.Add(assignment);

        return assignment;
    }

    public void Update(Assignment assignment, Student student, AssignmentModel model)
    {
        RequireAttendance(assignment, student);
        RequireNoExam(assignment);

        SetValues(assignment, model, student);

        context.EditLog.Add(
            new EditLogEntry
            {
                Assignment = assignment,
                Student = student,
                Type = "change",
                DateTime = Helper.Now(),
            }
        );
    }

    // the only thing about an exam that students can change
    public void UpdateExamNotes(Assignment assignment, Student student, string? notes)
    {
        RequireAttendance(assignment, student);

        assignment.UpdatedBy = student;
        assignment.UpdatedTime = Helper.Now();
        assignment.Description = notes;

        context.EditLog.Add(
            new EditLogEntry
            {
                Assignment = assignment,
                Student = student,
                Type = "change",
                DateTime = Helper.Now(),
            }
        );
    }

    public void Delete(Assignment assignment, Student student)
    {
        RequireAttendance(assignment, student);
        RequireNoExam(assignment);

        assignment.IsDeleted = true;

        context.EditLog.Add(
            new EditLogEntry
            {
                Assignment = assignment,
                Student = student,
                Type = "delete",
                DateTime = Helper.Now(),
            }
        );
    }

    public static ModuleInstance? CurrentInstanceOf(Student student, string moduleCode) =>
        student.ModuleInstances.FirstOrDefault(x =>
            x.Module.Code == moduleCode && x.Semester == Helper.GetCurrentSemester()
        );

    public static bool Attends(Assignment assignment, Student student) =>
        student.ModuleInstances.Any(x => x.Id == assignment.ModuleInstance.Id);

    private static void RequireAttendance(Assignment assignment, Student student)
    {
        if (!Attends(assignment, student))
            throw new AssignmentRuleException(
                $"{student.StudentId} does not attend the module of assignment {assignment.Id}"
            );
    }

    private static void RequireNoExam(Assignment assignment)
    {
        if (assignment.ExamKind != null)
            throw new AssignmentRuleException(
                "Exams come from the exam plan on stundenplan.zhaw.ch, only their details can be changed"
            );
    }

    private static void SetValues(Assignment assignment, AssignmentModel formData, Student student)
    {
        if (string.IsNullOrWhiteSpace(formData.Title))
            throw new AssignmentRuleException("An assignment needs a title");

        var moduleInstance =
            CurrentInstanceOf(student, formData.ModuleCode)
            ?? throw new AssignmentRuleException(
                $"'{formData.ModuleCode}' is not a module {student.StudentId} attends"
            );

        assignment.UpdatedBy = student;
        assignment.UpdatedTime = Helper.Now();
        assignment.Title = formData.Title;
        assignment.Description = formData.Details;
        assignment.DueDateTime = new DateTime(formData.DueDate, formData.DueTime ?? new TimeOnly());
        assignment.Mandatory = formData.Type == AssignmentType.Mandatory;
        assignment.ModuleInstance = moduleInstance;
    }
}
