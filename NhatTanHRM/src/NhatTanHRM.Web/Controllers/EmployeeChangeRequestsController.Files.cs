using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public partial class EmployeeChangeRequestsController
{
    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> RequestFile(int id,int detailId,[FromServices] IWebHostEnvironment environment,bool previous=false,bool preview=false)
    {
        var request=await _context.EmployeeChangeRequests.AsNoTracking().Include(r=>r.Details).SingleOrDefaultAsync(r=>r.RequestID==id);
        return request is null?NotFound():new EmployeeChangeFiles(environment).Result(this,request,detailId,previous,preview);
    }
}
