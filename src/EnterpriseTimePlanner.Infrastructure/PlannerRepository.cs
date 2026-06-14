using EnterpriseTimePlanner.Core;
using Microsoft.EntityFrameworkCore;

namespace EnterpriseTimePlanner.Infrastructure;

public sealed class PlannerRepository(PlannerDbContext dbContext) : IPlannerRepository
{
    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        await dbContext.Database.EnsureCreatedAsync(cancellationToken);
        if (await dbContext.Users.AnyAsync(cancellationToken))
            return;

        var employee = new User
        {
            DisplayName = "Alex Employee",
            Email = "alex.employee@enterprise.local",
            Role = UserRole.Employee
        };
        var approver = new User
        {
            DisplayName = "Morgan Approver",
            Email = "morgan.approver@enterprise.local",
            Role = UserRole.Approver
        };
        var admin = new User
        {
            DisplayName = "Jordan Administrator",
            Email = "jordan.admin@enterprise.local",
            Role = UserRole.Administrator
        };
        dbContext.Users.AddRange(employee, approver, admin);
        await dbContext.SaveChangesAsync(cancellationToken);

        dbContext.Categories.AddRange(
            new Category { Name = "Client Work", ColorHex = "#2563EB", ApproverId = approver.Id },
            new Category { Name = "Training", ColorHex = "#7C3AED", ApproverId = approver.Id },
            new Category { Name = "Internal Operations", ColorHex = "#059669", ApproverId = admin.Id },
            new Category { Name = "Leave", ColorHex = "#D97706", ApproverId = admin.Id });
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<User>> GetUsersAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Users
            .AsNoTracking()
            .OrderBy(x => x.DisplayName)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Categories
            .Include(x => x.Approver)
            .AsNoTracking()
            .OrderBy(x => x.Name)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ActivityRequest>> GetRequestsAsync(CancellationToken cancellationToken = default) =>
        await dbContext.ActivityRequests
            .Include(x => x.Requester)
            .Include(x => x.Category)
                .ThenInclude(x => x!.Approver)
            .Include(x => x.DecidedBy)
            .Include(x => x.TimeBlocks)
            .Include(x => x.AuditEntries)
                .ThenInclude(x => x.Actor)
            .AsNoTracking()
            .OrderByDescending(x => x.CreatedUtc)
            .ToListAsync(cancellationToken);

    public Task<ActivityRequest?> GetRequestAsync(int id, CancellationToken cancellationToken = default) =>
        dbContext.ActivityRequests
            .Include(x => x.Requester)
            .Include(x => x.Category)
                .ThenInclude(x => x!.Approver)
            .Include(x => x.DecidedBy)
            .Include(x => x.TimeBlocks)
            .Include(x => x.AuditEntries)
                .ThenInclude(x => x.Actor)
            .SingleOrDefaultAsync(x => x.Id == id, cancellationToken);

    public async Task<IReadOnlyList<AuditEntry>> GetAuditEntriesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.AuditEntries
            .Include(x => x.ActivityRequest)
            .Include(x => x.Actor)
            .AsNoTracking()
            .OrderByDescending(x => x.OccurredUtc)
            .ToListAsync(cancellationToken);

    public Task AddRequestAsync(ActivityRequest request, CancellationToken cancellationToken = default)
    {
        dbContext.ActivityRequests.Add(request);
        return Task.CompletedTask;
    }

    public async Task UpdateUserRoleAsync(int userId, UserRole role, CancellationToken cancellationToken = default)
    {
        var user = await dbContext.Users.SingleAsync(x => x.Id == userId, cancellationToken);
        user.Role = role;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public async Task UpdateCategoryApproverAsync(
        int categoryId,
        int approverId,
        CancellationToken cancellationToken = default)
    {
        var category = await dbContext.Categories.SingleAsync(x => x.Id == categoryId, cancellationToken);
        category.ApproverId = approverId;
        await dbContext.SaveChangesAsync(cancellationToken);
    }

    public Task SaveChangesAsync(CancellationToken cancellationToken = default) =>
        dbContext.SaveChangesAsync(cancellationToken);
}
