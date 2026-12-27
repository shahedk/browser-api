FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
# .NET 8+ images listen on 8080 by default; keep serving on port 80
ENV ASPNETCORE_HTTP_PORTS=80
EXPOSE 80
EXPOSE 443

# Libraries PhantomJS needs
RUN apt-get update \
    && apt-get install -y --no-install-recommends \
        ca-certificates \
        libfontconfig1-dev \
    && rm -rf /var/lib/apt/lists/*

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY ["Browser.WebApp/Browser.WebApp.csproj", "Browser.WebApp/"]
RUN dotnet restore "Browser.WebApp/Browser.WebApp.csproj"
COPY . .
WORKDIR "/src/Browser.WebApp"
RUN dotnet build "Browser.WebApp.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Browser.WebApp.csproj" -c Release -o /app/publish
RUN chmod +x /app/publish/App_Data/linux/phantomjs

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .
ENTRYPOINT ["dotnet", "Browser.WebApp.dll"]
