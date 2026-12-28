using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;

namespace Studue.Services;

// The exam plan ("Prüfungsplan") on stundenplan.zhaw.ch is a period of its own next to the
// semester. Its exams are stored as assignments of the module instance, so the whole class
// shares them. Students can add notes to them (the description), everything else is only
// changed here.
public partial class ExamService(DatabaseContext context, ILogger<ExamService> logger)
{
    // An exam that no student of the module instance has in their plan for this long is gone
    private const int DaysUntilRemoved = 3;

    private static readonly CultureInfo DisplayCulture = CultureInfo.GetCultureInfo("en-GB");

    // "IT.DB.sp1" is a written exam, "IT.ADS.mp4" an oral one. The other kinds (nz, np, ne) are
    // extra time for individual students. They must never be stored: everyone in the module
    // instance would see them.
    [GeneratedRegex(@"\.(?<kind>sp|mp)\d*$", RegexOptions.IgnoreCase)]
    private static partial Regex ExamCodeRegex { get; }

    // null if there is no plan (yet) or it could not be fetched; never throws for a failing site
    public async Task<List<ZhawCalendarExport.ExportedLesson>?> FetchExamPlan(
        string studentId,
        string semester
    )
    {
        try
        {
            var plan = await DownloadExamPlan(studentId, semester);
            if (plan == null)
                logger.LogInformation("No {semester} exam plan for {studentId}", semester, studentId);

            return plan;
        }
        catch (Exception e)
            when (e is HttpRequestException or TaskCanceledException or FormatException)
        {
            logger.LogWarning(e, "Failed to fetch the exam plan for {studentId}", studentId);
            return null;
        }
    }

    // Needs Student.ModuleInstances with their Module loaded
    public async Task ApplyExamPlan(
        Student student,
        string semester,
        List<ZhawCalendarExport.ExportedLesson> plan
    )
    {
        foreach (var moduleInstance in student.ModuleInstances.Where(x => x.Semester == semester))
        {
            // Id 0 is an instance this same refresh has just created
            var stored =
                moduleInstance.Id == 0
                    ? []
                    : await context
                        .Assignements.Where(x =>
                            x.ModuleInstance.Id == moduleInstance.Id && x.ExamKind != null
                        )
                        .ToListAsync();

            ApplyExams(
                moduleInstance,
                stored,
                plan.Where(x => x.ModuleCode == moduleInstance.Module.Code).ToList()
            );
        }
    }

    private void ApplyExams(
        ModuleInstance moduleInstance,
        List<Assignment> stored,
        List<ZhawCalendarExport.ExportedLesson> plan
    )
    {
        var now = Helper.Now();
        var today = DateOnly.FromDateTime(now);

        // Students of one module instance can be in different exam groups, which so far only
        // differed in their rooms. This plan only knows the student's own group.
        foreach (var group in plan.GroupBy(x => x.FullCode))
        {
            var match = ExamCodeRegex.Match(group.Key);
            if (!match.Success)
                continue;

            var kind = match.Groups["kind"].Value.Equals("mp", StringComparison.OrdinalIgnoreCase)
                ? ExamKind.Oral
                : ExamKind.Written;

            foreach (var (day, exams) in group.GroupBy(x => x.Date).OrderBy(x => x.Key).Index())
            {
                var assignment = stored.FirstOrDefault(x => x.ExamKind == kind && x.ExamDay == day);
                if (assignment == null)
                {
                    assignment = new Assignment
                    {
                        ModuleInstance = moduleInstance,
                        ExamKind = kind,
                        ExamDay = day,
                        Title = kind == ExamKind.Oral ? "Oral semester exam" : "Semester exam",
                        Mandatory = true,
                        CreatedTime = now,
                        UpdatedTime = now,
                    };
                    context.Assignements.Add(assignment);
                    stored.Add(assignment);
                }

                assignment.ExamGroups.RemoveAll(x => x.Code == group.Key);
                assignment.ExamGroups.Add(
                    new ExamGroup
                    {
                        Code = group.Key,
                        Start = exams.Min(x => x.Date.ToDateTime(x.Start)),
                        End = exams.Max(x => x.Date.ToDateTime(x.End)),
                        Details = FormatSittings(exams),
                        LastSeen = today,
                    }
                );
            }
        }

        foreach (var assignment in stored)
        {
            assignment.ExamGroups.RemoveAll(x => x.LastSeen < today.AddDays(-DaysUntilRemoved));
            assignment.IsDeleted = assignment.ExamGroups.Count == 0;
        }

        foreach (var assignment in stored.Where(x => !x.IsDeleted))
        {
            // everyone sees the earliest one, which is wrong for the other groups
            if (assignment.ExamGroups.DistinctBy(x => (x.Start, x.End)).Count() > 1)
                logger.LogWarning(
                    "The exam groups of assignment {assignmentId} ({module}) have different times: {groups}",
                    assignment.Id,
                    moduleInstance.Module.Code,
                    string.Join(", ", assignment.ExamGroups.Select(x => $"{x.Code} {x.Start:s}"))
                );

            var start = assignment.ExamGroups.Min(x => x.Start);
            // the plan of an oral exam is the time window of the whole group, so there is no
            // time to show; midnight is how an assignment without one is stored
            assignment.DueDateTime = assignment.ExamKind == ExamKind.Oral ? start.Date : start;
            assignment.ExamEnd = assignment.ExamGroups.Max(x => x.End);
            assignment.ExamInfo = Describe(
                assignment,
                severalDays: stored.Count(x => !x.IsDeleted && x.ExamKind == assignment.ExamKind) > 1
            );
        }
    }

