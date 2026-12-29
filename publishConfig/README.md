# publishConfig —— 一键发布 NuGet

把 SummerBoot 系列包打包并推送到 NuGet，支持 Windows 与 macOS（Linux 同样适用）。

## 发布的项目

见 `projects.txt`（两个脚本共用，可自行增删调整顺序）：

- `SummerBoot`（核心包，最先发布）
- `SummerBoot.MySql`
- `SummerBoot.Sqlserver`
- `SummerBoot.Sqlite`
- `SummerBoot.Pgsql`
- `SummerBoot.Oracle`

## 快速开始

### Windows（PowerShell）

```powershell
# 设置 API key（当前会话）
$env:NUGET_API_KEY = "你的nuget-api-key"

# 一键发布
powershell -ExecutionPolicy Bypass -File publishConfig\publish.ps1
```

### macOS / Linux（bash）

```bash
# 设置 API key（当前会话）
export NUGET_API_KEY="你的nuget-api-key"

# 一键发布（首次需要加执行权限：chmod +x publishConfig/publish.sh）
./publishConfig/publish.sh
```

macOS 上也可以用 PowerShell Core 跑 `publish.ps1`：`pwsh ./publishConfig/publish.ps1`。

## 参数

两个脚本参数**写法完全一致**（`--xxx` 与 `-Xxx` 均可，如 `--dry-run` / `-DryRun`）：

| 参数 | 说明 | 默认值 |
|---|---|---|
| `--api-key` | NuGet API key | 环境变量 `NUGET_API_KEY` |
| `--source` | 推送源地址 | 环境变量 `NUGET_SOURCE`，否则 `https://api.nuget.org/v3/index.json` |
| `--version` | 覆盖版本号 | `Directory.Build.props` 里的 `LatesVersion`（注意该属性名拼写就是 Lates） |
| `--configuration` | 构建配置 | `Release` |
| `--dry-run` | 只打包不推送，产物留在 `publishConfig/artifacts/` | 关闭 |

示例：

```bash
./publishConfig/publish.sh --version 3.0.2                 # 指定版本发布
./publishConfig/publish.sh --dry-run                       # 只打包检查
./publishConfig/publish.sh --source https://myfeed/v3/index.json --api-key xxx   # 推送到私有源
```

## 环境变量

| 变量 | 说明 |
|---|---|
| `NUGET_API_KEY` | NuGet API key（必填，除非用 `--api-key` 传入）。在 nuget.org 的 Account → API Keys 创建 |
| `NUGET_SOURCE` | 推送源地址（可选，默认 nuget.org） |

## 行为说明

- 打包产物统一输出到 `publishConfig/artifacts/`（每次发布前清空，`.gitignore` 已忽略）；
- 推送带 `--skip-duplicate`：版本已存在时跳过而不是报错，可重复执行；
- 版本号在 `Directory.Build.props` 的 `LatesVersion` 统一维护，`--version` 仅临时覆盖，**不回写文件**；
- 任一步骤失败立即终止并返回非零退出码。

## 前置条件

- 安装 .NET SDK，且能构建 `Directory.Build.props` 里 `MySdk` 声明的全部目标框架
  （当前为 `net6.0;net8.0;net10.0`，缺目标框架打包会失败）；
- `dotnet` 在 PATH 中；
- 有效的 NuGet API key（推送目标为 nuget.org 时）。
