using Domain.ProjectTopics;

namespace Application.ProjectTopics;

public enum ProjectTopicRequestUpdateStatus
{
    Updated,
    Conflict,
    NotFound,
    TeamAlreadyHasApprovedTopic,
    Canceled
}

public sealed record ProjectTopicRequestUpdateResult(ProjectTopicRequestUpdateStatus Status)
{
    public bool IsSuccess => Status == ProjectTopicRequestUpdateStatus.Updated;

    public static ProjectTopicRequestUpdateResult Updated() =>
        new(ProjectTopicRequestUpdateStatus.Updated);

    public static ProjectTopicRequestUpdateResult Conflict() =>
        new(ProjectTopicRequestUpdateStatus.Conflict);

    public static ProjectTopicRequestUpdateResult NotFound() =>
        new(ProjectTopicRequestUpdateStatus.NotFound);

    public static ProjectTopicRequestUpdateResult TeamAlreadyHasApprovedTopic() =>
        new(ProjectTopicRequestUpdateStatus.TeamAlreadyHasApprovedTopic);

    public static ProjectTopicRequestUpdateResult Canceled() =>
        new(ProjectTopicRequestUpdateStatus.Canceled);
}

/// <summary>
/// Uski port za čitanje i ažuriranje zahteva pri odlučivanju nastavnika (ISP, ST-022).
/// Odvojen je od <see cref="IProjectTopicRequestRepository"/> da se postojeći ugovor
/// podnošenja zahteva ne menja.
/// </summary>
public interface IProjectTopicRequestReviewRepository
{
    Task<ProjectTopicRequest?> GetByIdAsync(
        Guid requestId,
        CancellationToken cancellationToken = default);

    Task<ProjectTopicRequestUpdateResult> UpdateAsync(
        ProjectTopicRequest request,
        CancellationToken cancellationToken = default);
}
