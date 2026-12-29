#!/usr/bin/env bash
# ============================================================================
# 一键发布 SummerBoot 系列包到 NuGet（macOS / Linux）
#
#   ./publish.sh                          # 发布全部项目（版本取 Directory.Build.props 的 LatesVersion）
#   ./publish.sh --version 3.0.2          # 指定版本号发布
#   ./publish.sh --dry-run                # 只打包不推送
#   ./publish.sh --api-key xxx --source https://api.nuget.org/v3/index.json
#
# 环境变量（默认来源）：
#   NUGET_API_KEY   NuGet API key（必填，可被 --api-key 覆盖）
#   NUGET_SOURCE    推送源地址（默认 https://api.nuget.org/v3/index.json，可被 --source 覆盖）
# ============================================================================
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
REPO_ROOT="$(cd "$SCRIPT_DIR/.." && pwd)"
PROJECTS_FILE="$SCRIPT_DIR/projects.txt"
ARTIFACTS_DIR="$SCRIPT_DIR/artifacts"

# 默认值：api key 与源从环境变量读取
API_KEY="${NUGET_API_KEY:-}"
SOURCE="${NUGET_SOURCE:-https://api.nuget.org/v3/index.json}"
VERSION=""
CONFIGURATION="Release"
DRY_RUN=0

usage() {
    cat <<'EOF'
usage: publish.sh [options]

options:
  --api-key <key>        NuGet API key（默认读环境变量 NUGET_API_KEY）
  --source <url>         推送源地址（默认读环境变量 NUGET_SOURCE，否则 nuget.org）
  --version <x.y.z>      覆盖版本号（默认取 Directory.Build.props 的 LatesVersion）
  --configuration <cfg>  构建配置（默认 Release）
  --dry-run              只执行打包，不推送
  -h, --help             显示帮助
EOF
}

while [[ $# -gt 0 ]]; do
    case "$1" in
        --api-key)       API_KEY="$2"; shift 2 ;;
        --source)        SOURCE="$2"; shift 2 ;;
        --version)       VERSION="$2"; shift 2 ;;
        --configuration) CONFIGURATION="$2"; shift 2 ;;
        --dry-run)       DRY_RUN=1; shift ;;
        -h|--help)       usage; exit 0 ;;
        *) echo "error: unknown option: $1" >&2; usage; exit 1 ;;
    esac
done

# ---- 前置检查 -------------------------------------------------------------
if ! command -v dotnet >/dev/null 2>&1; then
    echo "error: dotnet SDK not found, please install it first" >&2
    exit 1
fi

if [[ ! -f "$PROJECTS_FILE" ]]; then
    echo "error: projects file not found: $PROJECTS_FILE" >&2
    exit 1
fi

# ---- 打包 -----------------------------------------------------------------
rm -rf "$ARTIFACTS_DIR"
mkdir -p "$ARTIFACTS_DIR"

PACK_ARGS=(pack -c "$CONFIGURATION" -o "$ARTIFACTS_DIR")
if [[ -n "$VERSION" ]]; then
    # 版本号属性名沿用 Directory.Build.props 的拼写 LatesVersion
    PACK_ARGS+=("-p:LatesVersion=$VERSION")
fi

PUBLISH_VERSION="$VERSION"
while IFS= read -r line || [[ -n "$line" ]]; do
    # 去掉首尾空白
    line="${line#"${line%%[![:space:]]*}"}"
    line="${line%"${line##*[![:space:]]}"}"
    # 跳过空行与注释
    [[ -z "$line" || "$line" == \#* ]] && continue

    proj="$REPO_ROOT/$line"
    if [[ ! -f "$proj" ]]; then
        echo "error: project not found: $proj" >&2
        exit 1
    fi

    # 先显式构建再打包：dotnet pack 的增量构建可能不生成各 TFM 的卫星资源程序集（NU5026）
    echo "==> build $line"
    dotnet build "$proj" -c "$CONFIGURATION" --nologo -v q

    echo "==> pack $line"
    dotnet "${PACK_ARGS[@]}" "$proj"
done < "$PROJECTS_FILE"

# 汇总打包结果
shopt -s nullglob
PACKAGES=("$ARTIFACTS_DIR"/*.nupkg)
shopt -u nullglob

if [[ ${#PACKAGES[@]} -eq 0 ]]; then
    echo "error: no .nupkg produced in $ARTIFACTS_DIR" >&2
    exit 1
fi

echo ""
echo "packed packages:"
for pkg in "${PACKAGES[@]}"; do
    echo "    $(basename "$pkg")"
done

if [[ "$DRY_RUN" -eq 1 ]]; then
    echo ""
    echo "dry-run mode: packages are in $ARTIFACTS_DIR, push skipped"
    exit 0
fi

# ---- 推送 -----------------------------------------------------------------
if [[ -z "$API_KEY" ]]; then
    echo "error: NuGet api key is empty, set env NUGET_API_KEY or pass --api-key" >&2
    exit 1
fi

for pkg in "${PACKAGES[@]}"; do
    case "$pkg" in
        *.symbols.nupkg) continue ;;
    esac

    echo "==> push $(basename "$pkg") -> $SOURCE"
    dotnet nuget push "$pkg" --api-key "$API_KEY" --source "$SOURCE" --skip-duplicate
done

echo ""
echo "publish done."
