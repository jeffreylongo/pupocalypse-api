# Render does not have a native .NET runtime; use Docker on the Free plan.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Pupocalypse.Api/Pupocalypse.Api.csproj Pupocalypse.Api/
RUN dotnet restore Pupocalypse.Api/Pupocalypse.Api.csproj
COPY Pupocalypse.Api/ Pupocalypse.Api/
RUN dotnet publish Pupocalypse.Api/Pupocalypse.Api.csproj -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
# Program.cs already binds to the PORT env var Render injects.
EXPOSE 8080
ENTRYPOINT ["dotnet", "Pupocalypse.Api.dll"]
