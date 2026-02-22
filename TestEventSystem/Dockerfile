FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Copy csproj and restore
COPY ["TestEventSystem.Worker/TestEventSystem.Worker.csproj", "TestEventSystem.Worker/"]
RUN dotnet restore "TestEventSystem.Worker/TestEventSystem.Worker.csproj"

# Copy everything else and build
COPY . .
WORKDIR "/src/TestEventSystem.Worker"
RUN dotnet publish "TestEventSystem.Worker.csproj" -c Release -o /app/publish /p:UseAppHost=false

# Runtime image
FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "TestEventSystem.Worker.dll"]
