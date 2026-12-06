namespace Application.ProjectTopics;

public enum ProjectTopicRequestDecision
{
    Approve,
    Reject
}

/// <summary>
/// Komanda nastavnika za prihvatanje ili odbijanje zahteva tima za projektnu temu.
/// <paramref name="RequestingTeacherId"/> mora poticati iz prijavljene sesije korisnika.
/// </summary>
public sealed record ReviewProjectTopicRequestCommand(
    Guid RequestId,
    Guid RequestingTeacherId,
    ProjectTopicRequestDecision Decision,
    string? RejectionReason = null);
