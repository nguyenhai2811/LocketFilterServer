FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src
COPY ["LocketFilterServer/LocketFilterServer.csproj", "LocketFilterServer/"]
RUN dotnet restore "LocketFilterServer/LocketFilterServer.csproj"
COPY . .
WORKDIR "/src/LocketFilterServer"
RUN dotnet publish "LocketFilterServer.csproj" -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0
WORKDIR /app
COPY --from=build /app/publish .
ENV PORT=8443
EXPOSE 8443
ENTRYPOINT ["dotnet", "LocketFilterServer.dll"]
