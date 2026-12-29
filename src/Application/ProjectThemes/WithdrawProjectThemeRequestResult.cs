namespace Application.ProjectThemes;

public enum WithdrawProjectThemeRequestStatus
{
    Withdrawn,
    RequestNotFound,
    Forbidden,
    InvalidState,
    Conflict
}

public sealed record WithdrawProjectThemeRequestResult(
    WithdrawProjectThemeRequestStatus Status,
    Guid? RequestId = null,
    Guid? TeamId = null,
    Guid? ThemeId = null,
    string? Error = null)
{
    public bool IsSuccess => Status == WithdrawProjectThemeRequestStatus.Withdrawn;

    public static WithdrawProjectThemeRequestResult Success(
        Guid requestId,
        Guid teamId,
        Guid themeId) =>
        new(WithdrawProjectThemeRequestStatus.Withdrawn, requestId, teamId, themeId);

    public static WithdrawProjectThemeRequestResult RequestNotFound() =>
        new(WithdrawProjectThemeRequestStatus.RequestNotFound,
            Error: "Zahtev za projektnu temu nije pronađen.");

    public static WithdrawProjectThemeRequestResult Forbidden() =>
        new(WithdrawProjectThemeRequestStatus.Forbidden,
            Error: "Samo predstavnik tima može da povuče zahtev.");

    public static WithdrawProjectThemeRequestResult InvalidState() =>
        new(WithdrawProjectThemeRequestStatus.InvalidState,
            Error: "Zahtev se može povući samo dok je u stanju Podnet.");

    public static WithdrawProjectThemeRequestResult Conflict() =>
        new(WithdrawProjectThemeRequestStatus.Conflict,
            Error: "Zahtev je u međuvremenu izmenjen. Pokušajte ponovo.");
}
