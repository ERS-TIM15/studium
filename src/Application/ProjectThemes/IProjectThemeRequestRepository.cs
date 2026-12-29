using Studium.Domain.Entities;

namespace Application.ProjectThemes;

public enum ProjectThemeRequestUpdateStatus
{
    Updated,
    RequestNotFound,
    Conflict
}

public sealed record ProjectThemeRequestUpdateResult(
    ProjectThemeRequestUpdateStatus Status)
{
    public bool IsSuccess => Status == ProjectThemeRequestUpdateStatus.Updated;

    public static ProjectThemeRequestUpdateResult Updated() =>
        new(ProjectThemeRequestUpdateStatus.Updated);

    public static ProjectThemeRequestUpdateResult RequestNotFound() =>
        new(ProjectThemeRequestUpdateStatus.RequestNotFound);

    public static ProjectThemeRequestUpdateResult Conflict() =>
        new(ProjectThemeRequestUpdateStatus.Conflict);
}

public interface IProjectThemeRequestRepository
{
    Task<ProjectThemeRequest?> GetByIdAsync(
        Guid requestId,
        CancellationToken cancellationToken = default);

    Task<ProjectThemeRequestUpdateResult> UpdateAsync(
        ProjectThemeRequest request,
        CancellationToken cancellationToken = default);
}
