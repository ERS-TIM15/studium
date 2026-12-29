namespace Application.ProjectThemes;

/// <summary>
/// Identitet predstavljaoca dolazi isključivo iz prijave korisnika.
/// </summary>
public sealed record WithdrawProjectThemeRequestCommand(
    Guid RequestId,
    Guid RequestingStudentId);
