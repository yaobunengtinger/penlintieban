# 喷淋贴板插件（Revit 2020）

批量检查和调整上喷喷头到链接模型楼板底的竖直距离，当前版本 **0.2.5**。

## 安装

下载并解压 [v0.2.5 安装包](releases/上喷板底距离_Revit2020_v0.2.5.zip)，关闭所有 Revit，运行 `Install-and-Manage.cmd`，选择“安装 / 更新”。启动 Revit 2020，在附加模块中查找“喷头板底距离”。同一工具支持禁用、恢复及卸载。

## 功能

- 先选喷头，再选链接楼板，设置距离后预览、调整。
- 最近上方标高、指定单板、按平面位置匹配多板三种模式。
- 点选、平面框选、正交三维框选；多板覆盖时取最低板底。
- 调整竖直短管，检查连接及相邻构件位置，失败逐项回退。
- 调整进度、预计剩余时间、停止后续调整及 CSV 结果导出。

## 适用范围与验证状态

仅针对 Revit 2020、水平原生楼板、直接连接竖直短管的上喷喷头。溅水盘相对族插入点的偏移必须人工核实。板底标高按所属标高、楼板偏移和厚度计算；不支持坡板及复杂变厚板。不包含碰撞及设计规范检查。

框选按当前视图图形输出过滤，但被其他实体遮挡的楼板仍可能输出并入选。多板覆盖取最低板底，请审核选择范围。

已使用真实 Revit 2020 API 编译，未完成实际模型的全面验收，部分修正仍需用户环境验证。请先在模型副本中少量试用。详细行为及版本记录见 [使用说明](installer/使用说明.md)。

## 源码编译

`src/SprinklerClearance2020.csproj`：C#、.NET Framework 4.8、x64，使用 Visual Studio 2022 MSBuild 编译。默认从 `C:\Program Files\Autodesk\Revit 2020` 引用 RevitAPI.dll 和 RevitAPIUI.dll；其他安装位置需修改引用路径。不分发 Autodesk 接口程序集。

```powershell
msbuild src/SprinklerClearance2020.csproj /t:Build /p:Configuration=Release
```

`installer/` 为完整安装内容；更新编译产物时需同步其中的插件 DLL。
