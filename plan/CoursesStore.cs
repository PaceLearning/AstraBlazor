// What the app writes besides Courses.razor: the records and the API client. Nothing about the store, which is
// generated from the page, see CoursesStore.g.cs.
//
// This is a design sketch, not code in the solution. Change anything here and I will read it back.

using Astra.Operations;

namespace Sample.Courses;

public sealed record Course(Guid Id, string Name);
public sealed record CourseDetail(Guid Id, string Description);
public sealed record NewCourse(string Name);
public sealed record CourseCreated(Course Course);

/// <summary>The failing answers of CreateCourse. Marked IFailure so the generator can tell them from the Course.</summary>
public sealed record NameTaken(string Name) : IFailure;
public sealed record Forbidden : IFailure;

/// <summary>The API client, as Pace has them. Not part of the design.</summary>
public interface ICourses
{
    Task<List<Course>> List(CancellationToken token);
    Task<CourseDetail> Detail(Guid courseId, CancellationToken token);
    Task<Outcome<Course, NameTaken, Forbidden>> Create(NewCourse input, CancellationToken token);
}
