using Domain.ProjectTopics;

namespace Application.ProjectTopics;

/// <summary>
/// Port za čitanje i čuvanje zahteva timova za izradu projektnih tema (ST-022).
/// Adapter vraća i čuva snimke (kopije) i obezbeđuje atomičnost provere i upisa.
/// </summary>
public interface IProjectTopicRequestRepository
{
    Task<IReadOnlyList<ProjectTopicRequest>> GetByTeamIdAsync(
        Guid teamId,
        CancellationToken cancellationToken = default);

    Task<ProjectTopicRequestAddResult> AddAsync(
        ProjectTopicRequest? request,
        CancellationToken cancellationToken = default);
}
