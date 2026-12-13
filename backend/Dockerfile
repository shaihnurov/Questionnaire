FROM mcr.microsoft.com/dotnet/sdk:10.0 AS build
WORKDIR /src
COPY Directory.Build.props Directory.Packages.props ./
COPY src/ src/
COPY seed/ seed/
RUN dotnet publish src/QuizFactory.Api/QuizFactory.Api.csproj -c Release -o /app /p:UseAppHost=false

FROM mcr.microsoft.com/dotnet/aspnet:10.0
WORKDIR /app
COPY --from=build /app .
ENV ASPNETCORE_HTTP_PORTS=8080
ENV Serilog__MinimumLevel__Override__Microsoft.EntityFrameworkCore.Database.Command=Warning
EXPOSE 8080
USER $APP_UID
ENTRYPOINT ["dotnet", "QuizFactory.Api.dll"]
