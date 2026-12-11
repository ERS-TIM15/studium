using Application.Teams;
using Infrastructure.Teams;
using NUnit.Framework;
using Studium.Domain.Entities;

namespace Tests.Infrastructure;

[TestFixture]
public sealed class InMemoryTeamRepositoryTests
{
    [Test]
    public async Task GetByIdAsync_ReturnsSeededTeam()
    {
        var team = CreateTeam();
        var repository = new InMemoryTeamRepository(new[] { team });

        var result = await repository.GetByIdAsync(team.Id);

        Assert.That(result?.Id, Is.EqualTo(team.Id));
    }

    [Test]
    public async Task GetByIdAsync_ReturnsNullForUnknownTeam()
    {
        var repository = new InMemoryTeamRepository(Array.Empty<StudentTeam>());

        var result = await repository.GetByIdAsync(Guid.NewGuid());

        Assert.That(result, Is.Null);
    }

    [Test]
    public async Task GetByIdAsync_ReturnsSnapshotSoReaderCannotChangeStoredState()
    {
        var team = CreateTeam();
        var repository = new InMemoryTeamRepository(new[] { team });

        var firstRead = await repository.GetByIdAsync(team.Id);
        firstRead!.SetInviteOnly(true);

        var secondRead = await repository.GetByIdAsync(team.Id);

        Assert.Multiple(() =>
        {
            Assert.That(firstRead, Is.Not.SameAs(secondRead));
            Assert.That(firstRead.MemberStudentIds, Is.Not.SameAs(secondRead!.MemberStudentIds));
            Assert.That(secondRead.IsInviteOnly, Is.False);
        });
    }

    [Test]
    public async Task UpdateAsync_KeepsChangedInviteOnlySetting()
    {
        var team = CreateTeam();
        var repository = new InMemoryTeamRepository(new[] { team });
        var updated = CreateTeam(team.Id);
        updated.SetInviteOnly(true);

        var result = await repository.UpdateAsync(updated);
        var stored = await repository.GetByIdAsync(team.Id);

        Assert.Multiple(() =>
        {
            Assert.That(result.Status, Is.EqualTo(TeamUpdateStatus.Updated));
            Assert.That(stored!.IsInviteOnly, Is.True);
        });
    }

    [Test]
    public async Task UpdateAsync_StoresSnapshotSoLaterChangesDoNotLeak()
    {
        var team = CreateTeam();
        var repository = new InMemoryTeamRepository(new[] { team });
        var updated = CreateTeam(team.Id);
        updated.SetInviteOnly(true);

        await repository.UpdateAsync(updated);
        updated.SetInviteOnly(false);

        var stored = await repository.GetByIdAsync(team.Id);

        Assert.That(stored!.IsInviteOnly, Is.True);
    }

    [Test]
    public async Task UpdateAsync_ReturnsConflictWhenTeamChangedAfterRead()
    {
        var team = CreateTeam();
        var repository = new InMemoryTeamRepository(new[] { team });
        var firstRead = await repository.GetByIdAsync(team.Id);
        var staleRead = await repository.GetByIdAsync(team.Id);

        firstRead!.SetInviteOnly(true);
        var firstResult = await repository.UpdateAsync(firstRead);

        staleRead!.SetInviteOnly(false);
        var staleResult = await repository.UpdateAsync(staleRead);

        var stored = await repository.GetByIdAsync(team.Id);

        Assert.Multiple(() =>
        {
            Assert.That(firstResult.Status, Is.EqualTo(TeamUpdateStatus.Updated));
            Assert.That(staleResult.Status, Is.EqualTo(TeamUpdateStatus.Conflict));
            Assert.That(stored!.IsInviteOnly, Is.True);
        });
    }

    [Test]
    public async Task UpdateAsync_ReturnsTeamNotFoundForUnknownTeam()
    {
        var repository = new InMemoryTeamRepository(Array.Empty<StudentTeam>());
        var team = CreateTeam();
        team.SetInviteOnly(true);

        var result = await repository.UpdateAsync(team);

        Assert.That(result.Status, Is.EqualTo(TeamUpdateStatus.TeamNotFound));
    }

    [Test]
    public async Task GetByProjectActivityAsync_ReturnsOnlyTeamsOfThatActivityAsSnapshots()
    {
        var activity = Guid.NewGuid();
        var first = StudentTeam.TryCreate(Guid.NewGuid(), activity, "Tim A", Guid.NewGuid(), 1, 5).Team!;
        var second = StudentTeam.TryCreate(Guid.NewGuid(), activity, "Tim B", Guid.NewGuid(), 1, 5).Team!;
        var otherActivity = CreateTeam();
        var repository = new InMemoryTeamRepository(new[] { first, second, otherActivity });

        var teams = await repository.GetByProjectActivityAsync(activity);
        teams[0].AddMember(Guid.NewGuid());
        var stored = await repository.GetByIdAsync(teams[0].Id);

        Assert.Multiple(() =>
        {
            Assert.That(teams.Select(team => team.Id), Is.EquivalentTo(new[] { first.Id, second.Id }));
            Assert.That(stored!.MemberStudentIds, Has.Count.EqualTo(1));
        });
    }

    [Test]
    public async Task GetByProjectActivityAsync_ReturnsEmptyListForActivityWithoutTeams()
    {
        var repository = new InMemoryTeamRepository(new[] { CreateTeam() });

        var teams = await repository.GetByProjectActivityAsync(Guid.NewGuid());

        Assert.That(teams, Is.Empty);
    }

    private static StudentTeam CreateTeam(Guid? teamId = null) =>
        StudentTeam.TryCreate(Guid.NewGuid(), Guid.NewGuid(), "Tim A", Guid.NewGuid(), 2, 5, teamId).Team!;
}
