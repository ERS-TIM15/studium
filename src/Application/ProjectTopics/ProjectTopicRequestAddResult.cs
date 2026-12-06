namespace Application.ProjectTopics;

public enum ProjectTopicRequestAddStatus
{
    Added,
    DuplicatePendingRequest,
    TeamAlreadyHasApprovedTopic,
    DuplicateId,
    InvalidRequest,
    Canceled
}

/// <summary>
/// Ishod upisa zahteva za izradu projektne teme.
/// </summary>
public sealed record ProjectTopicRequestAddResult(ProjectTopicRequestAddStatus Status)
{
    public bool IsSuccess => Status == ProjectTopicRequestAddStatus.Added;

    public static ProjectTopicRequestAddResult Added() =>
        new(ProjectTopicRequestAddStatus.Added);

    public static ProjectTopicRequestAddResult DuplicatePendingRequest() =>
        new(ProjectTopicRequestAddStatus.DuplicatePendingRequest);

    public static ProjectTopicRequestAddResult TeamAlreadyHasApprovedTopic() =>
        new(ProjectTopicRequestAddStatus.TeamAlreadyHasApprovedTopic);

    public static ProjectTopicRequestAddResult DuplicateId() =>
        new(ProjectTopicRequestAddStatus.DuplicateId);

    public static ProjectTopicRequestAddResult InvalidRequest() =>
        new(ProjectTopicRequestAddStatus.InvalidRequest);

    public static ProjectTopicRequestAddResult Canceled() =>
        new(ProjectTopicRequestAddStatus.Canceled);
}
