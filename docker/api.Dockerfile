# API für den lokalen Testbetrieb mit Docker (compose.yaml im Hauptordner).
FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY global.json nuget.config Directory.Build.props Directory.Packages.props ./
COPY src/AispaStudio.Contracts/AispaStudio.Contracts.csproj src/AispaStudio.Contracts/
COPY src/AispaStudio.ServiceDefaults/AispaStudio.ServiceDefaults.csproj src/AispaStudio.ServiceDefaults/
COPY src/AispaStudio.Help/AispaStudio.Help.csproj src/AispaStudio.Help/
COPY src/AispaStudio.Api/AispaStudio.Api.csproj src/AispaStudio.Api/
RUN dotnet restore src/AispaStudio.Api
COPY .editorconfig ./
COPY src/AispaStudio.Contracts/ src/AispaStudio.Contracts/
COPY src/AispaStudio.ServiceDefaults/ src/AispaStudio.ServiceDefaults/
COPY src/AispaStudio.Help/ src/AispaStudio.Help/
# Die Hilfetexte liegen bei der Web-Oberfläche; die API durchsucht sie für den Assistenten.
COPY web/src/help/content/ web/src/help/content/
COPY src/AispaStudio.Api/ src/AispaStudio.Api/
# Das OpenAPI-Dokument liegt fertig im Repository; im Container wird es nicht neu erzeugt.
RUN dotnet publish src/AispaStudio.Api -c Release --no-restore -o /app -p:OpenApiGenerateDocuments=false

# Debug-Symbole und XML-Kommentare gehören nicht ins Laufzeit-Image (zusammen rund 5 MB).
RUN find /app \( -name '*.pdb' -o -name '*.xml' \) -delete
# Das Home-Verzeichnis des Benutzers app (Schlüsselring der Anmelde-Cookies) entsteht hier, denn das chiseled-Image hat keine Shell für mkdir.
RUN mkdir -p /home/app/.aspnet/DataProtection-Keys && chown -R 1654:1654 /home/app

# chiseled-extra: ohne Shell und Paketverwaltung, mit ICU und Zeitzonen (die API nutzt beides, Directory.Build.props: InvariantGlobalization=false).
# Dort gibt es kein bash, curl oder wget: Healthchecks laufen von außen, siehe compose.scale.yaml (Dienst web).
FROM mcr.microsoft.com/dotnet/aspnet:11.0-resolute-chiseled-extra
WORKDIR /app
COPY --from=build --chown=1654:1654 /home/app /home/app
COPY --from=build /app .
USER app
ENV ASPNETCORE_URLS=http://+:8080
EXPOSE 8080
ENTRYPOINT ["dotnet", "AispaStudio.Api.dll"]
