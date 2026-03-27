FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build
WORKDIR /src

COPY AnalysisAggregator.csproj ./
RUN dotnet restore AnalysisAggregator.csproj

COPY . ./
RUN dotnet publish AnalysisAggregator.csproj -c Release -o /app/publish /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/runtime:9.0 AS final
WORKDIR /app
COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "AnalysisAggregator.dll"]
