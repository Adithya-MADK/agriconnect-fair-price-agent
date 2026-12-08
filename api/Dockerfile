FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY src/FairPrice.Api/FairPrice.Api.csproj FairPrice.Api/
RUN dotnet restore FairPrice.Api/FairPrice.Api.csproj
COPY src/FairPrice.Api/ FairPrice.Api/
RUN dotnet publish FairPrice.Api/FairPrice.Api.csproj -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "FairPrice.Api.dll"]
