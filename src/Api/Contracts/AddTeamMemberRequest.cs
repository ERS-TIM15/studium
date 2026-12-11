namespace Api.Contracts;

/// <summary>
/// Telo zahteva za dodavanje studenta u tim. Vrednost je obavezna, da izostavljeno polje
/// ne bi dodalo prazan identifikator.
/// </summary>
public sealed record AddTeamMemberRequest(Guid? StudentId);
