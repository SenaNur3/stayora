FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
ARG PROJECT
COPY Directory.Build.props ./
COPY Stayora.Domain/*.csproj Stayora.Domain/
COPY Stayora.Application/*.csproj Stayora.Application/
COPY Stayora.Infrastructure/*.csproj Stayora.Infrastructure/
COPY Stayora.API/*.csproj Stayora.API/
COPY Stayora.Worker/*.csproj Stayora.Worker/
RUN dotnet restore "Stayora.${PROJECT}/Stayora.${PROJECT}.csproj"
COPY . .
RUN dotnet publish "Stayora.${PROJECT}/Stayora.${PROJECT}.csproj" --no-restore -c Release -o /published /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
RUN apt-get update && apt-get install -y --no-install-recommends curl && rm -rf /var/lib/apt/lists/*
WORKDIR /app
ARG PROJECT
ENV STAYORA_ASSEMBLY=Stayora.${PROJECT}.dll ASPNETCORE_HTTP_PORTS=8080
COPY --from=build /published ./
USER app
EXPOSE 8080
CMD ["sh", "-c", "exec dotnet \"$STAYORA_ASSEMBLY\""]
