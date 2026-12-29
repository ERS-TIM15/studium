using System.Net;
using Application.ProjectThemes;
using Infrastructure.Demo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;
using Studium.Domain.Entities;
using Tests.Integration;

namespace Tests.Integration;

[TestFixture]
public sealed class WithdrawProjectThemeRequestEndpointTests
{
    private static readonly string RequestPath =
        $"/project-theme-requests/{DemoData.DemoProjectThemeRequestId}";

    [Test]
    public async Task DeleteRequest_RepresentativeReturnsOkAndWithdrawsRequest()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(
            factory,
            DemoData.DemoTeamRepresentativeId);

        var response = await client.DeleteAsync(RequestPath);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.OK));

        var stored = await GetStoredRequestAsync(factory);
        Assert.Multiple(() =>
        {
            Assert.That(stored.Status,
                Is.EqualTo(ProjectThemeRequestStatus.Withdrawn));
            Assert.That(stored.IsActive, Is.False);
        });
    }

    [Test]
    public async Task DeleteRequest_NonRepresentativeReturnsForbidden()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(
            factory,
            Guid.Parse("99999999-9999-9999-9999-999999999999"));

        var response = await client.DeleteAsync(RequestPath);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Forbidden));
        Assert.That((await GetStoredRequestAsync(factory)).Status,
            Is.EqualTo(ProjectThemeRequestStatus.Submitted));
    }

    [Test]
    public async Task DeleteRequest_WithoutSessionReturnsUnauthorized()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = factory.CreateClient();

        var response = await client.DeleteAsync(RequestPath);

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.Unauthorized));
    }

    [Test]
    public async Task DeleteRequest_UnknownRequestReturnsNotFound()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(
            factory,
            DemoData.DemoTeamRepresentativeId);

        var response = await client.DeleteAsync(
            $"/project-theme-requests/{Guid.NewGuid()}");

        Assert.That(response.StatusCode, Is.EqualTo(HttpStatusCode.NotFound));
    }

    [Test]
    public async Task DeleteRequest_SecondTimeReturnsConflictAndKeepsWithdrawn()
    {
        using var factory = new WebApplicationFactory<Program>();
        using var client = SessionClients.CreateFor(
            factory,
            DemoData.DemoTeamRepresentativeId);

        Assert.That(
            (await client.DeleteAsync(RequestPath)).StatusCode,
            Is.EqualTo(HttpStatusCode.OK));

        var secondResponse = await client.DeleteAsync(RequestPath);
        var storedRequest = await GetStoredRequestAsync(factory);

        Assert.Multiple(() =>
        {
            Assert.That(secondResponse.StatusCode,
                Is.EqualTo(HttpStatusCode.Conflict));
            Assert.That(storedRequest.Status,
                Is.EqualTo(ProjectThemeRequestStatus.Withdrawn));
        });
    }

    private static async Task<ProjectThemeRequest> GetStoredRequestAsync(
        WebApplicationFactory<Program> factory)
    {
        var repository =
            factory.Services.GetRequiredService<IProjectThemeRequestRepository>();
        return (await repository.GetByIdAsync(DemoData.DemoProjectThemeRequestId))!;
    }
}
