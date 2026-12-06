using System.Net;
using System.Net.Http.Json;
using System.Text;
using Application.ProjectTopics;
using Infrastructure.Demo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Tests.Integration;

/// <summary>
/// ST-022 (izbor projektne teme): HTTP sloj rute POST /teams/{teamId}/topic-requests.
/// Pokriva autentifikaciju iz sesije (US-7.5), ovlašćenje predstavnika tima, validaciju tela,
/// proveru pripadnosti temi projektnoj aktivnosti tima i sprečavanje duplog aktivnog zahteva.
/// </summary>
[TestFixture]
public sealed class SubmitProjectTopicRequestEndpointTests
{
    private static readonly string TeamPath = $"/teams/{DemoData.DemoTeamId}/topic-requests";
    private static readonly Guid Representative = DemoData.DemoTeamRepresentativeId;
    private static readonly Guid OtherStudent = Guid.Parse("99999999-9999-9999-9999-999999999999");

    [Test]
    public async Task PostTopicRequest_RepresentativeSubmits_ReturnsCreatedAndStoresPendingRequest()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(factory, Representative);

        var response = await PostTopicRequestAsync(client, DemoData.DemoProjectTopicId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Created));

        var body = await response.Content.ReadFromJsonAsync<TopicRequestResponse>();
        Assert.That(body, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(body!.Id, Is.Not.EqualTo(Guid.Empty));
            Assert.That(body.TeamId, Is.EqualTo(DemoData.DemoTeamId));
            Assert.That(body.ProjectTopicId, Is.EqualTo(DemoData.DemoProjectTopicId));
            Assert.That(body.RequestedByStudentId, Is.EqualTo(Representative));
            Assert.That(body.Status, Is.EqualTo("Na čekanju"));
        });

        var stored = await GetStoredRequestsAsync(factory);
        Assert.That(stored, Has.Count.EqualTo(1));
        Assert.That(stored[0].ProjectTopicId, Is.EqualTo(DemoData.DemoProjectTopicId));
    }

    [Test]
    public async Task PostTopicRequest_WithoutSession_ReturnsUnauthorizedAndDoesNotStore()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await PostTopicRequestAsync(client, DemoData.DemoProjectTopicId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That(await GetStoredRequestsAsync(factory), Is.Empty);
    }

    [Test]
    public async Task PostTopicRequest_WithoutProjectTopicId_ReturnsBadRequest()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(factory, Representative);

        var response = await PostTopicRequestAsync(client, json: "{}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));
        Assert.That(await GetStoredRequestsAsync(factory), Is.Empty);
    }

    [Test]
    public async Task PostTopicRequest_StudentWhoIsNotRepresentative_ReturnsForbidden()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(factory, OtherStudent);

        var response = await PostTopicRequestAsync(client, DemoData.DemoProjectTopicId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That(await GetStoredRequestsAsync(factory), Is.Empty);
    }

    [Test]
    public async Task PostTopicRequest_UnknownTeam_ReturnsNotFound()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(factory, Representative);

        var response = await client.SendAsync(BuildRequest(
            $"/teams/{Guid.NewGuid()}/topic-requests",
            $"{{\"projectTopicId\":\"{DemoData.DemoProjectTopicId}\"}}"));

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task PostTopicRequest_UnknownTopic_ReturnsNotFound()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(factory, Representative);

        var response = await PostTopicRequestAsync(client, Guid.NewGuid());

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
        Assert.That(await GetStoredRequestsAsync(factory), Is.Empty);
    }

    [Test]
    public async Task PostTopicRequest_TopicFromOtherActivity_ReturnsConflict()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(factory, Representative);

        var response = await PostTopicRequestAsync(client, DemoData.DemoOtherActivityTopicId);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That(await GetStoredRequestsAsync(factory), Is.Empty);
    }

    [Test]
    public async Task PostTopicRequest_DuplicatePendingRequest_ReturnsConflict()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(factory, Representative);

        var first = await PostTopicRequestAsync(client, DemoData.DemoProjectTopicId);
        var second = await PostTopicRequestAsync(client, DemoData.DemoProjectTopicId);

        Assert.Multiple(() =>
        {
            Assert.That(first.StatusCode, Is.EqualTo(HttpStatusCode.Created));
            Assert.That(second.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        });
        Assert.That(await GetStoredRequestsAsync(factory), Has.Count.EqualTo(1));
    }

    private static Task<HttpResponseMessage> PostTopicRequestAsync(
        HttpClient client,
        Guid? topicId = null,
        string? json = null) =>
        client.SendAsync(BuildRequest(
            TeamPath,
            json ?? $"{{\"projectTopicId\":\"{topicId}\"}}"));

    private static HttpRequestMessage BuildRequest(string path, string json) =>
        new(HttpMethod.Post, path)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json")
        };

    private static async Task<IReadOnlyList<global::Domain.ProjectTopics.ProjectTopicRequest>> GetStoredRequestsAsync(
        WebApplicationFactory<Program> factory)
    {
        var repository = factory.Services.GetRequiredService<IProjectTopicRequestRepository>();
        return await repository.GetByTeamIdAsync(DemoData.DemoTeamId);
    }

    private sealed record TopicRequestResponse(
        Guid Id,
        Guid TeamId,
        Guid ProjectTopicId,
        Guid RequestedByStudentId,
        string Status,
        DateTimeOffset SubmittedAtUtc);
}
