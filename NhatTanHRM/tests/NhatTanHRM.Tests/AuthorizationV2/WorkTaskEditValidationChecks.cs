using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using NhatTanHRM.Models.ViewModels;

namespace NhatTanHRM.Tests.AuthorizationV2;

internal static class WorkTaskEditValidationChecks
{
    public static void Run(Action<string,bool> check)
    {
        var services=new ServiceCollection();services.AddLogging();services.AddControllersWithViews();
        using var provider=services.BuildServiceProvider();
        var metadata=provider.GetRequiredService<IModelMetadataProvider>();
        check("Personal edit workspace version is not implicitly required by MVC",!metadata.GetMetadataForProperty(typeof(WorkTaskEditModel),nameof(WorkTaskEditModel.WorkspaceVersion)).IsRequired);
        check("Task row version remains required by MVC",metadata.GetMetadataForProperty(typeof(WorkTaskEditModel),nameof(WorkTaskEditModel.RowVersion)).IsRequired);
        var validator=provider.GetRequiredService<IObjectModelValidator>();
        ModelStateDictionary Validate(object model){
            var context=new ActionContext(new DefaultHttpContext{RequestServices=provider},new RouteData(),new ActionDescriptor(),new ModelStateDictionary());
            validator.Validate(context,null,"",model);return context.ModelState;
        }
        WorkTaskEditModel Model()=>new(){Id=1,Title="Công việc",AssignedToEmployeeId=1,RowVersion="AQ==",Space="personal"};
        check("MVC accepts personal task edit without workspace version",Validate(Model()).IsValid);
        var shared=Model();shared.WorkspaceId=1;shared.Space="shared";
        var missing=Validate(shared);
        check("MVC rejects missing shared workspace version in Vietnamese",!missing.IsValid && missing[nameof(WorkTaskEditModel.WorkspaceVersion)]!.Errors.Any(e=>e.ErrorMessage.Contains("không gian chung")));
        shared.WorkspaceVersion="AQ==";check("MVC accepts supplied shared workspace version",Validate(shared).IsValid);
        var stale=Model();stale.RowVersion="";check("Personal task still rejects absent task concurrency token",!Validate(stale).IsValid);
        // MVC binds an empty hidden input to null before object validation.
        var news = new NewsArticleForm { Title="Bản tin mới",Body="Nội dung",RowVersion=null! };
        check("MVC accepts new news draft without an existing row version",Validate(news).IsValid);
        news.Id=1;
        var missingNewsVersion=Validate(news);
        check("MVC requires a Vietnamese concurrency error when editing existing news",!missingNewsVersion.IsValid && missingNewsVersion[nameof(NewsArticleForm.RowVersion)]!.Errors.Any(e=>e.ErrorMessage.Contains("tải lại")));
        news.RowVersion="AQ==";
        check("MVC accepts existing news draft with a row version",Validate(news).IsValid);
        var component = new PayrollComponentForm { Code="RAM_COMPONENT",Name="Thành phần lương",RowVersion=null };
        check("MVC permits new salary component without an existing token",Validate(component).IsValid);
        component.Id=1;
        check("MVC rejects editing a salary component without a token",!Validate(component).IsValid);
        component.RowVersion="AQ==";
        check("MVC permits salary component edit with a token",Validate(component).IsValid);
        var template = new PayrollTemplateForm { Code="RAM_TEMPLATE",Name="Mẫu lương",EffectiveFrom=new(2026,12,8),RowVersion=null };
        check("MVC permits new salary template without an existing token",Validate(template).IsValid);
        template.Id=1;
        check("MVC rejects editing a salary template without a token",!Validate(template).IsValid);
        template.RowVersion="AQ==";
        check("MVC permits salary template edit with a token",Validate(template).IsValid);
    }
}
