FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet restore bookingservice/BookingService.csproj
RUN dotnet publish bookingservice/BookingService.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app/publish .
EXPOSE 5040
ENTRYPOINT ["dotnet", "BookingService.dll"]
