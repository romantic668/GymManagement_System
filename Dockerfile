# ========== build ==========
FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY . .
WORKDIR /src/Gym_Management_System
RUN dotnet restore
RUN dotnet publish -c Release -o /out

# ========== run ==========
FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
RUN mkdir -p /data
COPY --from=build /out ./
ENV ASPNETCORE_URLS=http://0.0.0.0:8080
ENV ConnectionStrings__DefaultConnection=Data Source=/data/gym.db
EXPOSE 8080
ENTRYPOINT ["dotnet", "GymManagement.dll"]
