namespace BookingService.Models
{
    public class Booking
    {
        public int Id { get; set; }

        public string ResourceId { get; set; } = string.Empty;

        public int NumberOfSeats { get; set; }

        public string Status { get; set; } = "Active";
    }
}