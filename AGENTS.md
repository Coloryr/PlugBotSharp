# 仓库约定

本文件是给在本仓库工作的 agent 和协作者看的硬性约定。和 `docs/` 里的教程冲突时，以本文件为准。

## 网页获取

**所有网页获取只能使用 `curl` 或 Python。**

“网页获取”包括查资料、读在线文档、调 HTTP 接口、下载文件、提交表单，全部算。

- 允许：`curl.exe`；Python 的 `urllib` / `requests`（本机用 `py` 启动）
- 不允许：`Invoke-WebRequest` / `Invoke-RestMethod`、浏览器或无头浏览器、任何内置网页抓取 / 搜索工具

原因：curl 和 Python 的请求体、编码、重定向、超时都能显式控制，响应是原始字节，能直接进脚本。Windows PowerShell 5.1 处理 UTF-8 请求体容易乱码，浏览器和内置抓取工具拿不到原始响应，也没法稳定复现。

### curl

Windows PowerShell 5.1 里 `curl` 是 `Invoke-WebRequest` 的别名，直接写 `curl` 等于用了被禁的接口，必须写 `curl.exe`。

```bash
# GET，跟随跳转，最后打印状态码
curl.exe -sSL -w '\n%{http_code}\n' https://example.com

# POST JSON（请求体放文件，避免命令行转义和编码问题）
curl.exe -sS -X POST http://127.0.0.1:10001/api/xxx \
  -H "Content-Type: application/json" \
  --data-binary "@body.json"
```

### Python

本机 `python` 不在 PATH，用 `py`（Python 3.13）。

```python
import json
import urllib.request

req = urllib.request.Request(
    "http://127.0.0.1:10001/api/xxx",
    data=json.dumps({"text": "中文"}, ensure_ascii=False).encode("utf-8"),
    headers={"Content-Type": "application/json"},
)
with urllib.request.urlopen(req, timeout=30) as resp:
    print(resp.status, resp.read().decode("utf-8"))
```

### 注意

- 带中文的请求体一律用 `--data-binary @文件` 或 Python 显式 `encode("utf-8")`，不要拼在命令行里
- 响应按 UTF-8 解码，失败再按 `gbk` 兜底，不要默认系统代码页
- 临时请求体、下载文件放 `artifacts/tmp/`，不要散在仓库根目录

## 多 agent 并行

项目可能同时有多个 agent 在工作。每个 agent 只负责自己任务范围内的改动。

- 修改范围以任务说明为准；任务没要求改的文件，默认不动
- 工作区里不属于自己范围的改动，直接忽略：不要回滚、不要还原、不要格式化、不要顺手修
- 不要执行 `git checkout -- .`、`git restore .`、`git clean`、`git reset --hard` 这类会波及别人的命令
- 别人的改动导致构建或测试失败时，先确认是不是自己的问题；确认属于别人范围就报告，不要改对方的文件
- 提交时只 `git add` 自己改的文件，不要用 `git add -A`、`git commit -a` 把别人的改动一起提交
- 必须和别人改同一个文件时，先读当前内容，只改自己负责的部分；覆盖不了就停下来说明，不要强行覆盖

## 测试范围

**只跑和自己改动相关的测试，不要跑全量测试。**

- 用测试过滤，不要直接 `dotnet test` 跑整个解决方案
- 改哪个组件，就只跑那个组件的测试，例如：

```bash
dotnet test PlugBotSharp.Tests\PlugBotSharp.Tests.csproj -c Release --no-build \
  --filter "FullyQualifiedName~GitHubCard"
```

- 改动跨多个项目时，只把涉及到的项目的过滤条件加进来，不扩大到无关测试
- 全量测试只在明确要求时跑；平时不要为了“顺便确认”跑一遍
- 测试失败时先判断是不是自己的改动导致的，别人的范围按上面的多 agent 约定处理
