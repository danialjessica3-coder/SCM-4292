using Grpc.Core;
using TicketCapacityService.Models;

namespace TicketCapacityService.Services
{
    public class TicketCapacityGrpcService : TicketCapacity.TicketCapacityBase
    {
        private readonly List<Resource> _resources;

        public TicketCapacityGrpcService(List<Resource> resources)
        {
            _resources = resources;
        }

        public override Task<AvailabilityReply> GetAvailability(
            ResourceRequest request, ServerCallContext context)
        {
            var resource = _resources.FirstOrDefault(r => r.Id == request.ResourceId);

            if (resource == null)
            {
                return Task.FromResult(new AvailabilityReply
                {
                    ResourceId = request.ResourceId,
                    Success = false,
                    Message = "Resource not found"
                });
            }

            return Task.FromResult(new AvailabilityReply
            {
                ResourceId = resource.Id,
                AvailableCapacity = resource.AvailableCapacity,
                Success = true,
                Message = "Availability retrieved"
            });
        }

        public override Task<AvailabilityReply> ReserveSeats(
            SeatRequest request, ServerCallContext context)
        {
            var resource = _resources.FirstOrDefault(r => r.Id == request.ResourceId);

            if (resource == null || request.NumberOfSeats <= 0 ||
                request.NumberOfSeats > resource.AvailableCapacity)
            {
                return Task.FromResult(new AvailabilityReply
                {
                    ResourceId = request.ResourceId,
                    Success = false,
                    Message = "Invalid request or insufficient capacity"
                });
            }

            resource.AvailableCapacity -= request.NumberOfSeats;

            return Task.FromResult(new AvailabilityReply
            {
                ResourceId = resource.Id,
                AvailableCapacity = resource.AvailableCapacity,
                Success = true,
                Message = "Seats reserved successfully"
            });
        }

        public override Task<AvailabilityReply> ReleaseSeats(
            SeatRequest request, ServerCallContext context)
        {
            var resource = _resources.FirstOrDefault(r => r.Id == request.ResourceId);

            if (resource == null || request.NumberOfSeats <= 0 ||
                resource.AvailableCapacity + request.NumberOfSeats > resource.Capacity)
            {
                return Task.FromResult(new AvailabilityReply
                {
                    ResourceId = request.ResourceId,
                    Success = false,
                    Message = "Invalid release request"
                });
            }

            resource.AvailableCapacity += request.NumberOfSeats;

            return Task.FromResult(new AvailabilityReply
            {
                ResourceId = resource.Id,
                AvailableCapacity = resource.AvailableCapacity,
                Success = true,
                Message = "Seats released successfully"
            });
        }
    }
}