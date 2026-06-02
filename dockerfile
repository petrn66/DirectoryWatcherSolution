FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS base
WORKDIR /app
EXPOSE 8080

FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY ["src/DirectoryWatcher/DirectoryWatcher.csproj", "src/DirectoryWatcher/"]
RUN dotnet restore "src/DirectoryWatcher/DirectoryWatcher.csproj"
COPY . .
WORKDIR "/src/src/DirectoryWatcher"
RUN dotnet build -c Release -o /app/build

FROM build AS publish
RUN dotnet publish -c Release -o /app/publish --no-restore

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# Data adresář pro snapshoty
RUN mkdir -p /app/data && chmod 755 /app/data

ENV ASPNETCORE_URLS=http://+:8080
ENV SnapshotSettings__DataDirectory=/app/data

ENTRYPOINT ["dotnet", "DirectoryWatcher.dll"]