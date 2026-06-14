using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using EnterpriseTimePlanner.Core;
using Microsoft.Win32;

namespace EnterpriseTimePlanner.App;

public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    protected bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        return true;
    }
    protected void Notify([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}

public sealed class TimeBlockEditor : ObservableObject
{
    private DateTime _date = DateTime.Today;
    private string _startTime = "09:00";
    private string _endTime = "10:00";
    public DateTime Date { get => _date; set => Set(ref _date, value); }
    public string StartTime { get => _startTime; set => Set(ref _startTime, value); }
    public string EndTime { get => _endTime; set => Set(ref _endTime, value); }

    public TimeBlockInput ToInput()
    {
        if (!TimeSpan.TryParse(StartTime, out var start) || !TimeSpan.TryParse(EndTime, out var end))
            throw new ArgumentException("Times must use a format such as 09:00 or 14:30.");
        return new TimeBlockInput(Date.Date.Add(start), Date.Date.Add(end));
    }
}

public sealed record CategoryChartItem(string Name, double Hours, double Percentage);
public sealed record CalendarEntry(string Time, string Title, string Category, string Status);
public sealed record CalendarDay(DateTime Date, string Label, ObservableCollection<CalendarEntry> Entries);

public sealed class MainViewModel : ObservableObject
{
    private readonly IPlannerRepository _repository;
    private readonly IActivityRequestService _requestService;
    private readonly IReportExporter _reportExporter;
    private User? _currentUser;
    private Category? _selectedCategory;
    private ActivityRequest? _selectedRequest;
    private string _title = "";
    private string _description = "";
    private string _decisionComment = "";
    private string _statusMessage = "Ready";
    private DateTime _weekStart = StartOfWeek(DateTime.Today);
    private int _pendingCount;
    private int _approvedCount;
    private int _rejectedCount;
    private double _approvedHours;

    public ObservableCollection<User> Users { get; } = [];
    public ObservableCollection<Category> Categories { get; } = [];
    public ObservableCollection<ActivityRequest> Requests { get; } = [];
    public ObservableCollection<ActivityRequest> ApprovalQueue { get; } = [];
    public ObservableCollection<AuditEntry> AuditEntries { get; } = [];
    public ObservableCollection<TimeBlockEditor> NewBlocks { get; } = [new()];
    public ObservableCollection<CategoryChartItem> CategoryChart { get; } = [];
    public ObservableCollection<CalendarDay> WeekDays { get; } = [];
    public IReadOnlyList<UserRole> Roles { get; } = Enum.GetValues<UserRole>();

    public User? CurrentUser
    {
        get => _currentUser;
        set
        {
            if (Set(ref _currentUser, value))
            {
                Notify(nameof(IsAdministrator));
                BuildApprovalQueue();
                RaiseCommandStates();
            }
        }
    }
    public bool IsAdministrator => CurrentUser?.Role == UserRole.Administrator;
    public Category? SelectedCategory { get => _selectedCategory; set => Set(ref _selectedCategory, value); }
    public ActivityRequest? SelectedRequest
    {
        get => _selectedRequest;
        set
        {
            if (Set(ref _selectedRequest, value))
                RaiseCommandStates();
        }
    }
    public string Title { get => _title; set => Set(ref _title, value); }
    public string Description { get => _description; set => Set(ref _description, value); }
    public string DecisionComment { get => _decisionComment; set => Set(ref _decisionComment, value); }
    public string StatusMessage { get => _statusMessage; set => Set(ref _statusMessage, value); }
    public DateTime WeekStart
    {
        get => _weekStart;
        set
        {
            if (Set(ref _weekStart, StartOfWeek(value)))
                BuildCalendar();
        }
    }
    public string WeekLabel => $"{WeekStart:MMM d} - {WeekStart.AddDays(6):MMM d, yyyy}";
    public int PendingCount { get => _pendingCount; private set => Set(ref _pendingCount, value); }
    public int ApprovedCount { get => _approvedCount; private set => Set(ref _approvedCount, value); }
    public int RejectedCount { get => _rejectedCount; private set => Set(ref _rejectedCount, value); }
    public double ApprovedHours { get => _approvedHours; private set => Set(ref _approvedHours, value); }

    public ICommand RefreshCommand { get; }
    public ICommand AddBlockCommand { get; }
    public ICommand RemoveBlockCommand { get; }
    public ICommand SubmitCommand { get; }
    public ICommand ApproveCommand { get; }
    public ICommand RejectCommand { get; }
    public ICommand ApproveOverrideCommand { get; }
    public ICommand RejectOverrideCommand { get; }
    public ICommand PreviousWeekCommand { get; }
    public ICommand NextWeekCommand { get; }
    public ICommand ExportExcelCommand { get; }
    public ICommand ExportPdfCommand { get; }
    public ICommand SaveRoleCommand { get; }
    public ICommand SaveRoutingCommand { get; }

    public MainViewModel(
        IPlannerRepository repository,
        IActivityRequestService requestService,
        IReportExporter reportExporter)
    {
        _repository = repository;
        _requestService = requestService;
        _reportExporter = reportExporter;

        Action<Exception> showError = exception =>
        {
            StatusMessage = exception.Message;
            MessageBox.Show(exception.Message, "Enterprise Time Planner", MessageBoxButton.OK, MessageBoxImage.Warning);
        };
        RefreshCommand = new AsyncRelayCommand(_ => LoadAsync(), onError: showError);
        RelayCommand? removeBlockCommand = null;
        removeBlockCommand = new RelayCommand(
            block =>
            {
                NewBlocks.Remove((TimeBlockEditor)block!);
                removeBlockCommand!.RaiseCanExecuteChanged();
            },
            _ => NewBlocks.Count > 1);
        RemoveBlockCommand = removeBlockCommand;
        AddBlockCommand = new RelayCommand(_ =>
        {
            NewBlocks.Add(new TimeBlockEditor());
            removeBlockCommand!.RaiseCanExecuteChanged();
        });
        SubmitCommand = new AsyncRelayCommand(_ => SubmitAsync(), _ => CurrentUser is not null, showError);
        ApproveCommand = new AsyncRelayCommand(_ => DecideAsync(true, false), CanDecide, showError);
        RejectCommand = new AsyncRelayCommand(_ => DecideAsync(false, false), CanDecide, showError);
        ApproveOverrideCommand = new AsyncRelayCommand(_ => DecideAsync(true, true), CanOverride, showError);
        RejectOverrideCommand = new AsyncRelayCommand(_ => DecideAsync(false, true), CanOverride, showError);
        PreviousWeekCommand = new RelayCommand(_ => WeekStart = WeekStart.AddDays(-7));
        NextWeekCommand = new RelayCommand(_ => WeekStart = WeekStart.AddDays(7));
        ExportExcelCommand = new AsyncRelayCommand(_ => ExportAsync(true), _ => Requests.Count > 0, showError);
        ExportPdfCommand = new AsyncRelayCommand(_ => ExportAsync(false), _ => Requests.Count > 0, showError);
        SaveRoleCommand = new AsyncRelayCommand(user => SaveRoleAsync((User)user!), _ => IsAdministrator, showError);
        SaveRoutingCommand = new AsyncRelayCommand(category => SaveRoutingAsync((Category)category!), _ => IsAdministrator, showError);
    }

    public async Task LoadAsync()
    {
        var currentUserId = CurrentUser?.Id;
        Replace(Users, await _repository.GetUsersAsync());
        Replace(Categories, await _repository.GetCategoriesAsync());
        Replace(Requests, await _repository.GetRequestsAsync());
        Replace(AuditEntries, await _repository.GetAuditEntriesAsync());
        CurrentUser = Users.SingleOrDefault(x => x.Id == currentUserId) ?? Users.FirstOrDefault();
        var selectedCategoryId = SelectedCategory?.Id;
        SelectedCategory = Categories.SingleOrDefault(x => x.Id == selectedCategoryId) ?? Categories.FirstOrDefault();
        await UpdateDashboardAsync();
        BuildApprovalQueue();
        BuildCalendar();
        StatusMessage = $"Loaded {Requests.Count} request(s). Database is stored locally.";
    }

    private async Task SubmitAsync()
    {
        var input = new ActivityRequestInput(
            Title,
            Description,
            CurrentUser!.Id,
            SelectedCategory?.Id ?? 0,
            NewBlocks.Select(x => x.ToInput()).ToList());
        await _requestService.CreateAndSubmitAsync(input, CurrentUser.Id);
        Title = "";
        Description = "";
        NewBlocks.Clear();
        NewBlocks.Add(new TimeBlockEditor());
        await LoadAsync();
        StatusMessage = "Request submitted for category-based approval.";
    }

    private bool CanDecide(object? _) =>
        SelectedRequest is { Status: RequestStatus.Pending } && CurrentUser is not null
        && SelectedRequest.Category?.ApproverId == CurrentUser.Id;

    private bool CanOverride(object? _) =>
        SelectedRequest is { Status: RequestStatus.Pending } && IsAdministrator;

    private async Task DecideAsync(bool approve, bool useOverride)
    {
        await _requestService.DecideAsync(
            SelectedRequest!.Id,
            CurrentUser!.Id,
            approve,
            useOverride,
            DecisionComment);
        DecisionComment = "";
        SelectedRequest = null;
        await LoadAsync();
        StatusMessage = useOverride
            ? $"Request {(approve ? "approved" : "rejected")} by override."
            : $"Request {(approve ? "approved" : "rejected")}.";
    }

    private async Task ExportAsync(bool excel)
    {
        var dialog = new SaveFileDialog
        {
            Filter = excel ? "Excel Workbook (*.xlsx)|*.xlsx" : "PDF Document (*.pdf)|*.pdf",
            DefaultExt = excel ? ".xlsx" : ".pdf",
            FileName = $"Enterprise-Time-Report-{DateTime.Today:yyyy-MM-dd}"
        };
        if (dialog.ShowDialog() != true)
            return;
        if (excel)
            await _reportExporter.ExportExcelAsync(dialog.FileName, Requests);
        else
            await _reportExporter.ExportPdfAsync(dialog.FileName, Requests);
        StatusMessage = $"Report exported to {dialog.FileName}";
    }

    private async Task SaveRoleAsync(User user)
    {
        await _repository.UpdateUserRoleAsync(user.Id, user.Role);
        await LoadAsync();
        StatusMessage = $"Updated {user.DisplayName}'s role.";
    }

    private async Task SaveRoutingAsync(Category category)
    {
        await _repository.UpdateCategoryApproverAsync(category.Id, category.ApproverId);
        await LoadAsync();
        StatusMessage = $"Updated approval routing for {category.Name}.";
    }

    private async Task UpdateDashboardAsync()
    {
        var summary = await _requestService.GetDashboardAsync();
        PendingCount = summary.Pending;
        ApprovedCount = summary.Approved;
        RejectedCount = summary.Rejected;
        ApprovedHours = summary.ApprovedHours;
        CategoryChart.Clear();
        var max = Math.Max(summary.HoursByCategory.Values.DefaultIfEmpty(0).Max(), 1);
        foreach (var item in summary.HoursByCategory.OrderByDescending(x => x.Value))
            CategoryChart.Add(new CategoryChartItem(item.Key, item.Value, item.Value / max * 100));
    }

    private void BuildApprovalQueue()
    {
        ApprovalQueue.Clear();
        if (CurrentUser is null)
            return;
        var routed = Requests.Where(x => x.Status == RequestStatus.Pending
            && (x.Category?.ApproverId == CurrentUser.Id || CurrentUser.Role == UserRole.Administrator));
        foreach (var request in routed)
            ApprovalQueue.Add(request);
    }

    private void BuildCalendar()
    {
        WeekDays.Clear();
        for (var day = 0; day < 7; day++)
        {
            var date = WeekStart.AddDays(day);
            var entries = Requests
                .SelectMany(request => request.TimeBlocks
                    .Where(block => block.StartUtc.ToLocalTime().Date == date.Date)
                    .Select(block => new CalendarEntry(
                        $"{block.StartUtc.ToLocalTime():HH:mm}-{block.EndUtc.ToLocalTime():HH:mm}",
                        request.Title,
                        request.Category?.Name ?? "",
                        request.Status.ToString())))
                .OrderBy(x => x.Time)
                .ToList();
            WeekDays.Add(new CalendarDay(date, date.ToString("ddd\ndd MMM"), new ObservableCollection<CalendarEntry>(entries)));
        }
        Notify(nameof(WeekLabel));
    }

    private void RaiseCommandStates()
    {
        foreach (var command in new[]
        {
            SubmitCommand, ApproveCommand, RejectCommand, ApproveOverrideCommand,
            RejectOverrideCommand, ExportExcelCommand, ExportPdfCommand,
            SaveRoleCommand, SaveRoutingCommand
        })
        {
            if (command is AsyncRelayCommand asyncCommand)
                asyncCommand.RaiseCanExecuteChanged();
        }
    }

    private static DateTime StartOfWeek(DateTime date)
    {
        var difference = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
        return date.Date.AddDays(-difference);
    }

    private static void Replace<T>(ObservableCollection<T> target, IEnumerable<T> source)
    {
        target.Clear();
        foreach (var item in source)
            target.Add(item);
    }
}
