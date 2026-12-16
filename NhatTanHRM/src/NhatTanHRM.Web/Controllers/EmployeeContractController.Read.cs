using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers
{
    public partial class EmployeeContractController
    {
        private IQueryable<EmployeeContract> FilterContracts(
            string? keyword, ContractStatus? status, bool expiring, DateTime today, int? branchId)
        {
            var contracts = _context.EmployeeContracts.AsNoTracking();
            if (branchId.HasValue)
                contracts = contracts.Where(c => c.Employee.BranchID == branchId.Value);
            if (!string.IsNullOrWhiteSpace(keyword))
            {
                var search = keyword.Trim();
                contracts = contracts.Where(c => c.ContractCode.Contains(search) ||
                    c.Employee.EmployeeCode.Contains(search) ||
                    (c.Employee.LastName + " " + c.Employee.FirstName).Contains(search) ||
                    c.ContractType.ContractTypeName.Contains(search));
            }

            if (status.HasValue)
                contracts = contracts.Where(c => c.Status == status.Value);

            if (expiring)
                contracts = contracts.ExpiringWithinWarningPeriod(today);

            return contracts.Include(c => c.Employee)
                .Include(c => c.ContractType)
                .OrderByDescending(c => c.CreatedAt)
                .ThenByDescending(c => c.ContractID);
        }

        [HttpGet]
        public async Task<IActionResult> ExportToExcel(string? keyword, ContractStatus? status, bool expiring = false, int? branchId = null)
        {
            var today = DateTime.Today;
            var contracts = await FilterContracts(keyword, status, expiring, today, branchId).ToListAsync();
            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Hợp đồng lao động");
            string[] headers =
            [
                "Mã hợp đồng", "Mã nhân viên", "Họ và tên", "Loại hợp đồng",
                "Ngày ký", "Ngày bắt đầu", "Ngày hết hạn", "Trạng thái", "Lương cơ bản (VNĐ)"
            ];

            for (int column = 0; column < headers.Length; column++)
                sheet.Cell(1, column + 1).Value = headers[column];

            int row = 2;
            foreach (var contract in contracts)
            {
                sheet.Cell(row, 1).Value = contract.ContractCode;
                sheet.Cell(row, 2).Value = contract.Employee.EmployeeCode;
                sheet.Cell(row, 3).Value = $"{contract.Employee.LastName} {contract.Employee.FirstName}";
                sheet.Cell(row, 4).Value = contract.ContractType.ContractTypeName;
                if (contract.SignedDate is DateTime signedDate)
                    sheet.Cell(row, 5).Value = signedDate;
                sheet.Cell(row, 6).Value = contract.StartDate;
                if (contract.EndDate is DateTime endDate)
                    sheet.Cell(row, 7).Value = endDate;
                sheet.Cell(row, 8).Value = contract.Status.GetLabel();
                sheet.Cell(row, 9).Value = contract.BasicSalary;
                row++;
            }

            sheet.Columns(5, 7).Style.DateFormat.Format = "dd/MM/yyyy";
            sheet.Column(9).Style.NumberFormat.Format = "#,##0.00";
            sheet.Range(1, 1, 1, headers.Length).Style.Font.Bold = true;
            sheet.SheetView.FreezeRows(1);
            sheet.Columns(1, headers.Length).AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return File(stream.ToArray(),
                "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
                $"HopDongLaoDong_{today:yyyyMMdd}.xlsx");
        }

        private async Task<IQueryable<EmployeeContract>> GetPersonalContracts(UserManager<ApplicationUser> userManager)
        {
            var employeeId = (await userManager.GetUserAsync(User))?.EmployeeID;
            return _context.EmployeeContracts.AsNoTracking()
                .Where(c => c.EmployeeID == employeeId && c.Status != ContractStatus.Draft);
        }

        [HttpGet]
        public async Task<IActionResult> Mine([FromServices] UserManager<ApplicationUser> userManager)
        {
            var contracts = await (await GetPersonalContracts(userManager))
                .Include(c => c.ContractType)
                .OrderByDescending(c => c.StartDate)
                .ThenByDescending(c => c.ContractID)
                .ToListAsync();
            return View(contracts);
        }

        [HttpGet]
        public async Task<IActionResult> MineDetails(int id, [FromServices] UserManager<ApplicationUser> userManager)
        {
            var contract = await FindDetails(await GetPersonalContracts(userManager), id);
            if (contract == null)
                return NotFound();

            ViewData["PersonalContract"] = true;
            return View(nameof(Details), contract);
        }

        [HttpGet]
        public async Task<IActionResult> MineDownload(int id, [FromServices] UserManager<ApplicationUser> userManager)
        {
            var contract = await (await GetPersonalContracts(userManager))
                .FirstOrDefaultAsync(c => c.ContractID == id);
            return contract == null ? NotFound() : DownloadFile(contract, nameof(MineDetails));
        }
    }
}
