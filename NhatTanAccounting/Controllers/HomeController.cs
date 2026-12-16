using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using NhatTanAccounting.Services;
using NhatTanAccounting.ViewModels;
namespace NhatTanAccounting.Controllers;
[Authorize]
public class HomeController(ReportService reports,AccessService access) : Controller
{
    public async Task<IActionResult> Index(ReportFilter f)
    {
        var companies=await access.Companies();if(companies.Count==0)return View("NoAccess");
        if(f.CompanyId==0)f.CompanyId=companies[0].Id;
        if(!await access.Can(f.CompanyId,f.BranchId,"Reports","View"))
        {var branches=await access.Branches(f.CompanyId,"Reports");if(branches.Count==0)return View("NoAccess");f.BranchId=branches[0].Id;}
        f.Kind="Dashboard";ViewData["CompanyId"]=f.CompanyId;ViewData["BranchId"]=f.BranchId;
        return View(await reports.Build(f));
    }
}
