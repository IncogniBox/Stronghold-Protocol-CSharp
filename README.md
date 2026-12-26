# 卫戍协议：盟约 0.4.2 · C# 重构后端

《明日方舟》季节性自走棋塔防玩法「卫戍协议：盟约」的**非官方同人复刻**。本仓库基于上游 `Stronghold-Protocol` 0.4.2 的应用数据与前端，并将后端整体替换为 **C#（.NET 9）重构实现**，已脱离原 Node.js 服务端。

> [!IMPORTANT]
> - 本项目是玩家自制的非官方同人作品，与上海鹰角网络科技有限公司（Hypergryph）、Yostar 及其关联方没有任何关系，未获其授权或认可。
> - 《明日方舟》及「卫戍协议」相关的名称、角色、美术、音乐、音效、文本与数据等素材版权归原权利人所有，不适用 GPL 许可；GPL 只覆盖项目自己编写的代码。
> - 仅供学习交流与个人非商业使用，严禁任何形式的盈利。
> - **仓库不包含游戏美术与音频素材**：`app/public/assets/` 已被 `.gitignore` 排除（体积约 2GB，且素材版权不属于本仓库）。运行完整客户端时请自备/另行下载素材放到 `app/public/assets/`。

## 仓库结构

| 路径 | 说明 |
|---|---|
| `Stronghold-Port/` | C# 重构后端：`src/Stronghold.Server`（ASP.NET Core 服务端：大厅、房间、对局宿主、账号中心、素材服务）、`src/Stronghold.Sim`（规则与对局模拟）、`unity/`（Unity 客户端移植）及工具脚本 |
| `app/` | 0.4.2 应用层：`data/`（官方数据与本地登记表）、`public/`（前端 JS/CSS/字体/i18n，不含 `assets`）、`shared/`、`server/sim/`、`schemas/`、`packs/`、`plugins/` |
| `LICENSE` | 上游 GPL-3.0-or-later（仅覆盖代码） |
| `NOTICE.md` | 上游声明与数据来源说明 |

## 相对原项目的改动

- **后端 C# 化**：服务器与模拟逻辑由 `Stronghold-Port/src` 的 C# 工程实现，只需要 .NET 9 即可运行，不再依赖 Node.js 服务端；前端/共享层保持 0.4.2 的数据与接口。
- **全新账号中心**（从零设计，未移植旧 Forge 账号 lane）：
  - 账号库 `Stronghold-Port/src/Stronghold.Server/AccountStore.cs`，落盘 `<state>/accounts.json`；口令 PBKDF2-HMAC-SHA256 加盐 + 常数时间校验，令牌只存 SHA-256。
  - HTTP API `/api/account/*`（`AccountApi.cs`）：注册、登录、登出、资料、改密、云存档、对局战绩、头像审核，与游戏 WebSocket 协议解耦。
  - 登录后账号令牌沿用 `hello.token`；账号稳定 `playerId`（`p_acct_<id>`），代号取账号资料；非测试对局结束自动记录对局战绩。
  - 云存档：`settings / loadout / ownership / skins / room.card / stats / diy*` 自动同步（`app/public/js/account.js`）。
  - 头像流程：前端 `app/public/js/ui/accountPanel.js` 手动裁剪（拖动 + 缩放，输出 128×128），上传后先进入服务端内部审核区 `<state>/avatar-review.json`，管理员审核通过前仅本人可见；公开接口只返回已通过审核的头像。
  - 审核权限：账号表里的 `admin: true` 或环境变量 `SP_ACCOUNT_ADMINS=用户名1,用户名2`（不区分大小写）。
- **前端界面改动**（`app/public/`）：
  - 进入页改为「账号登录 / 注册账号 / 游客进入」三入口；已登录显示账号卡。
  - 大厅的账号中心绑定进「成就统计」窗口（`成就统计` / `账号中心` 两个页签）。
  - 标题页「用户名」仅允许字母、数字、下划线、连字符；密码等文案统一。

## 快速运行

```bash
# 1. 构建服务端（需要 .NET 9 SDK）
dotnet build Stronghold-Port/src/Stronghold.Server -c Release

# 2. 启动（app 目录指向本仓库的 app/，素材需放在 app/public/assets/）
dotnet run --project Stronghold-Port/src/Stronghold.Server -c Release -- \
  --app <repo>/app --host 127.0.0.1 --port 3000 --state <state-dir>

# 或发布 Linux 自包含单文件目录（无需服务器安装 dotnet）
dotnet publish Stronghold-Port/src/Stronghold.Server -c Release -r linux-x64 --self-contained true -o out-linux
LD_LIBRARY_PATH=./out-linux ./out-linux/Stronghold.Server --app <repo>/app --host 127.0.0.1 --port 3000 --state <state-dir>
```

常用环境变量：

| 变量 | 作用 |
|---|---|
| `SP_ACCOUNT_ADMINS` | 头像审核员用户名列表（逗号 / 空格分隔，也可在账号表里设置 `admin: true`） |
| `SP_RECON_PUBLIC=1` | 公网允许 recon（`room.create` 的 recon 模式） |
| `SP_TEST_MODE=1 / force` | 测试房间 / 全量模拟（仅本地或显式 force；公网生产请勿开启） |
| `--state <dir>` | 账号库、审核区、运行状态落盘目录（默认当前目录 `state/`） |

## 声明

本项目代码采用 GPL-3.0-or-later；游戏素材与数据的版权归原权利人所有，详见 `app/NOTICE.md` 与 `app/LICENSE`。如权利人认为本项目侵犯其权益，请通过 Issue 联系，我们会立即删除相关内容。
