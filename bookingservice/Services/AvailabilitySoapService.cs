
using System.ServiceModel;
using Grpc.Core;
using TicketCapacityService;

namespace BookingService.Services
{
    public class AvailabilitySoapService : IAvailabilitySoapService
    {
        private readonly TicketCapacity.TicketCapacityClient _client;

        public AvailabilitySoapService(
            TicketCapacity.TicketCapacityClient client)
        {
            _client = client;
        }

        public async Task<AvailabilitySoapResponse> GetAvailability(
            AvailabilitySoapRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.ResourceId))
            {
                throw new FaultException(
                    "Resource ID is required.");
            }

            try
            {
                var reply = await _client.GetAvailabilityAsync(
                    new ResourceRequest
                    {
                        ResourceId = request.ResourceId
                    });

                if (!reply.Success)
                {
                    throw new FaultException(
                        "Invalid resource ID: " + request.ResourceId);
                }

                return new AvailabilitySoapResponse
                {
                    ResourceId = reply.ResourceId,
                    AvailableCapacity = reply.AvailableCapacity,
                    Success = true,
                    Message = reply.Message
                };
            }
            catch (RpcException)
            {
                throw new FaultException(
                    "Ticket Capacity Service is unavailable.");
            }
        }
    }
}

