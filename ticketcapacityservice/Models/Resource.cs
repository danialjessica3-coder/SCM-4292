namespace TicketCapacityService.Models
{
    public class Resource
    {
        public string Id { get; set; } = string.Empty;

        public string Name { get; set; } = string.Empty;

        public int Capacity { get; set; }

        public int AvailableCapacity { get; set; }
    }
}