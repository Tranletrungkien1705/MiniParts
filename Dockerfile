FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
ENV DOTNET_PROCESSOR_COUNT=1 \
    DOTNET_GCServer=0 \
    DOTNET_CLI_DO_NOT_USE_MSBUILD_SERVER=1 \
    DOTNET_NOLOGO=1
COPY *.csproj ./
COPY Platform/VinaCore.Core/*.csproj ./Platform/VinaCore.Core/
RUN dotnet restore MiniParts.csproj
COPY . .
RUN dotnet publish MiniParts.csproj -c Release -o /app/publish -p:LangVersion=12.0 -p:UseAppHost=false -p:UseSharedCompilation=false -p:BuildInParallel=false -m:1 /nr:false

FROM mcr.microsoft.com/dotnet/aspnet:8.0
RUN apt-get update && apt-get install -y --no-install-recommends libfontconfig1 fonts-dejavu-core && rm -rf /var/lib/apt/lists/*
WORKDIR /app
COPY --from=build /app/publish ./
ENV DOTNET_PROCESSOR_COUNT=1 \
    DOTNET_GCServer=0 \
    DOTNET_GCHeapHardLimit=0x10000000 \
    DOTNET_TieredPGO=0 \
    DOTNET_hostBuilder__reloadConfigOnChange=false
EXPOSE 8080
ENTRYPOINT ["dotnet", "MiniParts.dll"]