    private static string FormatSittings(IEnumerable<ZhawCalendarExport.ExportedLesson> exams) =>
        string.Join(
            '\n',
            exams
                .GroupBy(x => (x.Date, x.Start, x.End))
                .OrderBy(x => x.Key)
                .Select(x =>
                {
                    var rooms = x.Select(y => y.Room)
                        .Where(y => y != "")
                        .Distinct()
                        .Order(StringComparer.Ordinal)
                        .ToList();

                    var time =
                        $"{x.Key.Date.ToString("dddd, d MMMM", DisplayCulture)}, {x.Key.Start:HH\\:mm}–{x.Key.End:HH\\:mm}";

                    return rooms.Count == 0
                        ? time
                        : $"{time}, {(rooms.Count == 1 ? "room" : "rooms")} {string.Join(", ", rooms)}";
                })
        );

    private static string Describe(Assignment assignment, bool severalDays)
    {
        var groups = assignment.ExamGroups.OrderBy(x => x.Code, StringComparer.Ordinal).ToList();

        var lines = new List<string>();
        foreach (var group in groups)
        {
            if (groups.Count > 1)
                lines.Add($"Exam group {group.Code}:");

            lines.Add(group.Details);
        }

        if (assignment.ExamKind == ExamKind.Oral)
            lines.Add(
                severalDays
                    ? "This is the time of the whole group, which is examined over several days. Your own slot is on one of them."
                    : "This is the time of the whole group, not your own slot."
            );

        lines.Add("Taken from the exam plan on https://stundenplan.zhaw.ch");

        return string.Join('\n', lines);
    }

    // null when there is no plan: not published yet, or not a student of the School of
    // Engineering (the other department has no exam plans and answers with its lessons)
    private static async Task<List<ZhawCalendarExport.ExportedLesson>?> DownloadExamPlan(
        string studentId,
        string semester
    )
    {
        // the export is the export of the last search in the session, so it needs its own cookies
        using var handler = new HttpClientHandler { CookieContainer = new CookieContainer() };
        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(10) };

        using var search = await client.PostAsync(
            "https://stundenplan.zhaw.ch/",
            new FormUrlEncodedContent(
                [
                    new KeyValuePair<string, string>("ctl00$SelectionContent$txtSearch", studentId),
                    new KeyValuePair<string, string>("ctl00$SelectionContent$selDepartment", "T"),
                    new KeyValuePair<string, string>(
                        "ctl00$SelectionContent$selPeriodVersion",
                        PeriodOf(semester)
                    ),
                ]
            )
        );
        search.EnsureSuccessStatusCode();

        // an unknown period or student comes back as a page without a search result
        if (!(await search.Content.ReadAsStringAsync()).Contains("searchHighlight"))
            return null;

        using var export = await client.GetAsync("https://stundenplan.zhaw.ch/Default.aspx?ExpCal=1");
        export.EnsureSuccessStatusCode();

        if (export.Content.Headers.ContentType?.MediaType != "text/calendar")
            return null;

        return ZhawCalendarExport.Parse(await export.Content.ReadAsStringAsync());
    }

    // "HS2026" => "SEP HS26"
    private static string PeriodOf(string semester) => $"SEP {semester[..2]}{semester[^2..]}";
}
