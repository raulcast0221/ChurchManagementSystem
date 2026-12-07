using ChurchManagementSystem.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeOpenXml;
using OfficeOpenXml.Style;
using System.Drawing;

namespace ChurchManagementSystem.Controllers
{
    [Authorize(Roles = "Admin,DepartmentHead")]
    public class ExportController : Controller
    {
        private readonly ApplicationDbContext _context;

        public ExportController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Volunteers()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            var volunteers = await _context.Volunteer
                .Include(v => v.Assignments)
                .ToListAsync();

            using var package = new ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("Volunteers");

            // Header row
            sheet.Cells[1, 1].Value = "First Name";
            sheet.Cells[1, 2].Value = "Last Name";
            sheet.Cells[1, 3].Value = "Phone Number";
            sheet.Cells[1, 4].Value = "SMS Opt-In";
            sheet.Cells[1, 5].Value = "Total Shifts";
            sheet.Cells[1, 6].Value = "Confirmed Shifts";

            // Style header
            using (var range = sheet.Cells[1, 1, 1, 6])
            {
                range.Style.Font.Bold = true;
                range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                range.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(197, 160, 89));
                range.Style.Font.Color.SetColor(Color.Black);
            }

            // Data rows
            int row = 2;
            foreach (var v in volunteers)
            {
                sheet.Cells[row, 1].Value = v.FirstName;
                sheet.Cells[row, 2].Value = v.LastName;
                sheet.Cells[row, 3].Value = v.PhoneNumber;
                sheet.Cells[row, 4].Value = v.SmsOptIn ? "Yes" : "No";
                sheet.Cells[row, 5].Value = v.Assignments.Count;
                sheet.Cells[row, 6].Value = v.Assignments.Count(a => a.Status == "Confirmed");
                row++;
            }

            sheet.Cells[sheet.Dimension.Address].AutoFitColumns();

            var bytes = package.GetAsByteArray();
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Volunteers.xlsx");
        }

        public async Task<IActionResult> Shifts()
        {
            ExcelPackage.LicenseContext = LicenseContext.NonCommercial;

            var events = await _context.ChurchEvent
                .Include(e => e.Assignments)
                    .ThenInclude(a => a.Volunteer)
                .Where(e => e.EventDate >= DateTime.Now)
                .OrderBy(e => e.EventDate)
                .ToListAsync();

            using var package = new ExcelPackage();
            var sheet = package.Workbook.Worksheets.Add("Upcoming Shifts");

            // Header row
            sheet.Cells[1, 1].Value = "Ministry";
            sheet.Cells[1, 2].Value = "Date";
            sheet.Cells[1, 3].Value = "Time";
            sheet.Cells[1, 4].Value = "Location";
            sheet.Cells[1, 5].Value = "Volunteer";
            sheet.Cells[1, 6].Value = "Phone";
            sheet.Cells[1, 7].Value = "Status";
            sheet.Cells[1, 8].Value = "Role";

            // Style header
            using (var range = sheet.Cells[1, 1, 1, 8])
            {
                range.Style.Font.Bold = true;
                range.Style.Fill.PatternType = ExcelFillStyle.Solid;
                range.Style.Fill.BackgroundColor.SetColor(Color.FromArgb(197, 160, 89));
                range.Style.Font.Color.SetColor(Color.Black);
            }

            int row = 2;
            foreach (var e in events)
            {
                if (e.Assignments.Any())
                {
                    foreach (var a in e.Assignments)
                    {
                        sheet.Cells[row, 1].Value = e.MinistryName;
                        sheet.Cells[row, 2].Value = e.EventDate.ToString("MMM dd, yyyy");
                        sheet.Cells[row, 3].Value = e.EventDate.ToString("h:mm tt");
                        sheet.Cells[row, 4].Value = e.Location;
                        sheet.Cells[row, 5].Value = a.Volunteer?.FirstName + " " + a.Volunteer?.LastName;
                        sheet.Cells[row, 6].Value = a.Volunteer?.PhoneNumber;
                        sheet.Cells[row, 7].Value = a.Status;
                        sheet.Cells[row, 8].Value = a.RoleDescription;
                        row++;
                    }
                }
                else
                {
                    sheet.Cells[row, 1].Value = e.MinistryName;
                    sheet.Cells[row, 2].Value = e.EventDate.ToString("MMM dd, yyyy");
                    sheet.Cells[row, 3].Value = e.EventDate.ToString("h:mm tt");
                    sheet.Cells[row, 4].Value = e.Location;
                    sheet.Cells[row, 5].Value = "No volunteers yet";
                    row++;
                }
            }

            sheet.Cells[sheet.Dimension.Address].AutoFitColumns();

            var bytes = package.GetAsByteArray();
            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Shifts.xlsx");
        }
    }
}
