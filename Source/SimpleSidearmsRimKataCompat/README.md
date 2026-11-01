# Simple Sidearms / RimKata 兼容模块

从 HSK Simple Sidearms 中分离的副手记忆补丁，当前适配 RimWorld 1.7。
RimKata 成功装备副手后，通知 Simple Sidearms 的 `CompSidearmMemory` 记住该武器。
迁移前只有这一处仍被实际调用；没有额外恢复旧的武器查询、交换或卸装逻辑。

```powershell
dotnet build Source/SimpleSidearmsRimKataCompat/SimpleSidearmsRimKataCompat.csproj -c Release
```

输出：`LoadOnDemand/SimpleSidearmsRimKata/1.7/Assemblies/Core_SK_Patch.SimpleSidearmsRimKata.dll`。
通过 `LoadFolders.xml` 要求 Simple Sidearms 与本地版或工坊版 RimKata 同时启用。
对 Simple Sidearms 的编译引用可用 `-p:SimpleSidearmsAssemblyPath=...` 覆盖。
没有对 RimKata 或主 `Core_SK_Patch.dll` 的硬引用，也不复制依赖 DLL。

HSK 源码中的原 `Compat/RimKata.cs` 和 `OptionalPatches.PatchDelayed` 注册入口已移除，
需要同时使用重新编译后的 Simple Sidearms。其他 Simple Sidearms 改动保持原样。
若仍使用旧的内置补丁 DLL，本模块检测到其 postfix 后不重复注册。

当前工坊版 RimKata 自带 Simple Sidearms 中键装备副手的集成，并通过反射读取
`Gizmo_SidearmsList.SidearmsListInteraction.UnmemorisedWeapon`。
即使 HSK 自己没有使用这个枚举成员，也必须保留它，否则 RimKata 会放弃注册整个中键入口。
该成员放在枚举末尾，以保留 HSK 原有枚举值的编号。

已完成编译、缺少 RimKata 时不注册、实际 RimKata 方法的 Harmony 3 安装及重复注册检查。
这些是离线验证；副手装备后记忆是否正确保存仍需进游戏确认。
