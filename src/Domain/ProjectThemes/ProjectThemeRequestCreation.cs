namespace Studium.Domain.Entities;

public sealed record ProjectThemeRequestCreation(
    ProjectThemeRequest? Request,
    string? Error)
{
    public bool IsSuccess => Request is not null;

    public static ProjectThemeRequestCreation Success(ProjectThemeRequest request) =>
        new(request, null);

    public static ProjectThemeRequestCreation Failure(string error) =>
        new(null, error);
}
