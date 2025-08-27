# ===== build =====
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
WORKDIR /src/Gym_Management_System
RUN dotnet restore
RUN dotnet publish -c Release -o /out

# ===== run =====
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app

# Fly 卷挂载到 /data
RUN mkdir -p /data

# 拷贝发布产物
COPY --from=build /out ./

# 端口对齐 fly.toml
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENV ASPNETCORE_FORWARDEDHEADERS_ENABLED=true

# 覆盖连接串到卷（也可用 fly secrets）
ENV ConnectionStrings__DefaultConnection="Data Source=/data/gym.db"

EXPOSE 8080
ENTRYPOINT ["dotnet","GymManagement.dll"]
