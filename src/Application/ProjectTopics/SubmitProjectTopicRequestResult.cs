namespace Application.ProjectTopics;

public enum SubmitProjectTopicRequestStatus
{
    Submitted,
    TeamNotFound,
    TopicNotFound,
    Forbidden,
    TopicActivityMismatch,
    DuplicatePendingRequest,
    TeamAlreadyHasApprovedTopic,
    InvalidRequest,
    Canceled
}

public sealed record SubmitProjectTopicRequestResult(
    SubmitProjectTopicRequestStatus Status,
    ProjectTopicRequestItem? Request = null,
    string? Error = null)
{
    public bool IsSuccess => Status == SubmitProjectTopicRequestStatus.Submitted;

    public static SubmitProjectTopicRequestResult Submitted(ProjectTopicRequestItem request) =>
        new(SubmitProjectTopicRequestStatus.Submitted, request);

    public static SubmitProjectTopicRequestResult TeamNotFound() =>
        new(SubmitProjectTopicRequestStatus.TeamNotFound, Error: "Tim nije pronađen.");

    public static SubmitProjectTopicRequestResult TopicNotFound() =>
        new(SubmitProjectTopicRequestStatus.TopicNotFound, Error: "Projektna tema nije pronađena.");

    public static SubmitProjectTopicRequestResult Forbidden() =>
        new(SubmitProjectTopicRequestStatus.Forbidden,
            Error: "Samo predstavnik tima može da podnese zahtev za projektnu temu.");

    public static SubmitProjectTopicRequestResult TopicActivityMismatch() =>
        new(SubmitProjectTopicRequestStatus.TopicActivityMismatch,
            Error: "Projektna tema ne pripada projektnoj aktivnosti izabranog tima.");

    public static SubmitProjectTopicRequestResult DuplicatePendingRequest() =>
        new(SubmitProjectTopicRequestStatus.DuplicatePendingRequest,
            Error: "Zahtev za ovu projektnu temu je već podnet i nalazi se na čekanju.");

    public static SubmitProjectTopicRequestResult TeamAlreadyHasApprovedTopic() =>
        new(SubmitProjectTopicRequestStatus.TeamAlreadyHasApprovedTopic,
            Error: "Tim već ima odobrenu projektnu temu.");

    public static SubmitProjectTopicRequestResult InvalidRequest(string error) =>
        new(SubmitProjectTopicRequestStatus.InvalidRequest, Error: error);

    public static SubmitProjectTopicRequestResult Canceled() =>
        new(SubmitProjectTopicRequestStatus.Canceled, Error: "Zahtev je otkazan.");
}
