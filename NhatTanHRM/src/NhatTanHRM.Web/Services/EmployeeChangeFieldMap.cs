
namespace NhatTanHRM.Services
{
    public class EmployeeChangeFieldDefinition
    {
        public string FieldKey { get; set; } = string.Empty;

        // Tên bảng trong Database
        public string TableName { get; set; } = string.Empty;

        // Tên thuộc tính trong Model C#
        public string PropertyName { get; set; } = string.Empty;

        // Tên hiển thị trên giao diện
        public string DisplayName { get; set; } = string.Empty;

        // Kiểu dữ liệu
        public string DataType { get; set; } = string.Empty;
    }

    public static class EmployeeChangeFieldMap
    {
        public static readonly IReadOnlyDictionary<string, EmployeeChangeFieldDefinition> Fields
            = new Dictionary<string, EmployeeChangeFieldDefinition>
            {
                ["Profile.PermanentAddressSnapshot"] = new() { FieldKey = "Profile.PermanentAddressSnapshot", TableName = "EmployeeProfiles", PropertyName = "PermanentAddressSnapshot", DisplayName = "Địa chỉ thường trú đã xác nhận", DataType = "string" },
                ["Profile.TemporaryAddressSnapshot"] = new() { FieldKey = "Profile.TemporaryAddressSnapshot", TableName = "EmployeeProfiles", PropertyName = "TemporaryAddressSnapshot", DisplayName = "Địa chỉ tạm trú đã xác nhận", DataType = "string" },
                // =====================================
                // BẢNG EMPLOYEE
                // =====================================

                ["Employee.FirstName"] = new()
                {
                    FieldKey = "Employee.FirstName",
                    TableName = "Employees",
                    PropertyName = "FirstName",
                    DisplayName = "Họ",
                    DataType = "string"
                },

                ["Employee.LastName"] = new()
                {
                    FieldKey = "Employee.LastName",
                    TableName = "Employees",
                    PropertyName = "LastName",
                    DisplayName = "Tên",
                    DataType = "string"
                },

                ["Employee.Gender"] = new()
                {
                    FieldKey = "Employee.Gender",
                    TableName = "Employees",
                    PropertyName = "Gender",
                    DisplayName = "Giới tính",
                    DataType = "bool"
                },

                ["Employee.DateOfBirth"] = new()
                {
                    FieldKey = "Employee.DateOfBirth",
                    TableName = "Employees",
                    PropertyName = "DateOfBirth",
                    DisplayName = "Ngày sinh",
                    DataType = "DateTime"
                },

                ["Employee.Email"] = new()
                {
                    FieldKey = "Employee.Email",
                    TableName = "Employees",
                    PropertyName = "Email",
                    DisplayName = "Email",
                    DataType = "string"
                },

                ["Employee.PhoneNumber"] = new()
                {
                    FieldKey = "Employee.PhoneNumber",
                    TableName = "Employees",
                    PropertyName = "PhoneNumber",
                    DisplayName = "Số điện thoại",
                    DataType = "string"
                },

                // =====================================
                // BẢNG EMPLOYEEPROFILE
                // =====================================

                ["Profile.IdentityNumber"] = new()
                {
                    FieldKey = "Profile.IdentityNumber",
                    TableName = "EmployeeProfiles",
                    PropertyName = "IdentityNumber",
                    DisplayName = "Số CCCD/CMND",
                    DataType = "string"
                },

                ["Profile.IdentityIssueDate"] = new()
                {
                    FieldKey = "Profile.IdentityIssueDate",
                    TableName = "EmployeeProfiles",
                    PropertyName = "IdentityIssueDate",
                    DisplayName = "Ngày cấp CCCD/CMND",
                    DataType = "DateTime"
                },

                ["Profile.IdentityIssuePlace"] = new()
                {
                    FieldKey = "Profile.IdentityIssuePlace",
                    TableName = "EmployeeProfiles",
                    PropertyName = "IdentityIssuePlace",
                    DisplayName = "Nơi cấp CCCD/CMND",
                    DataType = "string"
                },

                ["Profile.Nationality"] = new()
                {
                    FieldKey = "Profile.Nationality",
                    TableName = "EmployeeProfiles",
                    PropertyName = "Nationality",
                    DisplayName = "Quốc tịch",
                    DataType = "string"
                },

                ["Profile.Ethnicity"] = new()
                {
                    FieldKey = "Profile.Ethnicity",
                    TableName = "EmployeeProfiles",
                    PropertyName = "Ethnicity",
                    DisplayName = "Dân tộc",
                    DataType = "string"
                },

                ["Profile.Religion"] = new()
                {
                    FieldKey = "Profile.Religion",
                    TableName = "EmployeeProfiles",
                    PropertyName = "Religion",
                    DisplayName = "Tôn giáo",
                    DataType = "string"
                },

                ["Profile.MaritalStatus"] = new()
                {
                    FieldKey = "Profile.MaritalStatus",
                    TableName = "EmployeeProfiles",
                    PropertyName = "MaritalStatus",
                    DisplayName = "Tình trạng hôn nhân",
                    DataType = "string"
                },

                ["Profile.PermanentProvinceCode"] = new()
                {
                    FieldKey = "Profile.PermanentProvinceCode",
                    TableName = "EmployeeProfiles",
                    PropertyName = "PermanentProvinceCode",
                    DisplayName = "Tỉnh/thành thường trú",
                    DataType = "string"
                },

                ["Profile.PermanentWardCode"] = new()
                {
                    FieldKey = "Profile.PermanentWardCode",
                    TableName = "EmployeeProfiles",
                    PropertyName = "PermanentWardCode",
                    DisplayName = "Phường/xã thường trú",
                    DataType = "string"
                },

                ["Profile.PermanentAddressDetail"] = new()
                {
                    FieldKey = "Profile.PermanentAddressDetail",
                    TableName = "EmployeeProfiles",
                    PropertyName = "PermanentAddressDetail",
                    DisplayName = "Địa chỉ thường trú chi tiết",
                    DataType = "string"
                },

                ["Profile.TemporaryProvinceCode"] = new()
                {
                    FieldKey = "Profile.TemporaryProvinceCode",
                    TableName = "EmployeeProfiles",
                    PropertyName = "TemporaryProvinceCode",
                    DisplayName = "Tỉnh/thành tạm trú",
                    DataType = "string"
                },

                ["Profile.TemporaryWardCode"] = new()
                {
                    FieldKey = "Profile.TemporaryWardCode",
                    TableName = "EmployeeProfiles",
                    PropertyName = "TemporaryWardCode",
                    DisplayName = "Phường/xã tạm trú",
                    DataType = "string"
                },

                ["Profile.TemporaryAddressDetail"] = new()
                {
                    FieldKey = "Profile.TemporaryAddressDetail",
                    TableName = "EmployeeProfiles",
                    PropertyName = "TemporaryAddressDetail",
                    DisplayName = "Địa chỉ tạm trú chi tiết",
                    DataType = "string"
                },

                ["Profile.AvatarPath"] = new()
                {
                    FieldKey = "Profile.AvatarPath",
                    TableName = "EmployeeProfiles",
                    PropertyName = "AvatarPath",
                    DisplayName = "Ảnh đại diện",
                    DataType = "string"
                }
            };

        // Kiểm tra FieldKey có được phép chỉnh sửa hay không
        public static bool IsAllowed(string fieldKey)
        {
            return Fields.ContainsKey(fieldKey);
        }
    }
}
