namespace NhatTanWebsite.Services;
public static class Ui
{
    private static readonly Dictionary<string,string> English=new()
    {
        ["Tìm kiếm"]="Search",["Nhập từ khóa…"]="Search…",["Danh mục"]="Category",["Tất cả"]="All",["Địa điểm"]="Location",["Lĩnh vực"]="Sector",["Bộ phận"]="Department",["Thương hiệu"]="Brand",
        ["Họ và tên"]="Full name",["Email"]="Email",["Điện thoại"]="Phone",["Nội dung"]="Message",["CV (PDF, tối đa 5 MB)"]="CV (PDF, up to 5 MB)",
        ["Tôi đồng ý để Nhật Tân Group xử lý thông tin nhằm phản hồi liên hệ / ứng tuyển."]="I consent to Nhat Tan Group processing my information to respond to this inquiry or application.",
        ["Gửi hồ sơ"]="Send application",["Gửi liên hệ"]="Send message",["Thông tin & tiện ích"]="Information & amenities",["Đặt phòng / Liên hệ"]="Book / Contact",["Chia sẻ"]="Share",["Sao chép liên kết"]="Copy link",
        ["Bài viết liên quan"]="Related stories",["Thương hiệu trong lĩnh vực"]="Brands in this sector",["Hạn nhận hồ sơ:"]="Application deadline:",["Ứng tuyển trực tuyến"]="Apply online",["Vị trí đã kết thúc nhận hồ sơ."]="Applications for this position are closed.",
        ["Để lại lời nhắn"]="Leave us a message",["Hệ thống cơ sở"]="Our locations",["Mở menu"]="Open menu",["Đóng menu"]="Close menu",["Trang chưa có bản dịch"]="Translation not yet available",
        ["Trang chủ"]="Home",["Giới thiệu"]="About us",["Trang nội dung"]="Pages",["Lĩnh vực hoạt động"]="Our expertise",["Thương hiệu thành viên"]="Our brands",["Tin tức"]="News",["Tuyển dụng"]="Careers",["Liên hệ"]="Contact",["Chờ hình ảnh chính thức"]="Official image to be supplied",["Chính sách bảo mật"]="Privacy policy",["Khách sạn"]="Hotels",["Nhà hàng"]="Restaurants",["Cafe"]="Cafés",
        ["Vui lòng nhập họ tên."]="Please enter your full name.",["Vui lòng nhập email."]="Please enter your email.",["Email không hợp lệ."]="Please enter a valid email.",["Vui lòng nhập nội dung."]="Please enter your message.",["Vui lòng đồng ý xử lý thông tin liên hệ."]="Please consent to processing your information.",["Vui lòng chọn CV định dạng PDF."]="Please upload your CV as a PDF.",["CV phải là PDF, tối đa 5 MB."]="Your CV must be a PDF of up to 5 MB.",["Tệp PDF không hợp lệ."]="Invalid PDF file."
    };
    public static string T(string language,string value)=>language=="en"?English.GetValueOrDefault(value,value):value;
}
