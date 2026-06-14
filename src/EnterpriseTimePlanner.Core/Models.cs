namespace EnterpriseTimePlanner.Core;

public enum UserRole
{
    Employee,
    Approver,
    Administrator
}

public enum RequestStatus
{
    Draft,
    Pending,
    Approved,
    Rejected,
    ApprovedOverride,
    RejectedOverride
}

public enum AuditAction
{
    Created,
    Submitted,
    Updated,
    Approved,
    Rejected,
    ApprovedOverride,
    RejectedOverride
}

public sealed class User
{
    public int Id { get; set; }
    public string DisplayName { get; set; } = "";
    public string Email { get; set; } = "";
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    public ICollection<Category> CategoriesToApprove { get; set; } = new List<Category>();
    public ICollection<ActivityRequest> Requests { get; set; } = new List<ActivityRequest>();
}

public sealed class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string ColorHex { get; set; } = "#2563EB";
    public int ApproverId { get; set; }
    public User? Approver { get; set; }
    public ICollection<ActivityRequest> Requests { get; set; } = new List<ActivityRequest>();
}

public sealed class ActivityRequest
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public int RequesterId { get; set; }
    public User? Requester { get; set; }
    public int CategoryId { get; set; }
    public Category? Category { get; set; }
    public RequestStatus Status { get; set; } = RequestStatus.Draft;
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
    public int? DecidedById { get; set; }
    public User? DecidedBy { get; set; }
    public DateTime? DecidedUtc { get; set; }
    public string? DecisionComment { get; set; }
    public ICollection<TimeBlock> TimeBlocks { get; set; } = new List<TimeBlock>();
    public ICollection<AuditEntry> AuditEntries { get; set; } = new List<AuditEntry>();

    public bool IsLocked => Status is RequestStatus.Approved or RequestStatus.Rejected
        or RequestStatus.ApprovedOverride or RequestStatus.RejectedOverride;
    public double TotalHours => TimeBlocks.Sum(x => (x.EndUtc - x.StartUtc).TotalHours);
}

public sealed class TimeBlock
{
    public int Id { get; set; }
    public int ActivityRequestId { get; set; }
    public ActivityRequest? ActivityRequest { get; set; }
    public DateTime StartUtc { get; set; }
    public DateTime EndUtc { get; set; }
}

public sealed class AuditEntry
{
    public int Id { get; set; }
    public int ActivityRequestId { get; set; }
    public ActivityRequest? ActivityRequest { get; set; }
    public int ActorId { get; set; }
    public User? Actor { get; set; }
    public AuditAction Action { get; set; }
    public string Details { get; set; } = "";
    public DateTime OccurredUtc { get; set; } = DateTime.UtcNow;
}

public sealed record TimeBlockInput(DateTime StartLocal, DateTime EndLocal);
public sealed record ActivityRequestInput(
    string Title,
    string Description,
    int RequesterId,
    int CategoryId,
    IReadOnlyCollection<TimeBlockInput> Blocks);

public sealed record ConflictResult(int RequestId, string Title, DateTime StartLocal, DateTime EndLocal);
public sealed record DashboardSummary(
    int Pending,
    int Approved,
    int Rejected,
    double ApprovedHours,
    IReadOnlyDictionary<string, double> HoursByCategory);
