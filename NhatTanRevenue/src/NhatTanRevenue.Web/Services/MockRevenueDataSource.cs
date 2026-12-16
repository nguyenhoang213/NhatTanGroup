using NhatTanRevenue.Web.Models;
namespace NhatTanRevenue.Web.Services;

public interface IRevenueDataSource
{
    DateOnly Today { get; }
    DateOnly HistoryStart { get; }
    IReadOnlyList<HotelDto> Hotels { get; }
    IReadOnlyList<TransactionDto> Transactions { get; }
    IReadOnlyList<DailyDto> Days { get; }
    IReadOnlyList<DailyRentalTypeDto> RentalDays { get; }
    IReadOnlyList<DailyRoomTypeDto> RoomTypeDays { get; }
    IReadOnlyList<TargetDto> Targets { get; }
    IReadOnlyList<RoomDto> Rooms { get; }
    IReadOnlyList<SyncLogDto> Logs { get; }
    HotelDto SaveHotel(HotelDto hotel);
    void SetTarget(string hotelId, int year, int month, decimal amount);
    IReadOnlyList<SyncLogDto> SimulateSync(string[] hotels);
}

public sealed class MockRevenueDataSource : IRevenueDataSource
{
    private readonly object gate = new();
    private readonly List<HotelDto> hotels = [];
    private readonly List<DailyDto> days = [];
    private readonly List<DailyRentalTypeDto> rentalDays = [];
    private readonly List<DailyRoomTypeDto> roomTypeDays = [];
    private readonly List<TransactionDto> transactions = [];
    private readonly List<TargetDto> targets = [];
    private readonly List<RoomDto> rooms = [];
    private readonly List<SyncLogDto> logs = [];
    public DateOnly Today { get; } = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTimeOffset.UtcNow, "SE Asia Standard Time").DateTime);
    public DateOnly HistoryStart => new(Today.Year - 2, 1, 1);
    public IReadOnlyList<HotelDto> Hotels { get { lock(gate) return hotels.ToArray(); } }
    public IReadOnlyList<DailyDto> Days { get { lock(gate) return days.ToArray(); } }
    public IReadOnlyList<DailyRentalTypeDto> RentalDays => rentalDays;
    public IReadOnlyList<DailyRoomTypeDto> RoomTypeDays => roomTypeDays;
    public IReadOnlyList<TargetDto> Targets { get { lock(gate) return targets.ToArray(); } }
    public IReadOnlyList<TransactionDto> Transactions => transactions;
    public IReadOnlyList<RoomDto> Rooms => rooms;
    public IReadOnlyList<SyncLogDto> Logs { get { lock(gate) return logs.ToArray(); } }
    public MockRevenueDataSource()
    {
        string[] districts = ["Tân Bình", "Phú Nhuận", "Bình Thạnh", "Gò Vấp", "Quận 1", "Quận 3", "Quận 7", "Thủ Đức", "Bình Tân"];
        string[] statuses = ["Sẵn sàng", "Đang có khách", "Khách ra ngoài", "Phòng bẩn", "Đang dọn", "Đang sửa chữa"];
        var random = new Random(26122026);
        for (int i = 1; i <= 9; i++)
        {
            var hotel = new HotelDto($"NT{i:00}", $"Nhật Tân {i:00}", $"{18 + i * 12} Đường mô phỏng, {districts[i - 1]}, TP. Hồ Chí Minh", 24 + i * 4, null);
            hotels.Add(hotel);
            for (var targetDate = HistoryStart; targetDate <= new DateOnly(Today.Year,12,31); targetDate = targetDate.AddDays(1))
                targets.Add(new(hotel.Id,targetDate,hotel.Rooms * (410000 + i * 12000) * .81m));
            for (var date = HistoryStart; date <= Today; date = date.AddDays(1))
            {
                var season = Math.Sin(date.DayOfYear / 365d * Math.PI * 2) * .07;
                var occupancy = Math.Clamp(.58 + i * .019 + season + (date.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday ? .14 : 0) + random.NextDouble() * .14, .2, .97);
                int sold = (int)(hotel.Rooms * occupancy);
                decimal roomRevenue = sold * (310000 + i * 18000 + random.Next(0, 50) * 1000) * (1 + (date.Year - HistoryStart.Year) * .04m);
                decimal serviceRevenue = decimal.Round(roomRevenue * (.08m + (decimal)random.NextDouble() * .09m));
                int rentals = sold + random.Next(2, 12);
                days.Add(new(hotel.Id, date, hotel.Rooms, sold, rentals));
                int hourly = rentals * (40 + date.Day % 9) / 100;
                int overnight = rentals * (33 + i % 4) / 100;
                rentalDays.Add(new(hotel.Id, date, hourly, overnight, rentals - hourly - overnight));
                string[] types = ["Standard","Superior","Deluxe"];
                for(int type=0;type<3;type++) roomTypeDays.Add(new(hotel.Id,date,types[type],hotel.Rooms/3+(type<hotel.Rooms%3?1:0),sold/3+(type<sold%3?1:0),rentals/3+(type<rentals%3?1:0)));
                decimal allocatedRoom = 0, allocatedService = 0;
                for (int n = 0; n < 6; n++)
                {
                    decimal room = n == 5 ? roomRevenue - allocatedRoom : decimal.Round(roomRevenue * (n < 3 ? .21m : .123m));
                    decimal service = n == 5 ? serviceRevenue - allocatedService : decimal.Round(serviceRevenue / 6);
                    allocatedRoom += room; allocatedService += service;
                    var rental = new[] { "Theo giờ", "Qua đêm", "Theo ngày" }[n % 3];
                    var channel = new[] { "Trực tiếp", "Booking.com", "Agoda", "Điện thoại", "Website", "Đối tác" }[n];
                    var roomType = new[] { "Standard", "Superior", "Deluxe" }[n % 3];
                    transactions.Add(new($"{hotel.Id}-{date:yyyyMMdd}-{n}-R", hotel.Id, date, "Phòng", rental, channel, roomType, room));
                    transactions.Add(new($"{hotel.Id}-{date:yyyyMMdd}-{n}-S", hotel.Id, date, "Dịch vụ", rental, channel, roomType, service));
                }
            }
            var today = days.Last();
            for (int r = 0; r < hotel.Rooms; r++)
            {
                var status = r < today.Sold ? (r % 7 == 0 ? statuses[2] : statuses[1]) : statuses[(r - today.Sold) % 5 == 0 ? 5 : (r - today.Sold) % 4 == 0 ? 4 : (r - today.Sold) % 3 == 0 ? 3 : 0];
                rooms.Add(new(hotel.Id, $"{r / 10 + 1}{r % 10 + 1:00}", r / 10 + 1, new[] { "Standard", "Superior", "Deluxe" }[r % 3], status, Today.ToDateTime(new TimeOnly(9, r % 60))));
            }
            logs.Add(new(Today.ToDateTime(new TimeOnly(9, 30)), hotel.Id, 12, 0, "Sinh dữ liệu mô phỏng — không gọi API"));
        }
    }
    public HotelDto SaveHotel(HotelDto hotel)
    {
        lock(gate)
        {
            int index = hotels.FindIndex(h => h.Id == hotel.Id);
            if(index < 0) hotels.Add(hotel); else {
                if (hotels[index].Rooms != hotel.Rooms) throw new ArgumentException("Không thay đổi số phòng cơ sở đã có dữ liệu lịch sử trong bản mô phỏng.");
                hotels[index] = hotel;
            }
            return hotel;
        }
    }
    public void SetTarget(string hotelId, int year, int month, decimal amount)
    {
        lock(gate) for(int i = 0; i < targets.Count; i++) if(targets[i].HotelId == hotelId && targets[i].Date.Year == year && targets[i].Date.Month == month)
            targets[i] = targets[i] with { Amount = amount / DateTime.DaysInMonth(year, month) };
    }
    public IReadOnlyList<SyncLogDto> SimulateSync(string[] selected)
    {
        lock(gate) foreach(var h in hotels.Where(h => selected.Length == 0 || selected.Contains(h.Id)))
            logs.Insert(0, new(DateTime.Now, h.Id, 0, 0, "Mô phỏng hoàn tất — không có API; không nhập bản ghi mới"));
        return Logs;
    }
}
