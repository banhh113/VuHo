FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY . .
RUN dotnet publish -c Release -o /app

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=10000
# Tự áp EF migration còn thiếu lúc khởi động: Render không có appsettings.json
# (file bị .gitignore) và không nối được DB để chạy tay, nên nếu để false app sẽ
# throw "Database migrations are pending" và crash-loop. Đổi thành false trên
# Render Dashboard (Database__ApplyMigrationsOnStartup) nếu muốn chặn tự động.
ENV Database__ApplyMigrationsOnStartup=true
ENTRYPOINT ["dotnet", "CLBVo.dll"]