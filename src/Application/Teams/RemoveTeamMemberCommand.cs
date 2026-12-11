namespace Application.Teams;

/// <summary>
/// Zahtev nastavnika da ukloni studenta iz tima.
/// <paramref name="RequestingUserId"/> mora poticati iz prijave korisnika, a ne iz slobodnog unosa.
/// </summary>
public sealed record RemoveTeamMemberCommand(
    Guid TeamId,
    Guid RequestingUserId,
    Guid StudentId);
