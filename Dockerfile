FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore dependencies first for better layer caching
COPY frontend/MerryChristmasTree.Web.csproj frontend/
COPY backend/MerryChristmasTree.Web.Backend.Api/MerryChristmasTree.Web.Backend.Api.csproj backend/MerryChristmasTree.Web.Backend.Api/
RUN dotnet restore backend/MerryChristmasTree.Web.Backend.Api/MerryChristmasTree.Web.Backend.Api.csproj

# Copy source and publish backend
COPY frontend/ frontend/
COPY backend/ backend/
RUN dotnet publish backend/MerryChristmasTree.Web.Backend.Api/MerryChristmasTree.Web.Backend.Api.csproj \
    -c Release \
    -o /app/publish \
    --no-restore

# Publish standalone Blazor WASM frontend so wwwroot/index.html has processed
# importmap and fingerprinted _framework script tags (missing when published via host project)
RUN dotnet publish frontend/MerryChristmasTree.Web.csproj \
    -c Release \
    -o /app/frontend_publish \
    --no-restore && \
    rm -rf /app/publish/wwwroot && \
    cp -r /app/frontend_publish/wwwroot /app/publish/wwwroot

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app

COPY --from=build /app/publish .

ENV ASPNETCORE_URLS=http://+:8080
ENV ASPNETCORE_ENVIRONMENT=Production
EXPOSE 8080

ENTRYPOINT ["dotnet", "MerryChristmasTree.Web.Backend.Api.dll"]
