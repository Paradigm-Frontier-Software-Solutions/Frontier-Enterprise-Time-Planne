using ClosedXML.Excel;
using EnterpriseTimePlanner.Core;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace EnterpriseTimePlanner.Infrastructure;

public sealed class ReportExporter : IReportExporter
{
    public Task ExportExcelAsync(
        string path,
        IReadOnlyCollection<ActivityRequest> requests,
        CancellationToken cancellationToken = default)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Activity Report");
        var headers = new[]
        {
            "ID", "Title", "Requester", "Category", "Status", "Start", "End",
            "Hours", "Decision By", "Decision Comment"
        };
        for (var column = 0; column < headers.Length; column++)
            sheet.Cell(1, column + 1).Value = headers[column];

        var row = 2;
        foreach (var request in requests)
        {
            foreach (var block in request.TimeBlocks.DefaultIfEmpty())
            {
                sheet.Cell(row, 1).Value = request.Id;
                sheet.Cell(row, 2).Value = request.Title;
                sheet.Cell(row, 3).Value = request.Requester?.DisplayName ?? "";
                sheet.Cell(row, 4).Value = request.Category?.Name ?? "";
                sheet.Cell(row, 5).Value = request.Status.ToString();
                if (block is not null)
                {
                    sheet.Cell(row, 6).Value = block.StartUtc.ToLocalTime();
                    sheet.Cell(row, 7).Value = block.EndUtc.ToLocalTime();
                    sheet.Cell(row, 8).Value = (block.EndUtc - block.StartUtc).TotalHours;
                }
                sheet.Cell(row, 9).Value = request.DecidedBy?.DisplayName ?? "";
                sheet.Cell(row, 10).Value = request.DecisionComment ?? "";
                row++;
            }
        }

        var range = sheet.RangeUsed();
        if (range is not null)
        {
            range.CreateTable();
            range.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        }
        sheet.SheetView.FreezeRows(1);
        sheet.Columns().AdjustToContents();
        workbook.SaveAs(path);
        return Task.CompletedTask;
    }

    public Task ExportPdfAsync(
        string path,
        IReadOnlyCollection<ActivityRequest> requests,
        CancellationToken cancellationToken = default)
    {
        QuestPDF.Settings.License = LicenseType.Community;
        Document.Create(container => container.Page(page =>
        {
            page.Size(PageSizes.A4.Landscape());
            page.Margin(24);
            page.DefaultTextStyle(x => x.FontSize(8));
            page.Header().Column(column =>
            {
                column.Item().Text("Enterprise Time Planner").Bold().FontSize(18).FontColor(Colors.Blue.Darken2);
                column.Item().Text($"Activity report generated {DateTime.Now:g}");
            });
            page.Content().PaddingVertical(12).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(32);
                    columns.RelativeColumn(2);
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                    columns.RelativeColumn();
                });
                table.Header(header =>
                {
                    foreach (var label in new[] { "ID", "Title", "Requester", "Category", "Status", "Schedule", "Hours" })
                        header.Cell().Background(Colors.Blue.Darken2).Padding(5)
                            .Text(label).FontColor(Colors.White).Bold();
                });
                foreach (var request in requests)
                {
                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(request.Id.ToString());
                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(request.Title);
                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(request.Requester?.DisplayName ?? "");
                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(request.Category?.Name ?? "");
                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text(request.Status.ToString());
                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4)
                        .Text(string.Join("\n", request.TimeBlocks.Select(x =>
                            $"{x.StartUtc.ToLocalTime():g} - {x.EndUtc.ToLocalTime():g}")));
                    table.Cell().BorderBottom(1).BorderColor(Colors.Grey.Lighten2).Padding(4).Text($"{request.TotalHours:0.##}");
                }
            });
            page.Footer().AlignCenter().Text(text =>
            {
                text.Span("Page ");
                text.CurrentPageNumber();
                text.Span(" of ");
                text.TotalPages();
            });
        })).GeneratePdf(path);
        return Task.CompletedTask;
    }
}
