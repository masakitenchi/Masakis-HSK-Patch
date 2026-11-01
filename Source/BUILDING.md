# 分项目编译

仓库根目录的 `Directory.Build.props` 提供版本、依赖路径和默认输出目录；
`Directory.Build.targets` 提供通用编译设置、版本检查和子项目源码隔离。
不增加部署步骤，编译仍直接输出到各项目的原目录。

目前主项目、`SmallCartDoorCompat`、`SomeThingsFloatCompat` 已接入。
SOS2、SeedsPlease 等旧项目保留自己的框架、引用和输出设置。

## 常用命令

在 Core_SK_Patch 根目录运行：

```powershell
# 主 DLL -> v1.7/Assemblies/Core_SK_Patch.dll
dotnet build Source/Core_SK_Patch.csproj -c Release

# 渔网补丁 -> v1.7/Assemblies/Core_SK_Patch.SomeThingsFloatCompat.dll
dotnet build Source/SomeThingsFloatCompat/SomeThingsFloatCompat.csproj -c Release

# 手推车补丁 -> LoadOnDemand/SmallCartDoors/1.7/Assemblies/Core_SK_Patch.SmallCartDoors.dll
dotnet build Source/SmallCartDoorCompat/SmallCartDoorCompat.csproj -c Release

# 选择 1.6；也接受旧的 -p:Version=1.6 或 -p:GameVersion=1.6。
dotnet build Source/SomeThingsFloatCompat/SomeThingsFloatCompat.csproj -c Release -p:RimWorldVersion=1.6

# 查看最终配置，不执行编译。
dotnet msbuild Source/SmallCartDoorCompat/SmallCartDoorCompat.csproj -t:PrintCoreSKPatchBuildConfiguration

# 调试导入后的项目内容。
dotnet msbuild Source/SmallCartDoorCompat/SmallCartDoorCompat.csproj -pp:expanded.xml
```

编译会写入上述目录，游戏锁定 DLL 时需先保存并退出。
游戏版本只选择框架、NuGet 引用和输出路径，不会自动移植 C# API。
1.7 使用 .NET 10 / Harmony 3，1.6 使用 .NET Framework 4.8 / Harmony 2。
手推车项目目前仅支持 1.7，选择其他版本会明确报错。

## 新建独立小项目

创建 `Source/MyCompat/MyCompat.csproj`，将该模块的源码放入同一目录：

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <CoreSKPatchManagedProject>true</CoreSKPatchManagedProject>
    <RimWorldVersion Condition="'$(RimWorldVersion)' == ''">1.7</RimWorldVersion>
    <TargetFramework>net10.0</TargetFramework>
    <AssemblyName>Core_SK_Patch.MyCompat</AssemblyName>
    <AppendTargetFrameworkToOutputPath>false</AppendTargetFrameworkToOutputPath>
    <CoreSKPatchSupportedVersions>1.7</CoreSKPatchSupportedVersions>

    <!-- 默认与主 DLL 一样输出到 v<版本>/Assemblies。保留无共享文件时的回退。 -->
    <OutputPath Condition="'$(CoreSKPatchOutputDirectory)' != ''">$(CoreSKPatchOutputDirectory)</OutputPath>
    <OutputPath Condition="'$(CoreSKPatchOutputDirectory)' == ''">$(MSBuildThisFileDirectory)../../v$(RimWorldVersion)/Assemblies/</OutputPath>

    <!-- 无共享文件时仍能解析引用。 -->
    <RimWorldReferenceVersion Condition="'$(RimWorldReferenceVersion)' == ''">1.7.4990-unstable</RimWorldReferenceVersion>
    <HarmonyVersion Condition="'$(HarmonyVersion)' == ''">3.0.0-rc.3</HarmonyVersion>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Krafs.Rimworld.Ref" Version="$(RimWorldReferenceVersion)" PrivateAssets="all" ExcludeAssets="runtime" />
    <PackageReference Include="Lib.Harmony" Version="$(HarmonyVersion)" ExcludeAssets="runtime" />
  </ItemGroup>
</Project>
```

- `AssemblyName` 决定 DLL 文件名。
- 如果模块有自己的条件加载目录，直接将 `OutputPath` 改为该目录，像手推车项目一样。
- 主项目自动排除子 `.csproj` 所在目录的源码，不必为每个新模块补写 `Compile Remove`。
- 跨目录 `Compile Include` 链接的源码仍需明确管理归属，避免重复编入。
- 新的条件加载目录仍需在 `LoadFolders.xml` 中添加相应条目。

`OutputPath` 必须在项目主体中赋值。仅在 `Directory.Build.targets` 中修改它太晚，
SDK 可能已经据此计算出其他输出路径。

## 本机路径

可在仓库根目录创建 Git 忽略的 `Directory.Build.local.props`，不用修改共享文件：

```xml
<Project>
  <PropertyGroup Condition="'$(RimWorldVersion)' == '1.6'">
    <RimWorldRoot>D:/RW-1.6</RimWorldRoot>
  </PropertyGroup>
</Project>
```

也可以通过 `-p:属性=值` 覆盖：

| 属性 | 用途 |
| --- | --- |
| `RimWorldVersion` | 游戏版本，默认 1.7 |
| `RimWorldRoot` | 游戏及其他模组的引用根目录，默认当前安装目录 |
| `CoreSKAssemblyPath` / `CombatExtendedAssemblyPath` | 主项目的引用 DLL 路径 |
| `RimWorldReferenceVersion` / `HarmonyVersion` | NuGet 引用版本 |
| `CoreSKPatchOutputDirectory` | 使用共享默认目录的项目的输出位置 |
| `OutputPath` | 覆盖当前项目的实际输出位置 |

`RimWorldRoot` 只影响引用，不改变模组自己的输出目录。
