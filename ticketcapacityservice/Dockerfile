FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore ticketcapacityservice/TicketCapacityService.csproj
RUN dotnet publish ticketcapacityservice/TicketCapacityService.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 5267
ENTRYPOINT ["dotnet", "TicketCapacityService.dll"]
