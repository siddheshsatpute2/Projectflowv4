FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src

# Restore first so NuGet layers are cached when only source changes.
COPY ProjectFlow.Api/ProjectFlow.Api.csproj ProjectFlow.Api/
COPY ProjectFlow.Infrastructure/ProjectFlow.Infrastructure.csproj ProjectFlow.Infrastructure/
RUN dotnet restore ProjectFlow.Api/ProjectFlow.Api.csproj

COPY . .
RUN dotnet publish ProjectFlow.Api/ProjectFlow.Api.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
RUN mkdir -p /app/uploads && chown -R $APP_UID:$APP_UID /app
USER $APP_UID
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "ProjectFlow.Api.dll"]
