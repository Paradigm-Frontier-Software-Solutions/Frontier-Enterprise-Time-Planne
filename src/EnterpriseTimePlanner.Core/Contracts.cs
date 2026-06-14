namespace EnterpriseTimePlanner.Core;

public interface IPlannerRepository
{
    Task InitializeAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<User>> GetUsersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ActivityRequest>> GetRequestsAsync(CancellationToken cancellationToken = default);
    Task<ActivityRequest?> GetRequestAsync(int id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<AuditEntry>> GetAuditEntriesAsync(CancellationToken cancellationToken = default);
    Task AddRequestAsync(ActivityRequest request, CancellationToken cancellationToken = default);
    Task UpdateUserRoleAsync(int userId, UserRole role, CancellationToken cancellationToken = default);
    Task UpdateCategoryApproverAsync(int categoryId, int approverId, CancellationToken cancellationToken = default);
    Task SaveChangesAsync(CancellationToken cancellationToken = default);
}

public interface IReportExporter
{
    Task ExportExcelAsync(string path, IReadOnlyCollection<ActivityRequest> requests, CancellationToken cancellationToken = default);
    Task ExportPdfAsync(string path, IReadOnlyCollection<ActivityRequest> requests, CancellationToken cancellationToken = default);
}

public interface IActivityRequestService
{
    Task<ActivityRequest> CreateAndSubmitAsync(ActivityRequestInput input, int actorId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ConflictResult>> FindConflictsAsync(
        int requesterId,
        IEnumerable<TimeBlockInput> blocks,
        int? excludingRequestId = null,
        CancellationToken cancellationToken = default);
    Task DecideAsync(
        int requestId,
        int actorId,
        bool approve,
        bool useOverride,
        string? comment,
        CancellationToken cancellationToken = default);
    Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken = default);
}
