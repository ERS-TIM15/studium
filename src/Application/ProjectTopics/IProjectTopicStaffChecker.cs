namespace Application.ProjectTopics;

/// <summary>
/// Port za proveru da li korisnik pripada nastavnom osoblju konkretnog izvođenja
/// iz ugla projektnih tema (ST-022). Prati potpis <c>ITeachingStaffQueries.IsStaffOnOfferingAsync</c> (ST-005).
/// </summary>
public interface IProjectTopicStaffChecker
{
    Task<bool> IsStaffOnOfferingAsync(
        Guid userId,
        Guid offeringId,
        CancellationToken cancellationToken = default);
}
