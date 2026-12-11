using Application.Teams;

namespace Infrastructure.Teams;

/// <summary>
/// PRIVREMENI memorijski adapter za proveru upisa studenta na izvođenje iz ugla timova
/// (ST-021), dok se ne integriše ST-006. Bez zadatih upisa odbija sve studente
/// (podrazumevano zabranjeno). Zameniti adapterom nad servisom ST-006.
/// </summary>
public sealed class InMemoryTeamEnrollmentChecker : ITeamEnrollmentChecker
{
    private readonly HashSet<(Guid StudentId, Guid OfferingId)> _enrollments;

    public InMemoryTeamEnrollmentChecker(
        IEnumerable<(Guid StudentId, Guid OfferingId)>? enrollments = null)
    {
        _enrollments = new HashSet<(Guid, Guid)>(enrollments ?? []);
    }

    public Task<bool> IsEnrolledInOfferingAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(_enrollments.Contains((studentId, offeringId)));
    }
}
