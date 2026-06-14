namespace EnterpriseTimePlanner.Core;

public sealed class ActivityRequestService(IPlannerRepository repository) : IActivityRequestService
{
    public async Task<ActivityRequest> CreateAndSubmitAsync(
        ActivityRequestInput input,
        int actorId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(input.Title))
            throw new ArgumentException("A title is required.");
        if (input.Blocks.Count == 0)
            throw new ArgumentException("At least one time block is required.");
        if (input.Blocks.Any(x => x.EndLocal <= x.StartLocal))
            throw new ArgumentException("Every time block must end after it starts.");

        var users = await repository.GetUsersAsync(cancellationToken);
        var categories = await repository.GetCategoriesAsync(cancellationToken);
        if (users.All(x => x.Id != input.RequesterId))
            throw new ArgumentException("The requester does not exist.");
        if (categories.All(x => x.Id != input.CategoryId))
            throw new ArgumentException("The category does not exist.");

        var conflicts = await FindConflictsAsync(input.RequesterId, input.Blocks, cancellationToken: cancellationToken);
        if (conflicts.Count > 0)
            throw new InvalidOperationException($"The request conflicts with {conflicts.Count} existing time block(s).");

        var now = DateTime.UtcNow;
        var request = new ActivityRequest
        {
            Title = input.Title.Trim(),
            Description = input.Description.Trim(),
            RequesterId = input.RequesterId,
            CategoryId = input.CategoryId,
            Status = RequestStatus.Pending,
            CreatedUtc = now,
            UpdatedUtc = now,
            TimeBlocks = input.Blocks.Select(x => new TimeBlock
            {
                StartUtc = x.StartLocal.ToUniversalTime(),
                EndUtc = x.EndLocal.ToUniversalTime()
            }).ToList()
        };
        request.AuditEntries.Add(new AuditEntry
        {
            ActorId = actorId,
            Action = AuditAction.Created,
            Details = "Activity request created."
        });
        request.AuditEntries.Add(new AuditEntry
        {
            ActorId = actorId,
            Action = AuditAction.Submitted,
            Details = $"Submitted with {request.TimeBlocks.Count} time block(s)."
        });

        await repository.AddRequestAsync(request, cancellationToken);
        await repository.SaveChangesAsync(cancellationToken);
        return request;
    }

    public async Task<IReadOnlyList<ConflictResult>> FindConflictsAsync(
        int requesterId,
        IEnumerable<TimeBlockInput> blocks,
        int? excludingRequestId = null,
        CancellationToken cancellationToken = default)
    {
        var candidates = (await repository.GetRequestsAsync(cancellationToken))
            .Where(x => x.RequesterId == requesterId
                && x.Id != excludingRequestId
                && x.Status is not RequestStatus.Rejected and not RequestStatus.RejectedOverride);

        var requested = blocks.Select(x => (
            StartUtc: x.StartLocal.ToUniversalTime(),
            EndUtc: x.EndLocal.ToUniversalTime())).ToList();

        return candidates
            .SelectMany(request => request.TimeBlocks
                .Where(existing => requested.Any(candidate =>
                    candidate.StartUtc < existing.EndUtc && candidate.EndUtc > existing.StartUtc))
                .Select(existing => new ConflictResult(
                    request.Id,
                    request.Title,
                    existing.StartUtc.ToLocalTime(),
                    existing.EndUtc.ToLocalTime())))
            .ToList();
    }

    public async Task DecideAsync(
        int requestId,
        int actorId,
        bool approve,
        bool useOverride,
        string? comment,
        CancellationToken cancellationToken = default)
    {
        var request = await repository.GetRequestAsync(requestId, cancellationToken)
            ?? throw new InvalidOperationException("The request was not found.");
        if (request.IsLocked)
            throw new InvalidOperationException("This request is locked because a final decision has already been made.");
        if (request.Status != RequestStatus.Pending)
            throw new InvalidOperationException("Only pending requests can be decided.");
        if (useOverride && string.IsNullOrWhiteSpace(comment))
            throw new ArgumentException("An override comment is mandatory.");

        var actor = (await repository.GetUsersAsync(cancellationToken)).SingleOrDefault(x => x.Id == actorId)
            ?? throw new InvalidOperationException("The acting user was not found.");
        var routedApproverId = request.Category?.ApproverId
            ?? (await repository.GetCategoriesAsync(cancellationToken)).Single(x => x.Id == request.CategoryId).ApproverId;
        var isRoutedApprover = routedApproverId == actorId;

        if (!useOverride && !isRoutedApprover)
            throw new UnauthorizedAccessException("This request is routed to a different approver.");
        if (useOverride && actor.Role != UserRole.Administrator)
            throw new UnauthorizedAccessException("Only administrators can override approval routing.");

        request.Status = (approve, useOverride) switch
        {
            (true, false) => RequestStatus.Approved,
            (false, false) => RequestStatus.Rejected,
            (true, true) => RequestStatus.ApprovedOverride,
            _ => RequestStatus.RejectedOverride
        };
        request.DecidedById = actorId;
        request.DecidedUtc = DateTime.UtcNow;
        request.UpdatedUtc = DateTime.UtcNow;
        request.DecisionComment = string.IsNullOrWhiteSpace(comment) ? null : comment.Trim();
        request.AuditEntries.Add(new AuditEntry
        {
            ActorId = actorId,
            Action = request.Status switch
            {
                RequestStatus.Approved => AuditAction.Approved,
                RequestStatus.Rejected => AuditAction.Rejected,
                RequestStatus.ApprovedOverride => AuditAction.ApprovedOverride,
                _ => AuditAction.RejectedOverride
            },
            Details = request.DecisionComment ?? "No decision comment supplied."
        });

        await repository.SaveChangesAsync(cancellationToken);
    }

    public async Task<DashboardSummary> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var requests = await repository.GetRequestsAsync(cancellationToken);
        var approved = requests.Where(x => x.Status is RequestStatus.Approved or RequestStatus.ApprovedOverride).ToList();
        return new DashboardSummary(
            requests.Count(x => x.Status == RequestStatus.Pending),
            approved.Count,
            requests.Count(x => x.Status is RequestStatus.Rejected or RequestStatus.RejectedOverride),
            approved.Sum(x => x.TotalHours),
            approved
                .GroupBy(x => x.Category?.Name ?? "Uncategorized")
                .ToDictionary(x => x.Key, x => x.Sum(r => r.TotalHours)));
    }
}
