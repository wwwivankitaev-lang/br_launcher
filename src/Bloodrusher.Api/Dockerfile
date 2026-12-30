# Build stage
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["src/Bloodrusher.Api/Bloodrusher.Api.csproj", "src/Bloodrusher.Api/"]
RUN dotnet restore "src/Bloodrusher.Api/Bloodrusher.Api.csproj"
COPY . .
RUN dotnet publish "src/Bloodrusher.Api/Bloodrusher.Api.csproj" -c Release -o /app/publish --no-restore

# Runtime stage: non-root user, minimal ASP.NET runtime
FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS final
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Bloodrusher.Api.dll"]
