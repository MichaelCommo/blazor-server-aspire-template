FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish Project.Web/Project.Web.csproj -c Release -o /app/web
RUN dotnet publish Project.Worker/Project.Worker.csproj -c Release -o /app/worker

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app/web
COPY --from=build /app /app
# 8080 matches internal_port in fly.toml
ENV ASPNETCORE_URLS=http://+:8080
# Fly's proxy terminates TLS; honor X-Forwarded-Proto so the app knows requests are https
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true
EXPOSE 8080
# One image holds both programs. fly.toml replaces CMD to choose which one a machine runs.
ENTRYPOINT ["dotnet"]
CMD ["Project.Web.dll"]
