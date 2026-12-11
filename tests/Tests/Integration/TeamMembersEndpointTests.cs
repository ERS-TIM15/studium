using System.Net;
using System.Net.Http.Json;
using System.Text;
using Application.Teams;
using Infrastructure.Demo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Studium.Domain.Entities;

namespace Tests.Integration;

/// <summary>
/// ST-021 (nastavnik uređuje članstvo): HTTP sloj ruta POST /teams/{teamId}/members i
/// DELETE /teams/{teamId}/members/{studentId}. Pokriva identitet iz sesije, DI registraciju,
/// mapiranja 200/400/401/403/404/409 i da odbijeni zahtevi ne menjaju demo tim.
/// </summary>
[TestFixture]
public sealed class TeamMembersEndpointTests
{
    private static readonly string MembersPath = $"/teams/{DemoData.DemoTeamId}/members";
    private static readonly Guid Candidate = DemoData.DemoTeamCandidateStudentIds[0];

    [Test]
    public async Task PostMember_TeacherAddsEnrolledStudent_ReturnsOkAndStoresMember()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateForTeacher(factory);

        var response = await PostMemberAsync(client, $"{{\"studentId\":\"{Candidate}\"}}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var body = await response.Content.ReadFromJsonAsync<MembersResponse>();
        Assert.That(body!.MemberStudentIds, Does.Contain(Candidate));
        Assert.That((await GetStoredTeamAsync(factory)).IsMember(Candidate), Is.True);
    }

    [Test]
    public async Task DeleteMember_TeacherRemovesAddedStudent_ReturnsOkAndStoresChange()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateForTeacher(factory);
        await PostMemberAsync(client, $"{{\"studentId\":\"{Candidate}\"}}");

        var response = await client.DeleteAsync($"{MembersPath}/{Candidate}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        Assert.That((await GetStoredTeamAsync(factory)).IsMember(Candidate), Is.False);
    }

    [Test]
    public async Task DeleteMember_Representative_ReturnsConflictAndKeepsRepresentative()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateForTeacher(factory);

        var response = await client.DeleteAsync($"{MembersPath}/{DemoData.DemoTeamRepresentativeId}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await GetStoredTeamAsync(factory)).IsMember(DemoData.DemoTeamRepresentativeId), Is.True);
    }

    [Test]
    public async Task PostMember_WithoutSession_ReturnsUnauthorizedAndLeavesTeamUnchanged()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await PostMemberAsync(client, $"{{\"studentId\":\"{Candidate}\"}}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await GetStoredTeamAsync(factory)).IsMember(Candidate), Is.False);
    }

    [Test]
    public async Task PostMember_Student_ReturnsForbiddenAndLeavesTeamUnchanged()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(factory, DemoData.DemoTeamRepresentativeId);

        var response = await PostMemberAsync(client, $"{{\"studentId\":\"{Candidate}\"}}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That((await GetStoredTeamAsync(factory)).IsMember(Candidate), Is.False);
    }

    [Test]
    public async Task PostMember_WithoutStudentId_ReturnsBadRequest()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateForTeacher(factory);

        var response = await PostMemberAsync(client, "{}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
    }

    [Test]
    public async Task PostMember_UnknownTeam_ReturnsNotFound()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateForTeacher(factory);

        var response = await client.PostAsync(
            $"/teams/{Guid.NewGuid()}/members",
            new StringContent($"{{\"studentId\":\"{Candidate}\"}}", Encoding.UTF8, "application/json"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    private static Task<HttpResponseMessage> PostMemberAsync(HttpClient client, string json) =>
        client.PostAsync(MembersPath, new StringContent(json, Encoding.UTF8, "application/json"));

    private static async Task<StudentTeam> GetStoredTeamAsync(WebApplicationFactory<Program> factory)
    {
        var repository = factory.Services.GetRequiredService<ITeamRepository>();
        return (await repository.GetByIdAsync(DemoData.DemoTeamId))!;
    }

    private sealed record MembersResponse(Guid TeamId, Guid[] MemberStudentIds);
}
