FROM mcr.microsoft.com/dotnet/aspnet:10.0.14-noble@sha256:de0ee358cdd672f7017a003bed21e9ac9ed48a27c922a59b18175b6e82fa7fee

WORKDIR /app
COPY --chown=1654:1654 publish/ .
ENV ASPNETCORE_URLS=http://+:8082
EXPOSE 8082
USER $APP_UID
ENTRYPOINT ["dotnet", "KnowledgeVineAPI.dll"]
