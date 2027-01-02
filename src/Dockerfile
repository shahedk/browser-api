FROM mcr.microsoft.com/dotnet/aspnet:11.0 AS base
WORKDIR /app
# .NET 8+ images listen on 8080 by default; keep serving on port 80
ENV ASPNETCORE_HTTP_PORTS=80
EXPOSE 80
EXPOSE 443

FROM mcr.microsoft.com/dotnet/sdk:11.0 AS build
WORKDIR /src
COPY ["Browser.WebApp/Browser.WebApp.csproj", "Browser.WebApp/"]
RUN dotnet restore "Browser.WebApp/Browser.WebApp.csproj"
COPY . .
WORKDIR "/src/Browser.WebApp"
RUN dotnet build "Browser.WebApp.csproj" -c Release -o /app/build

FROM build AS publish
RUN dotnet publish "Browser.WebApp.csproj" -c Release -o /app/publish

FROM base AS final
WORKDIR /app
COPY --from=publish /app/publish .

# Install Chromium and the libraries it needs. Playwright's own Node.js needs libatomic1,
# and the non-root user below has to be able to run it.
ENV PLAYWRIGHT_BROWSERS_PATH=/ms-playwright
RUN apt-get update \
    && apt-get install -y --no-install-recommends libatomic1 \
    && dotnet Browser.WebApp.dll install-browser \
    && chmod a+x /app/.playwright/node/*/node \
    && rm -rf /var/lib/apt/lists/*

# Docker's default seccomp profile blocks Chromium's sandbox. See the README to turn it on.
ENV Browser__ChromiumSandbox=false

# The app only writes to App_Data, and runs as the non-root user of the .NET image
RUN chown -R $APP_UID /app/App_Data
USER $APP_UID
ENTRYPOINT ["dotnet", "Browser.WebApp.dll"]
