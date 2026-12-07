FROM mcr.microsoft.com/dotnet/aspnet:10.0.15-noble@sha256:446dbac5f41166b69462c29c109999b5bfc893993c4fe112cfe4a25e953272c5

WORKDIR /app
COPY --chown=1654:1654 publish/ .
ENV ASPNETCORE_URLS=http://+:8082
EXPOSE 8082
USER $APP_UID
ENTRYPOINT ["dotnet", "KnowledgeVineAPI.dll"]
