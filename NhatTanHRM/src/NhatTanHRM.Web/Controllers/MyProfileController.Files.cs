using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public partial class MyProfileController
{
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveAvatar(CancellationToken ct)
    {
        var employeeId=await GetCurrentEmployeeID();
        if(employeeId is null)return NotFound();
        var employee=await _context.Employees.Include(e=>e.Profile).SingleOrDefaultAsync(e=>e.EmployeeID==employeeId,ct);
        if(employee is null)return NotFound();
        if(employee.Profile is {AvatarPath:not null} profile)
        {
            profile.AvatarPath=null;
            await _context.SaveChangesAsync(ct);
        }
        TempData["Success"]="Đã gỡ ảnh đại diện khỏi hồ sơ.";
        return RedirectToAction(nameof(Index));
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateAvatar(IFormFile? avatar,CancellationToken ct)
    {
        var employeeId=await GetCurrentEmployeeID();
        if(employeeId is null)return NotFound();
        var employee=await _context.Employees.Include(e=>e.Profile).SingleOrDefaultAsync(e=>e.EmployeeID==employeeId,ct);
        if(employee is null)return NotFound();
        var created=new List<string>();
        try
        {
            if(avatar is null)throw new RequestRuleException("Chọn ảnh đại diện cần cập nhật.");
            var path=await new EmployeeChangeFiles(_environment).SaveAsync(avatar,employee.EmployeeID,true,created,ct,pending:false);
            employee.Profile??=new NhatTanHRM.Models.EmployeeProfile {EmployeeID=employee.EmployeeID};
            employee.Profile.AvatarPath=path;
            await _context.SaveChangesAsync(ct);
            if(Request.Headers.Accept.Any(value=>value?.Contains("application/json",StringComparison.OrdinalIgnoreCase)==true))
                return Ok(new {avatarUrl=path,message="Đã cập nhật ảnh đại diện."});
            TempData["Success"]="Đã cập nhật ảnh đại diện.";
        }
        catch(Exception error)
        {
            foreach(var path in created)System.IO.File.Delete(path);
            if(error is not RequestRuleException)throw;
            if(Request.Headers.Accept.Any(value=>value?.Contains("application/json",StringComparison.OrdinalIgnoreCase)==true))
                return BadRequest(new {message=error.Message});
            TempData["Error"]=error.Message;
        }
        return RedirectToAction(nameof(Index));
    }
    [HttpGet,ResponseCache(NoStore=true,Location=ResponseCacheLocation.None)]
    public async Task<IActionResult> RequestFile(int id,int detailId,bool previous=false,bool preview=false)
    {
        var employeeId=await GetCurrentEmployeeID();
        if(employeeId is null)return NotFound();
        var request=await _context.EmployeeChangeRequests.AsNoTracking().Include(r=>r.Details)
            .SingleOrDefaultAsync(r=>r.RequestID==id&&r.EmployeeID==employeeId);
        return request is null?NotFound():new EmployeeChangeFiles(_environment).Result(this,request,detailId,previous,preview);
    }
}
