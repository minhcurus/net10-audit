FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
RUN dotnet test
FROM mcr.microsoft.com/dotnet/aspnet:8.0-bookworm-slim
RUN apt-get update && apt-get install -y curl
