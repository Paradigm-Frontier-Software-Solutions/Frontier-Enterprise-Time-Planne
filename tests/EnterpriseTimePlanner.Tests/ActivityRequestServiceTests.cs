using EnterpriseTimePlanner.Core;
using Xunit;

namespace EnterpriseTimePlanner.Tests;

public sealed class ActivityRequestServiceTests
{
    [Fact]
    public async Task CreateAndSubmit_RejectsOverlappingActiveBlock()
    {
        var repository = BuildRepository();
        repository.Requests.Add(new ActivityRequest
        {
            Id = 40,
            Title = "Existing",
            RequesterId = 1,
            CategoryId = 10,
            Status = RequestStatus.Approved,
            TimeBlocks =
            [
                new TimeBlock
                {
                    StartUtc = new DateTime(2026, 6, 15, 9, 0, 0, DateTimeKind.Local).ToUniversalTime(),
                    EndUtc = new DateTime(2026, 6, 15, 11, 0, 0, DateTimeKind.Local).ToUniversalTime()
                }
            ]
        });
        var service = new ActivityRequestService(repository);
        var input = new ActivityRequestInput(
            "Conflict",
            "",
            1,
            10,
            [new TimeBlockInput(new DateTime(2026, 6, 15, 10, 0, 0), new DateTime(2026, 6, 15, 12, 0, 0))]);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.CreateAndSubmitAsync(input, 1));

        Assert.Contains("conflicts", exception.Message);
    }

    [Fact]
    public async Task Override_RequiresAdministratorAndComment()
    {
        var repository = BuildRepository();
        repository.Requests.Add(PendingRequest());
        var service = new ActivityRequestService(repository);

        await Assert.ThrowsAsync<ArgumentException>(
            () => service.DecideAsync(50, 3, true, true, " "));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => service.DecideAsync(50, 2, true, true, "Urgent coverage"));
    }

    [Fact]
    public async Task RoutedApprover_CanApprove_AndRequestBecomesLocked()
    {
        var repository = BuildRepository();
        repository.Requests.Add(PendingRequest());
        var service = new ActivityRequestService(repository);

        await service.DecideAsync(50, 2, true, false, "Capacity confirmed");

        Assert.Equal(RequestStatus.Approved, repository.Requests[0].Status);
        Assert.True(repository.Requests[0].IsLocked);
        Assert.Single(repository.Requests[0].AuditEntries);
        await Assert.ThrowsAsync<InvalidOperationException>(
            () => service.DecideAsync(50, 2, false, false, null));
    }

    [Fact]
    public async Task Administrator_CanApproveOverride_WithAuditComment()
    {
        var repository = BuildRepository();
        repository.Requests.Add(PendingRequest());
        var service = new ActivityRequestService(repository);

        await service.DecideAsync(50, 3, true, true, "Business continuity exception");

        var request = repository.Requests[0];
        Assert.Equal(RequestStatus.ApprovedOverride, request.Status);
        Assert.Equal("Business continuity exception", request.DecisionComment);
        Assert.Equal(AuditAction.ApprovedOverride, request.AuditEntries.Single().Action);
    }

    private static ActivityRequest PendingRequest() => new()
    {
        Id = 50,
        Title = "Pending",
        RequesterId = 1,
        CategoryId = 10,
        Category = new Category { Id = 10, Name = "Client Work", ApproverId = 2 },
        Status = RequestStatus.Pending
    };

    private static FakeRepository BuildRepository() => new()
    {
        Users =
        [
            new User { Id = 1, DisplayName = "Employee", Role = UserRole.Employee },
            new User { Id = 2, DisplayName = "Approver", Role = UserRole.Approver },
            new User { Id = 3, DisplayName = "Admin", Role = UserRole.Administrator }
        ],
        Categories =
        [
            new Category { Id = 10, Name = "Client Work", ApproverId = 2 }
        ]
    };

    private sealed class FakeRepository : IPlannerRepository
    {
        public List<User> Users { get; init; } = [];
        public List<Category> Categories { get; init; } = [];
        public List<ActivityRequest> Requests { get; init; } = [];
        public Task InitializeAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task<IReadOnlyList<User>> GetUsersAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<User>>(Users);
        public Task<IReadOnlyList<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Category>>(Categories);
        public Task<IReadOnlyList<ActivityRequest>> GetRequestsAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ActivityRequest>>(Requests);
        public Task<ActivityRequest?> GetRequestAsync(int id, CancellationToken cancellationToken = default) =>
            Task.FromResult(Requests.SingleOrDefault(x => x.Id == id));
        public Task<IReadOnlyList<AuditEntry>> GetAuditEntriesAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<AuditEntry>>(Requests.SelectMany(x => x.AuditEntries).ToList());
        public Task AddRequestAsync(ActivityRequest request, CancellationToken cancellationToken = default)
        {
            request.Id = Requests.Count + 1;
            Requests.Add(request);
            return Task.CompletedTask;
        }
        public Task UpdateUserRoleAsync(int userId, UserRole role, CancellationToken cancellationToken = default)
        {
            Users.Single(x => x.Id == userId).Role = role;
            return Task.CompletedTask;
        }
        public Task UpdateCategoryApproverAsync(int categoryId, int approverId, CancellationToken cancellationToken = default)
        {
            Categories.Single(x => x.Id == categoryId).ApproverId = approverId;
            return Task.CompletedTask;
        }
        public Task SaveChangesAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    }
}
