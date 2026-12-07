FROM mcr.microsoft.com/dotnet/sdk:9.0-noble AS build
WORKDIR /src
COPY . .
RUN dotnet publish Host/Host.csproj -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:9.0-noble
RUN apt-get update \
    && apt-get install -y --no-install-recommends ca-certificates wget \
    && wget -q https://packages.microsoft.com/config/ubuntu/24.04/packages-microsoft-prod.deb -O /tmp/packages-microsoft-prod.deb \
    && dpkg -i /tmp/packages-microsoft-prod.deb \
    && rm /tmp/packages-microsoft-prod.deb \
    && apt-get update \
    && apt-get install -y --no-install-recommends powershell python3 python3-pip python-is-python3 \
    && rm -rf /var/lib/apt/lists/*

WORKDIR /app
COPY --from=build /out .
ENV ASPNETCORE_HTTP_PORTS=5000 \
    SCRAPAGENT_CONTAINER=1 \
    Agent__WorkspaceRoot=/workspace
EXPOSE 5000
USER $APP_UID
ENTRYPOINT ["dotnet", "Host.dll"]
