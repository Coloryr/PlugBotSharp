# PlugBotSharp.MetaGen

PlugBotSharp 组件构建工具包：构建组件工程时自动读取 `Meta.cs`，生成 `Meta.json`，再把清单和 `Dlls` 里声明的文件打成一个组件 zip。

## 安装

```bash
dotnet add package PlugBotSharp.MetaGen --version 1.0.0
```

包里的 `build` / `buildTransitive` targets 会自动导入，组件工程不需要手写 `Import`。

## 组件工程

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <AssemblyName>DemoPlugin</AssemblyName>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="PlugBotSharp.Api" Version="1.0.0" />
    <PackageReference Include="PlugBotSharp.MetaGen" Version="1.0.0" />
  </ItemGroup>
</Project>
```

`Meta.cs`：

```csharp
public static class Meta
{
    public static MetaObj Info = new()
    {
        Name = "Demo",
        Id = "demo",
        Version = "1.0.0",
        Type = ComponentType.Plugin,
        Dlls = ["DemoPlugin.dll"],
        Deps = []
    };
}
```

构建后输出：

```text
bin/Debug/net10.0/Meta.json
bin/Debug/net10.0/DemoPlugin.zip   # Meta.json + dll + pdb
```

## 配置

| MSBuild 属性 | 默认 | 说明 |
| --- | --- | --- |
| `ComponentMeta` | `Meta.cs` | 清单源文件 |
| `ComponentManifestName` | `Meta.json` | 包内清单名 |
| `MetaGenTool` | 包内 `tools/net10.0` | 生成器 dll 路径，仓库内构建时可覆盖 |
| `ComponentPackageName` | `$(AssemblyName).zip` | 组件包文件名 |
| `ComponentPackagePath` | `$(TargetDir)名称` | 组件包输出路径 |

## 命令行

```bash
dotnet tools/net10.0/PlugBotSharp.MetaGen.dll --assembly DemoPlugin.dll --output Meta.json
```

参数：`--assembly`、`--output`、`--type`（默认 `Meta`）、`--field`（默认 `Info`）。

## 许可

MIT，见仓库根目录 `LICENSE-MIT`。
