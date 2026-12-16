using Microsoft.AspNetCore.Identity;

namespace NhatTanHRM.Models
{
    public class ApplicationUser : IdentityUser
    {
        public int? EmployeeID { get; set; }
        public bool isActive { get; set; } = true;
        public DateTime CreateAt { get; set; } = DateTime.Now;
        public virtual Employee? Employee { get; set; }
    }
}
