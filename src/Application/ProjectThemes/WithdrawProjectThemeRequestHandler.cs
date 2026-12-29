using Application.Teams;

namespace Application.ProjectThemes;

/// <summary>
/// ST-022: povlačenje podnetog zahteva za projektnu temu.
/// Proverava predstavnika nad timom zahteva i ne menja stanje u očekivanim odbijenim
/// ili nedozvoljenim stanjima.
/// </summary>
public sealed class WithdrawProjectThemeRequestHandler
{
    private readonly IProjectThemeRequestRepository _requestRepository;
    private readonly ITeamRepository _teamRepository;

    public WithdrawProjectThemeRequestHandler(
        IProjectThemeRequestRepository requestRepository,
        ITeamRepository teamRepository)
    {
        _requestRepository = requestRepository;
        _teamRepository = teamRepository;
    }

    public async Task<WithdrawProjectThemeRequestResult> HandleAsync(
        WithdrawProjectThemeRequestCommand command,
        CancellationToken cancellationToken = default)
    {
        var request = await _requestRepository.GetByIdAsync(
            command.RequestId,
            cancellationToken);

        if (request is null)
        {
            return WithdrawProjectThemeRequestResult.RequestNotFound();
        }

        var team = await _teamRepository.GetByIdAsync(
            request.TeamId,
            cancellationToken);

        if (team is null ||
            !team.IsRepresentative(command.RequestingStudentId))
        {
            return WithdrawProjectThemeRequestResult.Forbidden();
        }

        if (!request.TryWithdraw())
        {
            return WithdrawProjectThemeRequestResult.InvalidState();
        }

        var update = await _requestRepository.UpdateAsync(request, cancellationToken);

        return update.Status switch
        {
            ProjectThemeRequestUpdateStatus.Updated =>
                WithdrawProjectThemeRequestResult.Success(
                    request.Id,
                    request.TeamId,
                    request.ThemeId),
            ProjectThemeRequestUpdateStatus.RequestNotFound =>
                WithdrawProjectThemeRequestResult.RequestNotFound(),
            _ => WithdrawProjectThemeRequestResult.Conflict()
        };
    }
}
