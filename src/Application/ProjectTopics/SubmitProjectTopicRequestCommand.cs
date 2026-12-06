namespace Application.ProjectTopics;

/// <summary>
/// Zahtev predstavnika tima za izradu izabrane projektne teme (ST-022).
/// <paramref name="RequestingStudentId"/> mora poticati iz prijave korisnika, a ne iz slobodnog unosa.
/// </summary>
public sealed record SubmitProjectTopicRequestCommand(
    Guid TeamId,
    Guid ProjectTopicId,
    Guid RequestingStudentId);
