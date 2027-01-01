FROM mcr.microsoft.com/dotnet/sdk:10.0.405-noble@sha256:20ea3ff66cb468380b277c332b64cf816a385e44179a11f43fbd9385de4b0f60 AS build
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_GENERATE_ASPNET_CERTIFICATE=false
WORKDIR /work
COPY global.json .editorconfig Directory.Build.props Reconciliation.slnx ./
COPY src/Reconciliation.csproj src/packages.lock.json ./src/
COPY tests/Tests.csproj tests/packages.lock.json ./tests/
RUN dotnet restore --locked-mode Reconciliation.slnx
COPY src ./src
COPY tests ./tests
RUN dotnet format whitespace Reconciliation.slnx --no-restore --verify-no-changes \
    && dotnet build --no-restore -c Release Reconciliation.slnx \
    && dotnet test --project tests/Tests.csproj --no-build --no-restore --configuration Release \
    && dotnet publish src/Reconciliation.csproj --no-build --no-restore -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:10.0.16-noble@sha256:482bca7e7729e4a3231f67968b91a9ae167943e8d9f1c9b3e8f4ec0216c3afeb
WORKDIR /app
COPY --from=build --chown=app:app /out .
USER app
EXPOSE 8080
ENV ASPNETCORE_HTTP_PORTS=8080 DOTNET_EnableDiagnostics=0
ENTRYPOINT ["dotnet","Reconciliation.dll"]
