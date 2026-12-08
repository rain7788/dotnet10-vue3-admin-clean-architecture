# ============================================
# 集成测试运行器：在容器内还原、编译，只运行 Category=Integration 的测试
# 构建上下文为仓库根目录，忽略规则见 integration.Dockerfile.dockerignore
# ============================================
FROM mcr.microsoft.com/dotnet/sdk:10.0-alpine
WORKDIR /src

# 先复制项目文件还原依赖，利用 Docker 缓存层
COPY backend/Art.Api/Art.Api.csproj backend/Art.Api/
COPY backend/Art.Core/Art.Core.csproj backend/Art.Core/
COPY backend/Art.Domain/Art.Domain.csproj backend/Art.Domain/
COPY backend/Art.Infra/Art.Infra.csproj backend/Art.Infra/
COPY backend/tests/Art.Tests/Art.Tests.csproj backend/tests/Art.Tests/
RUN dotnet restore backend/tests/Art.Tests/Art.Tests.csproj

COPY backend/ backend/
RUN dotnet build backend/tests/Art.Tests/Art.Tests.csproj -c Release --no-restore

ENTRYPOINT ["dotnet", "test", "backend/tests/Art.Tests/Art.Tests.csproj", "-c", "Release", "--no-build", \
    "--filter", "Category=Integration", "--logger", "console;verbosity=normal"]
