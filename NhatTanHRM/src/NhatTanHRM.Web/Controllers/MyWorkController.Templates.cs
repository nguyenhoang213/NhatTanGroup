using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NhatTanHRM.Models;
using NhatTanHRM.Models.ViewModels;
using NhatTanHRM.Services;

namespace NhatTanHRM.Controllers;
public sealed partial class MyWorkController
{
    private async Task<IActionResult> TemplateManager(int? workspaceId,int actor,string? keyword,bool pickSource,int? templateId,CancellationToken ct)
    {
        var shared=await HasPersonalPermission("PersonalWorkTasks.SharedView",actor,ct);
        var readable=WorkWorkspaceAccess.Readable(db,actor).Where(t=>t.WorkspaceId==null || shared);
        var model=new WorkTaskRepeatingPage{WorkspaceId=workspaceId,Section="templates",Keyword=keyword,PickSource=pickSource};
        ViewBag.CanCreateRepeat=await HasPersonalPermission("PersonalWorkTasks.Create",actor,ct);
        if(pickSource){
            if(ViewBag.CanCreateRepeat is not true)return Forbid();
            var source=readable.Where(t=>!workspaceId.HasValue || t.WorkspaceId==workspaceId);
            if(!string.IsNullOrWhiteSpace(keyword)){var term=keyword.Trim();source=source.Where(t=>t.Title.Contains(term)||t.Code.Contains(term));}
            model.Sources=await source.OrderByDescending(t=>t.Id).Take(30).Select(t=>new WorkTemplateSourceItem(t.Id,t.Title)).ToListAsync(ct);
            return PartialView("_TemplateManager",model);
        }
        var roots=readable.Select(t=>t.Id);
        var query=db.WorkTaskTemplates.AsNoTracking().Where(t=>roots.Contains(t.SourceTaskId) && (!workspaceId.HasValue || t.WorkspaceId==workspaceId));
        if(templateId.HasValue)query=query.Where(t=>t.Id==templateId);
        if(!string.IsNullOrWhiteSpace(keyword)){var term=keyword.Trim();query=query.Where(t=>t.Name.Contains(term));}
        var templates=await query.OrderByDescending(t=>t.Id).Take(30).ToListAsync(ct);
        var keys=templates.Select(t=>t.Id).ToArray();
        var versions=await db.WorkTaskTemplates.Where(t=>keys.Contains(t.Id)).SelectMany(t=>t.Versions.OrderByDescending(v=>v.Version).Take(templateId.HasValue?20:1)).AsNoTracking().ToListAsync(ct);
        var parsed=new Dictionary<long,WorkTaskBlueprint>();
        foreach(var v in versions){try{if(WorkTaskBlueprintPolicy.Hash(v.BlueprintJson)==v.ContentHash)parsed[v.Id]=WorkTaskBlueprintPolicy.Read(v.BlueprintJson);}catch(RequestRuleException){}}
        var sourceIds=parsed.Values.SelectMany(b=>b.Nodes.Select(n=>n.SourceTaskId)).Distinct().ToArray();
        var allowed=await readable.Where(t=>sourceIds.Contains(t.Id)).Select(t=>new{t.Id,t.WorkspaceId}).ToDictionaryAsync(t=>t.Id,t=>t.WorkspaceId,ct);
        var spaceIds=templates.Where(t=>t.WorkspaceId.HasValue).Select(t=>t.WorkspaceId!.Value).Distinct().ToArray();
        var spaces=await WorkWorkspaceAccess.Memberships(db,actor).Include(w=>w.Members).Include(w=>w.Settings).Where(w=>spaceIds.Contains(w.Id)).ToDictionaryAsync(w=>w.Id,ct);
        foreach(var t in templates){
            var visible=versions.Where(v=>v.TemplateId==t.Id && parsed.ContainsKey(v.Id)).Where(v=>{
                var b=parsed[v.Id];var source=t.WorkspaceId.HasValue?spaces.GetValueOrDefault(t.WorkspaceId.Value):null;
                return b.SourceWorkspaceId==t.WorkspaceId && b.Nodes.Single(n=>n.ParentKey==null).SourceTaskId==t.SourceTaskId && WorkTaskBlueprintPolicy.CanRead(b,actor,source) && b.Nodes.All(n=>allowed.TryGetValue(n.SourceTaskId,out var id) && id==b.SourceWorkspaceId);
            }).OrderByDescending(v=>v.Version).ToList();
            var current=visible.SingleOrDefault(v=>v.Version==t.CurrentVersion);if(current==null)continue;
            model.Templates.Add(new(t.Id,t.Name,t.CurrentVersion,t.IsArchived,Convert.ToBase64String(t.RowVersion),current.Id,t.OwnerUserId==UserId && t.OwnerEmployeeId==actor,t.SourceTaskId,visible.Select(v=>new WorkTemplateVersionItem(v.Id,v.Version,v.CreatedAtUtc)).ToList()));
        }
        return PartialView("_TemplateManager",model);
    }
}
