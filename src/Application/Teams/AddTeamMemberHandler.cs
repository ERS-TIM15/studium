using Application.TeamActivities;

namespace Application.Teams;

/// <summary>
/// ST-021 (nastavnik uređuje članstvo): nastavno osoblje izvođenja dodaje studenta u tim.
/// Odbijena operacija ne menja tim, a izmena koju je neko drugi napravio u međuvremenu
/// se prijavljuje kao konflikt.
/// </summary>
public sealed class AddTeamMemberHandler
{
    private readonly ITeamRepository _teams;
    private readonly ITeamActivityStaffChecker _staffChecker;
    private readonly ITeamEnrollmentChecker _enrollmentChecker;

    public AddTeamMemberHandler(
        ITeamRepository teams,
        ITeamActivityStaffChecker staffChecker,
        ITeamEnrollmentChecker enrollmentChecker)
    {
        _teams = teams;
        _staffChecker = staffChecker;
        _enrollmentChecker = enrollmentChecker;
    }

    public async Task<TeamMembershipResult> HandleAsync(
        AddTeamMemberCommand command,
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

        if (!await _enrollmentChecker.IsEnrolledInOfferingAsync(
                command.StudentId, team.CourseOfferingId, cancellationToken))
        {
            return TeamMembershipResult.Rejected("Student nije upisan na izvođenje predmeta kome tim pripada.");
        }

        if (team.IsMember(command.StudentId))
        {
            return TeamMembershipResult.Rejected("Student je već član ovog tima.");
        }

        var activityTeams = await _teams.GetByProjectActivityAsync(team.ProjectActivityId, cancellationToken);
        if (activityTeams.Any(other => other.Id != team.Id && other.IsMember(command.StudentId)))
        {
            return TeamMembershipResult.Rejected("Student je već član drugog tima u istoj projektnoj aktivnosti.");
        }

        if (!team.AddMember(command.StudentId))
        {
            return TeamMembershipResult.Rejected("Tim je popunjen do najveće dozvoljene veličine.");
        }

        var update = await _teams.UpdateAsync(team, cancellationToken);
        return TeamMembershipResult.FromUpdate(update, team.MemberStudentIds);
    }
}
