FROM mcr.microsoft.com/dotnet/sdk:11.0.101 AS build
WORKDIR /src
COPY . .
RUN dotnet publish src/MySite.Web/MySite.Web.csproj -c Release -o /publish

FROM mcr.microsoft.com/dotnet/aspnet:11.0.1
WORKDIR /app
COPY --from=build /publish .
COPY content/site-content.json content/
USER app
ENTRYPOINT ["dotnet", "MySite.Web.dll"]
