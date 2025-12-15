FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src
COPY ["CanTelemetry.Publisher.csproj", "./"]
RUN dotnet restore
COPY . .
RUN dotnet publish -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/runtime:9.0
WORKDIR /app
COPY --from=build /app/publish .
# can.json dosyasini volume olarak mount edecegiz veya kopyalayacagiz.
# Simdilik kod icinde ../can.json aramasi var ama Docker'da /app altinda bekleyebilir.
# Biz can.json'i compose ile mount edelim.

ENTRYPOINT ["dotnet", "CanTelemetry.Publisher.dll"]

