namespace Studium.Domain.Entities;

public enum ProjectThemeRequestStatus
{
    Submitted,
    Withdrawn,
    Accepted,
    Rejected
}

/// <summary>
/// Zahtev tima za dodelu ili izradu projektne teme.
/// Samo podnet zahtev može biti povučen.
/// </summary>
public sealed class ProjectThemeRequest
{
    private ProjectThemeRequest()
    {
    }

    public Guid Id { get; private set; }

    public Guid TeamId { get; private set; }

    public Guid ThemeId { get; private set; }

    public Guid RepresentativeStudentId { get; private set; }

    public ProjectThemeRequestStatus Status { get; private set; }

    public int Version { get; private set; }

    public bool IsActive => Status == ProjectThemeRequestStatus.Submitted;

    public ProjectThemeRequest Copy() => new()
    {
        Id = Id,
        TeamId = TeamId,
        ThemeId = ThemeId,
        RepresentativeStudentId = RepresentativeStudentId,
        Status = Status,
        Version = Version
    };

    public bool TryWithdraw()
    {
        if (Status != ProjectThemeRequestStatus.Submitted)
        {
            return false;
        }

        Status = ProjectThemeRequestStatus.Withdrawn;
        return true;
    }

    public void MarkStored(int version) => Version = version;

    public static ProjectThemeRequestCreation TryCreate(
        Guid id,
        Guid teamId,
        Guid themeId,
        Guid representativeStudentId)
    {
        if (id == Guid.Empty)
        {
            return ProjectThemeRequestCreation.Failure("Identifikator zahteva mora biti zadat.");
        }

        if (teamId == Guid.Empty)
        {
            return ProjectThemeRequestCreation.Failure("Identifikator tima mora biti zadat.");
        }

        if (themeId == Guid.Empty)
        {
            return ProjectThemeRequestCreation.Failure("Identifikator projektne teme mora biti zadat.");
        }

        if (representativeStudentId == Guid.Empty)
        {
            return ProjectThemeRequestCreation.Failure("Predstavnik tima mora biti zadat.");
        }

        return ProjectThemeRequestCreation.Success(new ProjectThemeRequest
        {
            Id = id,
            TeamId = teamId,
            ThemeId = themeId,
            RepresentativeStudentId = representativeStudentId,
            Status = ProjectThemeRequestStatus.Submitted,
            Version = 0
        });
    }
}
