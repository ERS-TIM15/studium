namespace Domain.ProjectTopics;

/// <summary>
/// Rezultat kreiranja zahteva za izradu projektne teme. Domen ne baca izuzetke za
/// neispravne podatke, već vraća grešku koju sloj iznad prevodi u odgovor klijentu.
/// </summary>
public sealed record ProjectTopicRequestCreation(ProjectTopicRequest? Request, string? Error)
{
    public bool IsSuccess => Request is not null;

    public static ProjectTopicRequestCreation Success(ProjectTopicRequest request) =>
        new(request, null);

    public static ProjectTopicRequestCreation Failure(string error) =>
        new(null, error);
}
