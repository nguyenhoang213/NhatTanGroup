using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace NhatTanHRM.Models.ViewModels;

public sealed class CompanyDocumentForm
{
    public int Id { get; set; }
    [Range(1, int.MaxValue, ErrorMessage = "Chọn thư mục lưu tài liệu.")]
    [Display(Name = "Thư mục")] public int FolderId { get; set; }
    [Required(ErrorMessage = "Nhập tên tài liệu."), StringLength(240, ErrorMessage = "Tên tài liệu tối đa 240 ký tự.")]
    [Display(Name = "Tên tài liệu")] public string Title { get; set; } = "";
    [StringLength(80, ErrorMessage = "Số/ký hiệu tối đa 80 ký tự."), Display(Name = "Số / ký hiệu")] public string? DocumentCode { get; set; }
    [StringLength(4000, ErrorMessage = "Mô tả tối đa 4.000 ký tự."), Display(Name = "Mô tả")] public string? Description { get; set; }
    [Display(Name = "Ngày ban hành")] public DateOnly? IssuedOn { get; set; }
    [Display(Name = "Tệp tài liệu")] public IFormFile? File { get; set; }
    [StringLength(1000, ErrorMessage = "Ghi chú tối đa 1.000 ký tự."), Display(Name = "Ghi chú phiên bản")] public string? VersionNote { get; set; }
    public string? RowVersion { get; set; }
    public IReadOnlyList<SelectListItem> Folders { get; set; } = [];
}

public sealed class CompanyDocumentFolderForm
{
    public int Id { get; set; }
    [Required(ErrorMessage = "Nhập tên thư mục."), StringLength(120, ErrorMessage = "Tên thư mục tối đa 120 ký tự.")]
    [Display(Name = "Tên thư mục")] public string Name { get; set; } = "";
    [StringLength(1000, ErrorMessage = "Mô tả tối đa 1.000 ký tự."), Display(Name = "Mô tả")] public string? Description { get; set; }
    [Display(Name = "Chi nhánh")] public int? BranchId { get; set; }
    [Display(Name = "Phòng ban")] public int? DepartmentId { get; set; }
    public string? RowVersion { get; set; }
    public IReadOnlyList<SelectListItem> Branches { get; set; } = [];
    public IReadOnlyList<SelectListItem> Departments { get; set; } = [];
    public bool CanCompany { get; set; }
    public IReadOnlyList<int> DepartmentBranchIds { get; set; } = [];
}

public sealed record CompanyDocumentListRow(int Id, int FolderId, string FolderName, string Title, string? DocumentCode,
    bool IsArchived, DateTimeOffset UpdatedAt, int Version, string FileName, long Length);
public sealed record CompanyDocumentList(IReadOnlyList<CompanyDocumentListRow> Rows, IReadOnlyList<SelectListItem> Folders,
    PageInfo Paging, string? Keyword, int? FolderId, bool Archived, bool CanCreate, bool CanManageFolders)
{
    public int? BranchId { get; init; }
    public int? DepartmentId { get; init; }
    public string SelectionName { get; init; } = "Toàn bộ";
    public int NavigationTotal { get; init; }
    public IReadOnlyList<CompanyDocumentBranchNode> Branches { get; init; } = [];
}
public sealed record CompanyDocumentDepartmentNode(int Id, string Name, int Count);
public sealed record CompanyDocumentBranchNode(int Id, string Name, bool IsActive, int Count, IReadOnlyList<CompanyDocumentDepartmentNode> Departments);
public sealed record CompanyDocumentDetails(CompanyDocument Document, bool CanEdit, bool CanArchive, bool CanDownload);
public sealed record CompanyDocumentFolderList(IReadOnlyList<CompanyDocumentFolder> Folders, bool CanManage);
