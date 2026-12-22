# Imagem de produção da API (.NET 10). Build a partir da raiz do repositório
# (precisa do .editorconfig de lá, que isenta as migrações geradas dos analisadores):
#   docker build -f api/Dockerfile -t clio-api .
# Uso:
#   docker run clio-api               serve na porta 8080
#   docker run clio-api --migrar      aplica as migrações e sai (passo de release do deploy)
# Configuração por variáveis de ambiente (Secao__Chave) e segredos em /run/secrets, um arquivo
# por chave (ex.: /run/secrets/Autenticacao__Jwt__Chave). Ver docs/10 §7 e §8.

FROM --platform=$BUILDPLATFORM mcr.microsoft.com/dotnet/sdk:10.0 AS build
# Só os binários nativos da plataforma da imagem (o SkiaSharp traz os de Windows e macOS também).
ARG TARGETARCH
# Mesmo layout do repositório: as seções do .editorconfig usam caminhos como api/src/**.
WORKDIR /repo
COPY .editorconfig ./
COPY api/Directory.Build.props api/Directory.Packages.props api/
COPY api/src/Clio.Domain/Clio.Domain.csproj api/src/Clio.Domain/
COPY api/src/Clio.Application/Clio.Application.csproj api/src/Clio.Application/
COPY api/src/Clio.Infrastructure/Clio.Infrastructure.csproj api/src/Clio.Infrastructure/
COPY api/src/Clio.Api/Clio.Api.csproj api/src/Clio.Api/
RUN dotnet restore api/src/Clio.Api/Clio.Api.csproj -a $TARGETARCH
COPY api/src/ api/src/
RUN dotnet publish api/src/Clio.Api/Clio.Api.csproj -c Release --no-restore -a $TARGETARCH --self-contained false -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0 AS final
WORKDIR /app
ENV ASPNETCORE_ENVIRONMENT=Production \
    ASPNETCORE_HTTP_PORTS=8080 \
    DOTNET_CLI_TELEMETRY_OPTOUT=1
COPY --from=build /app .
USER $APP_UID
EXPOSE 8080
ENTRYPOINT ["dotnet", "Clio.Api.dll"]
