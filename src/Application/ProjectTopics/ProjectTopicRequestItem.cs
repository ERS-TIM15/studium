using Domain.ProjectTopics;

namespace Application.ProjectTopics;

/// <summary>
/// Prikaz podnetog zahteva za izradu projektne teme.
/// </summary>
public sealed record ProjectTopicRequestItem(
    Guid Id,
    Guid TeamId,
    Guid ProjectTopicId,
    Guid RequestedByStudentId,
    string Status,
    DateTimeOffset SubmittedAtUtc)
{
    public static ProjectTopicRequestItem From(ProjectTopicRequest request) =>
        new(request.Id,
            request.TeamId,
            request.ProjectTopicId,
            request.RequestedByStudentId,
            FormatStatus(request.Status),
            request.SubmittedAtUtc);

    public static string FormatStatus(ProjectTopicRequestStatus status) => status switch
    {
        ProjectTopicRequestStatus.Pending => "Na čekanju",
        ProjectTopicRequestStatus.Approved => "Odobren",
        ProjectTopicRequestStatus.Rejected => "Odbijen",
        ProjectTopicRequestStatus.Withdrawn => "Povučen",
        _ => status.ToString()
    };
}
