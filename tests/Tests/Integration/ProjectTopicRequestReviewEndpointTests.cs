using System.Net;
using System.Net.Http.Json;
using Application.ProjectTopics;
using Domain.ProjectTopics;
using Infrastructure.Demo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Tests.Integration;

/// <summary>
/// ST-022: HTTP sloj za prihvatanje i odbijanje zahteva timova na projektnu temu
/// nad zahtevima podnetim kroz POST /teams/{teamId}/topic-requests.
/// </summary>
[TestFixture]
public sealed class ProjectTopicRequestReviewEndpointTests
{
    private static string SubmitPath(Guid teamId) => $"/teams/{teamId}/topic-requests";
    private static string ApprovePath(Guid requestId) => $"/topic-requests/{requestId}/approve";
    private static string RejectPath(Guid requestId) => $"/topic-requests/{requestId}/reject";

    [Test]
    public async Task PostApprove_TeacherApprovesSubmittedRequest_ReturnsOkAndPersistsApproved()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var repClient = SessionClients.CreateFor(factory, DemoData.DemoTeamRepresentativeId);
        using var teacherClient = SessionClients.CreateForTeacher(factory);

        var requestId = await SubmitRequestAsync(repClient, DemoData.DemoTeamId, DemoData.DemoProjectTopicId);

        var response = await teacherClient.PostAsync(ApprovePath(requestId), content: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var body = await response.Content.ReadFromJsonAsync<ReviewedRequestResponse>();
        var stored = await GetStoredRequestAsync(factory, requestId);

        Assert.Multiple(() =>
        {
            Assert.That(body!.Id, Is.EqualTo(requestId));
            Assert.That(body.Status, Is.EqualTo("Odobren"));
            Assert.That(body.ReviewedByTeacherId, Is.EqualTo(DemoData.DemoTeacherId));
            Assert.That(stored.Status, Is.EqualTo(ProjectTopicRequestStatus.Approved));
            Assert.That(stored.ReviewedByTeacherId, Is.EqualTo(DemoData.DemoTeacherId));
        });
    }

    [Test]
    public async Task PostReject_TeacherRejectsWithReason_ReturnsOkAndPersistsRejected()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var repClient = SessionClients.CreateFor(factory, DemoData.DemoTeamRepresentativeId);
        using var teacherClient = SessionClients.CreateForTeacher(factory);

        var requestId = await SubmitRequestAsync(repClient, DemoData.DemoTeamId, DemoData.DemoProjectTopicId);

        var response = await teacherClient.PostAsJsonAsync(
            RejectPath(requestId),
            new { reason = "Tema je već dodeljena" });

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var body = await response.Content.ReadFromJsonAsync<ReviewedRequestResponse>();
        var stored = await GetStoredRequestAsync(factory, requestId);

        Assert.Multiple(() =>
        {
            Assert.That(body!.Status, Is.EqualTo("Odbijen"));
            Assert.That(body.RejectionReason, Is.EqualTo("Tema je već dodeljena"));
            Assert.That(stored.Status, Is.EqualTo(ProjectTopicRequestStatus.Rejected));
            Assert.That(stored.RejectionReason, Is.EqualTo("Tema je već dodeljena"));
        });
    }

    [Test]
    public async Task PostReject_WithoutBody_ReturnsOkWithNullReason()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var repClient = SessionClients.CreateFor(factory, DemoData.DemoTeamRepresentativeId);
        using var teacherClient = SessionClients.CreateForTeacher(factory);

        var requestId = await SubmitRequestAsync(repClient, DemoData.DemoTeamId, DemoData.DemoProjectTopicId);

        var response = await teacherClient.PostAsync(RejectPath(requestId), content: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));
        var stored = await GetStoredRequestAsync(factory, requestId);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Status, Is.EqualTo(ProjectTopicRequestStatus.Rejected));
            Assert.That(stored.RejectionReason, Is.Null);
        });
    }

    [Test]
    public async Task PostApprove_WithoutSession_ReturnsUnauthorized()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var repClient = SessionClients.CreateFor(factory, DemoData.DemoTeamRepresentativeId);
        using var anonymousClient = factory.CreateClient();

        var requestId = await SubmitRequestAsync(repClient, DemoData.DemoTeamId, DemoData.DemoProjectTopicId);

        var response = await anonymousClient.PostAsync(ApprovePath(requestId), content: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
        Assert.That((await GetStoredRequestAsync(factory, requestId)).Status, Is.EqualTo(ProjectTopicRequestStatus.Pending));
    }

    [Test]
    public async Task PostApprove_ByStudentOrUnassignedStaff_ReturnsForbidden()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var repClient = SessionClients.CreateFor(factory, DemoData.DemoTeamRepresentativeId);
        using var studentClient = SessionClients.CreateForStudent(factory);
        using var assistantClient = SessionClients.CreateForAssistant(factory);

        var requestId = await SubmitRequestAsync(repClient, DemoData.DemoTeamId, DemoData.DemoProjectTopicId);

        var studentResponse = await studentClient.PostAsync(ApprovePath(requestId), content: null);
        var assistantResponse = await assistantClient.PostAsync(ApprovePath(requestId), content: null);

        Assert.Multiple(() =>
        {
            Assert.That(studentResponse.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
            Assert.That(assistantResponse.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        });
        Assert.That((await GetStoredRequestAsync(factory, requestId)).Status, Is.EqualTo(ProjectTopicRequestStatus.Pending));
    }

    [Test]
    public async Task PostApprove_UnknownRequest_ReturnsNotFound()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var teacherClient = SessionClients.CreateForTeacher(factory);

        var response = await teacherClient.PostAsync(ApprovePath(Guid.NewGuid()), content: null);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task PostReject_AlreadyApprovedRequest_ReturnsConflict()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var repClient = SessionClients.CreateFor(factory, DemoData.DemoTeamRepresentativeId);
        using var teacherClient = SessionClients.CreateForTeacher(factory);

        var requestId = await SubmitRequestAsync(repClient, DemoData.DemoTeamId, DemoData.DemoProjectTopicId);

        await teacherClient.PostAsync(ApprovePath(requestId), content: null);
        var secondResponse = await teacherClient.PostAsJsonAsync(
            RejectPath(requestId),
            new { reason = "Naknadno odbijanje" });

        Assert.That(secondResponse.StatusCode, Is.EqualTo(HttpStatusCode.Conflict));
        Assert.That((await GetStoredRequestAsync(factory, requestId)).Status, Is.EqualTo(ProjectTopicRequestStatus.Approved));
    }

    private static async Task<Guid> SubmitRequestAsync(HttpClient client, Guid teamId, Guid topicId)
    {
        var submitResponse = await client.PostAsJsonAsync(
            SubmitPath(teamId),
            new { projectTopicId = topicId });
        Assert.That(submitResponse.StatusCode, Is.EqualTo(HttpStatusCode.Created));
        var created = await submitResponse.Content.ReadFromJsonAsync<SubmittedResponse>();
        return created!.Id;
    }

    private static async Task<ProjectTopicRequest> GetStoredRequestAsync(
        WebApplicationFactory<Program> factory,
        Guid requestId)
    {
        var repository = factory.Services.GetRequiredService<IProjectTopicRequestReviewRepository>();
        return (await repository.GetByIdAsync(requestId))!;
    }

    private sealed record SubmittedResponse(Guid Id);

    private sealed record ReviewedRequestResponse(
        Guid Id,
        Guid TeamId,
        Guid ProjectTopicId,
        string Status,
        Guid? ReviewedByTeacherId,
        DateTimeOffset? ReviewedAtUtc,
        string? RejectionReason);
}
