using Domain.ProjectTopics;

namespace Application.ProjectTopics;

public enum ReviewProjectTopicRequestStatus
{
    Updated,
    RequestNotFound,
    TeamNotFound,
    Forbidden,
    InvalidState,
    InvalidRequest,
    TeamAlreadyHasApprovedTopic,
    Conflict,
    Canceled
}

public sealed record ReviewedProjectTopicRequestItem(
    Guid Id,
    Guid TeamId,
    Guid ProjectTopicId,
    string Status,
    Guid? ReviewedByTeacherId,
    DateTimeOffset? ReviewedAtUtc,
    string? RejectionReason)
{
    public static ReviewedProjectTopicRequestItem From(ProjectTopicRequest request) =>
        new(
            request.Id,
            request.TeamId,
            request.ProjectTopicId,
            ProjectTopicRequestItem.FormatStatus(request.Status),
            request.ReviewedByTeacherId,
            request.ReviewedAtUtc,
            request.RejectionReason);
}

public sealed record ReviewProjectTopicRequestResult(
    ReviewProjectTopicRequestStatus Status,
    ReviewedProjectTopicRequestItem? Request = null,
    string? Error = null)
{
    public bool IsSuccess => Status == ReviewProjectTopicRequestStatus.Updated;

    public static ReviewProjectTopicRequestResult Updated(ReviewedProjectTopicRequestItem request) =>
        new(ReviewProjectTopicRequestStatus.Updated, request);

    public static ReviewProjectTopicRequestResult RequestNotFound() =>
        new(ReviewProjectTopicRequestStatus.RequestNotFound,
            Error: "Zahtev tima za projektnu temu nije pronađen.");

    public static ReviewProjectTopicRequestResult TeamNotFound() =>
        new(ReviewProjectTopicRequestStatus.TeamNotFound,
            Error: "Tim nije pronađen.");

    public static ReviewProjectTopicRequestResult Forbidden() =>
        new(ReviewProjectTopicRequestStatus.Forbidden,
            Error: "Samo nastavno osoblje izvođenja može da prihvati ili odbije zahtev tima.");

    public static ReviewProjectTopicRequestResult InvalidState(string error) =>
        new(ReviewProjectTopicRequestStatus.InvalidState, Error: error);

    public static ReviewProjectTopicRequestResult InvalidRequest(string error) =>
        new(ReviewProjectTopicRequestStatus.InvalidRequest, Error: error);

    public static ReviewProjectTopicRequestResult TeamAlreadyHasApprovedTopic() =>
        new(ReviewProjectTopicRequestStatus.TeamAlreadyHasApprovedTopic,
            Error: "Tim već ima odobrenu projektnu temu.");

    public static ReviewProjectTopicRequestResult Conflict() =>
        new(ReviewProjectTopicRequestStatus.Conflict,
            Error: "Zahtev tima je u međuvremenu izmenjen. Pokušajte ponovo.");

    public static ReviewProjectTopicRequestResult Canceled() =>
        new(ReviewProjectTopicRequestStatus.Canceled, Error: "Zahtev je otkazan.");
}
