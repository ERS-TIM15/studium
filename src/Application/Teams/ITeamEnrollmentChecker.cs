namespace Application.Teams;

/// <summary>
/// PRIVREMENI port: provera da li je student aktivno upisan na izvođenje predmeta, iz ugla
/// timova (ST-021: "Student mora biti član izvođenja"). Upis studenata pripada ST-006;
/// pri integraciji ovaj port treba povezati adapterom nad njihovim servisom, bez izmene
/// slučajeva upotrebe timova.
/// </summary>
public interface ITeamEnrollmentChecker
{
    /// <returns>
    /// <c>true</c> samo ako student ima aktivno članstvo na tom izvođenju.
    /// </returns>
    Task<bool> IsEnrolledInOfferingAsync(
        Guid studentId,
        Guid offeringId,
        CancellationToken cancellationToken = default);
}
