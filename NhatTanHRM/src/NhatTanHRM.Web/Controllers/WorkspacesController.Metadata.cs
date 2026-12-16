using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;

public sealed partial class WorkspacesController
{
    [HttpGet]
    public async Task<IActionResult> Metadata(int id,CancellationToken ct)
    {
        await Require("PersonalWorkTasks.View",ct);await Require("PersonalWorkTasks.SharedView",ct);
        var w=await Load(id,null,null,false,ct);var actor=await Actor(ct);
        var model=await WorkTaskMetadataService.Catalog(db,id,ct);model.WorkspaceName=w.Name;model.RowVersion=Convert.ToBase64String(w.RowVersion);
        ViewBag.MetadataPeople=await db.Employees.AsNoTracking().Where(e=>e.isActive && db.Users.Any(u=>u.EmployeeID==e.EmployeeID && u.isActive && (u.LockoutEnd==null || u.LockoutEnd<=DateTimeOffset.UtcNow)) && (e.EmployeeID==w.OwnerEmployeeId || db.WorkWorkspaceMembers.Any(m=>m.WorkspaceId==id && m.EmployeeId==e.EmployeeID && m.IsActive)))
            .Select(e=>new WorkEmployeeLookup(e.EmployeeID,e.EmployeeCode,e.LastName+" "+e.FirstName,null,null)).ToListAsync(ct);
        model.CanConfigure=!w.IsArchived && WorkWorkspaceAccess.CanManage(w,actor) && await permissions.AllowsAsync("PersonalWorkspaces.Configure",ct:ct);
        return View(model);
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMetadata(WorkspaceMetadataModel model,CancellationToken ct)
    {
        if(!ModelState.IsValid)return BadRequest("Thông tin tùy chỉnh không hợp lệ.");
        var w=await Load(model.WorkspaceId,model.RowVersion,"PersonalWorkspaces.Configure",false,ct);
        var before=Snapshot(w);WorkTaskMetadataPolicy.Appearance(model.Name,model.Color);model.Name=model.Name.Trim();
        object? old=null;object after;
        switch(model.Kind){
            case "status":{
                var item=model.Id==0?new WorkWorkspaceStatus{WorkspaceId=w.Id}:await db.WorkWorkspaceStatuses.SingleOrDefaultAsync(x=>x.Id==model.Id && x.WorkspaceId==w.Id,ct)??throw new RequestRuleException("Không tìm thấy trạng thái.");
                if(await db.WorkWorkspaceStatuses.AnyAsync(x=>x.WorkspaceId==w.Id && x.Id!=item.Id && x.Name==model.Name,ct))return BadRequest("Tên trạng thái đã tồn tại.");
                WorkTaskMetadataPolicy.Mapping(item.Status,model.Status,item.Id!=0);old=new{item.Name,item.Color,item.SortOrder,item.IsArchived,item.Status};
                item.Name=model.Name;item.Color=model.Color;item.Status=model.Status;item.SortOrder=model.SortOrder;item.IsArchived=model.IsArchived;
                if(item.Id==0)db.WorkWorkspaceStatuses.Add(item);after=new{Kind=model.Kind,item.Name,item.Color,item.SortOrder,item.Status,item.IsArchived};break;}
            case "priority":{
                if(!Enum.IsDefined(model.Priority))return BadRequest("Ưu tiên không hợp lệ.");
                var item=await db.WorkWorkspacePriorities.SingleOrDefaultAsync(x=>x.WorkspaceId==w.Id && x.Priority==model.Priority,ct);
                if(item==null){item=new(){WorkspaceId=w.Id,Priority=model.Priority};db.WorkWorkspacePriorities.Add(item);}old=new{item.Name,item.Color};item.Name=model.Name;item.Color=model.Color;after=new{Kind=model.Kind,item.Priority,item.Name,item.Color};break;}
            case "label":{
                var item=model.Id==0?new WorkWorkspaceLabel{WorkspaceId=w.Id}:await db.WorkWorkspaceLabels.SingleOrDefaultAsync(x=>x.Id==model.Id && x.WorkspaceId==w.Id,ct)??throw new RequestRuleException("Không tìm thấy nhãn.");
                if(await db.WorkWorkspaceLabels.AnyAsync(x=>x.WorkspaceId==w.Id && x.Id!=item.Id && x.Name==model.Name,ct))return BadRequest("Tên nhãn đã tồn tại.");
                old=new{item.Name,item.Color,item.IsArchived};item.Name=model.Name;item.Color=model.Color;item.IsArchived=model.IsArchived;if(item.Id==0)db.WorkWorkspaceLabels.Add(item);after=new{Kind=model.Kind,item.Name,item.Color,item.IsArchived};break;}
            case "field":{
                var item=model.Id==0?new WorkCustomFieldDefinition{WorkspaceId=w.Id,Type=model.Type}:await db.WorkCustomFieldDefinitions.Include(x=>x.Options).SingleOrDefaultAsync(x=>x.Id==model.Id && x.WorkspaceId==w.Id,ct)??throw new RequestRuleException("Không tìm thấy trường.");
                if(!Enum.IsDefined(model.Type)||item.Type!=model.Type)return BadRequest("Không đổi kiểu trường đã tạo. Lưu trữ và tạo trường mới để giữ giá trị cũ.");
                if(await db.WorkCustomFieldDefinitions.AnyAsync(x=>x.WorkspaceId==w.Id && x.Id!=item.Id && x.Name==model.Name,ct))return BadRequest("Tên trường đã tồn tại.");
                if(item.Id==0 && await db.WorkCustomFieldDefinitions.CountAsync(x=>x.WorkspaceId==w.Id,ct)>=100)return BadRequest("Tối đa 100 trường trong không gian.");
                old=new{item.Name,item.DefaultValue,item.IsRequired,item.ShowInTable,item.AllowFilter,item.SortOrder,item.IsArchived,item.Version};
                if(!string.IsNullOrWhiteSpace(model.DefaultValue)){
                    var value=WorkTaskMetadataPolicy.Parse(item,model.DefaultValue);await WorkTaskMetadataService.EmployeeValue(db,new(){WorkspaceId=w.Id},value,ct);
                }
                item.Name=model.Name;item.DefaultValue=model.DefaultValue?.Trim();item.IsRequired=model.IsRequired;item.ShowInTable=model.ShowInTable;item.AllowFilter=model.AllowFilter;item.SortOrder=model.SortOrder;item.IsArchived=model.IsArchived;
                if(item.Id==0)db.WorkCustomFieldDefinitions.Add(item);else item.Version++;
                after=new{Kind=model.Kind,item.Name,item.Type,item.DefaultValue,item.IsRequired,item.ShowInTable,item.AllowFilter,item.SortOrder,item.IsArchived,item.Version};break;}
            case "option":{
                var field=await db.WorkCustomFieldDefinitions.Include(f=>f.Options).SingleOrDefaultAsync(f=>f.Id==model.FieldId && f.WorkspaceId==w.Id && !f.IsArchived,ct);
                if(field==null || field.Type is not (WorkCustomFieldType.SingleSelect or WorkCustomFieldType.MultiSelect))return BadRequest("Trường lựa chọn không hợp lệ.");
                if(field.Options.Any(o=>o.Id!=model.Id && o.Name==model.Name))return BadRequest("Tên lựa chọn đã tồn tại.");
                var item=model.Id==0?new WorkCustomFieldOption{FieldId=field.Id}:field.Options.SingleOrDefault(o=>o.Id==model.Id)??throw new RequestRuleException("Không tìm thấy lựa chọn.");
                if(item.Id==0 && field.Options.Count>=100)return BadRequest("Tối đa 100 lựa chọn.");
                if(model.IsArchived && !string.IsNullOrWhiteSpace(field.DefaultValue) && (field.DefaultValue.Split(',').Select(x=>x.Trim()).Contains(item.Id.ToString())))return BadRequest("Đổi giá trị mặc định trước khi lưu trữ lựa chọn.");
                old=new{item.Name,item.SortOrder,item.IsArchived};item.Name=model.Name;item.SortOrder=model.SortOrder;item.IsArchived=model.IsArchived;if(item.Id==0)db.WorkCustomFieldOptions.Add(item);field.Version++;
                after=new{Kind=model.Kind,FieldId=field.Id,item.Name,item.SortOrder,item.IsArchived};break;}
            default:return BadRequest("Loại tùy chỉnh không hợp lệ.");
        }
        await Save(w,"MetadataConfigured",before,ct,new{Before=old,After=after});
        return RedirectToAction(nameof(Metadata),new{id=w.Id});
    }
}
