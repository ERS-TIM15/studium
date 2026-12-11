namespace Application.Teams;

public enum TeamMembershipStatus
{
    Updated,
    TeamNotFound,
    Forbidden,
    Rejected,
    Conflict
}

/// <summary>
/// Ishod izmene članstva tima od strane nastavnika. <see cref="TeamMembershipStatus.Rejected"/>
/// znači da je prekršeno poslovno pravilo; razlog je u <see cref="Error"/>, a tim je nepromenjen.
/// </summary>
public sealed record TeamMembershipResult(
    TeamMembershipStatus Status,
    IReadOnlyCollection<Guid> MemberStudentIds,
    string? Error = null)
{
    public bool IsSuccess => Status == TeamMembershipStatus.Updated;

    public static TeamMembershipResult Updated(IReadOnlyCollection<Guid> memberStudentIds) =>
        new(TeamMembershipStatus.Updated, memberStudentIds.ToArray());

    public static TeamMembershipResult TeamNotFound() =>
        new(TeamMembershipStatus.TeamNotFound, Array.Empty<Guid>(), "Tim nije pronađen.");

    public static TeamMembershipResult Forbidden() =>
        new(TeamMembershipStatus.Forbidden, Array.Empty<Guid>(),
            "Samo nastavno osoblje izvođenja može da uređuje članstvo tima.");

    public static TeamMembershipResult Rejected(string error) =>
        new(TeamMembershipStatus.Rejected, Array.Empty<Guid>(), error);

    public static TeamMembershipResult Conflict() =>
        new(TeamMembershipStatus.Conflict, Array.Empty<Guid>(),
            "Tim je u međuvremenu izmenjen. Pokušajte ponovo.");

    internal static TeamMembershipResult FromUpdate(TeamUpdateResult update, IReadOnlyCollection<Guid> members) =>
        update.Status switch
        {
            TeamUpdateStatus.Updated => Updated(members),
            TeamUpdateStatus.TeamNotFound => TeamNotFound(),
            _ => Conflict()
        };
}
