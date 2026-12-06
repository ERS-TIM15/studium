namespace Api.Contracts;

/// <summary>
/// Telo zahteva predstavnika tima za podnošenje zahteva za izradu projektne teme (ST-022).
/// </summary>
public sealed record SubmitProjectTopicRequest(Guid? ProjectTopicId);
