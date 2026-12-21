
using System.ServiceModel;

namespace BookingService.Services
{
    [ServiceContract(Namespace = "http://scm4292.example.com/soap")]
    public interface IAvailabilitySoapService
    {
        [OperationContract]
        Task<AvailabilitySoapResponse> GetAvailability(
            AvailabilitySoapRequest request);
    }

    public class AvailabilitySoapRequest
    {
        public string ResourceId { get; set; } = string.Empty;
    }

    public class AvailabilitySoapResponse
    {
        public string ResourceId { get; set; } = string.Empty;
        public int AvailableCapacity { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}
