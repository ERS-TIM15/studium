namespace Application.Teams;

/// <summary>
/// Zahtev nastavnika da doda studenta u tim.
/// <paramref name="RequestingUserId"/> mora poticati iz prijave korisnika, a ne iz slobodnog unosa.
/// </summary>
public sealed record AddTeamMemberCommand(
    Guid TeamId,
    Guid RequestingUserId,
    Guid StudentId);
