using Application.ProjectTopics;

namespace Infrastructure.ProjectTopics;

/// <summary>
/// Privremeni memorijski adapter za proveru nastavnog osoblja izvođenja iz ugla
/// projektnih tema (ST-022), dok se ne integriše ST-005.
/// </summary>
public sealed class InMemoryProjectTopicStaffChecker : IProjectTopicStaffChecker
{
    private readonly HashSet<(Guid UserId, Guid OfferingId)> _assignments;

    public InMemoryProjectTopicStaffChecker(
        IEnumerable<(Guid UserId, Guid OfferingId)>? assignments = null)
    {
        _assignments = new HashSet<(Guid, Guid)>(assignments ?? []);
    }

    public Task<bool> IsStaffOnOfferingAsync(
        Guid userId,
        Guid offeringId,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromResult(false);
        }

        return Task.FromResult(_assignments.Contains((userId, offeringId)));
    }
}
