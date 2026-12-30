FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

COPY src/Bloodrusher.Api/Bloodrusher.Api.csproj src/Bloodrusher.Api/
RUN dotnet restore src/Bloodrusher.Api/Bloodrusher.Api.csproj

COPY src/Bloodrusher.Api/ src/Bloodrusher.Api/
WORKDIR /src/src/Bloodrusher.Api
RUN dotnet publish Bloodrusher.Api.csproj --configuration Release --no-restore --output /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS runtime
WORKDIR /app
ENV ASPNETCORE_HTTP_PORTS=8080
EXPOSE 8080
COPY --from=build /app/publish .
USER $APP_UID
ENTRYPOINT ["dotnet", "Bloodrusher.Api.dll"]
