using Application.TeamActivities;

namespace Application.Teams;

/// <summary>
/// ST-021 (nastavnik uređuje članstvo): nastavno osoblje izvođenja uklanja studenta iz tima.
/// Predstavnik tima se ne može ukloniti. Odbijena operacija ne menja tim.
/// </summary>
public sealed class RemoveTeamMemberHandler
{
    private readonly ITeamRepository _teams;
    private readonly ITeamActivityStaffChecker _staffChecker;

    public RemoveTeamMemberHandler(ITeamRepository teams, ITeamActivityStaffChecker staffChecker)
    {
        _teams = teams;
        _staffChecker = staffChecker;
    }

    public async Task<TeamMembershipResult> HandleAsync(
        RemoveTeamMemberCommand command,
        CancellationToken cancellationToken = default)
    {
        var team = await _teams.GetByIdAsync(command.TeamId, cancellationToken);
        if (team is null)
        {
            return TeamMembershipResult.TeamNotFound();
        }

        if (!await _staffChecker.IsStaffOnOfferingAsync(
                command.RequestingUserId, team.CourseOfferingId, cancellationToken))
        {
            return TeamMembershipResult.Forbidden();
        }

        if (!team.IsMember(command.StudentId))
        {
            return TeamMembershipResult.Rejected("Student nije član ovog tima.");
        }

        if (!team.RemoveMember(command.StudentId))
        {
            return TeamMembershipResult.Rejected("Predstavnik tima ne može biti uklonjen iz tima.");
        }

        var update = await _teams.UpdateAsync(team, cancellationToken);
        return TeamMembershipResult.FromUpdate(update, team.MemberStudentIds);
    }
}
