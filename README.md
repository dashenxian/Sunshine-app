# 日照计算 App（Sunshine App）

只做手机版（iOS + Android）、.NET MAUI、C# 单项目，目标框架 **.NET 10**
（2026-12-01 由 .NET 8 升级，见下“升级记录”）。需求见
`~/workspace/your_files/sunshine-app-prd/sunshine-app-prd.pdf`（V1.1，20 页）。

一句话：用户站在一个点上，用手机指南针对准前面的楼，填上它有多高、多远，
App 就算出这个点一年里每一天几点能晒到太阳、晒多久、被哪栋楼挡住，
并把结果翻译成买房能用的达标结论和养花能用的摆放建议。

## 项目结构

```text
SunshineApp.sln
src/
  SunCalc.Core/            # 纯 C# 类库（net10.0，零 MAUI 依赖），先开发、先冻结
    SolarCalculator.cs     # NOAA 太阳位置算法：方位角/高度角、日出日落、正午高度
    DaylightCalculator.cs  # 逐分钟直射判定、冬至日/大寒日/今日三种日期模式
    ObstructionCalculator.cs # 遮挡角 arctan((遮挡顶高-观测点高)/距离)、阳台照入深度
    Models.cs              # Listing / ObservationPoint / Obstacle / BalconyGeometry / Plant
    Climate.cs             # 气候基线表 v0.1（17 城）+ 气候修正 + WGS-84/GCJ-02 互转
    PlantLibrary.cs        # 植物库种子数据与匹配（全日照≥6h / 半日照3–6h / 耐阴<3h）
  SunshineApp/             # MAUI App 层（net10.0-android;net10.0-ios）
    MauiProgram.cs  App.xaml(.cs)  AppShell.xaml(.cs)
    Views/                 # 房源列表、观测点/指南针录入、地图 WebView、结果时间轴/轨迹图、
                           # 养花推荐、对比
    ViewModels/            # CommunityToolkit.Mvvm
    Services/              # 定位（Geolocation）、指南针、地图（WebView 高德 JS）、气候、SQLite
    Resources/Raw/amap.html# 高德地图 JS API 2.0 页面（双端共用，见下“填高德 Key”）
    Platforms/Android/  Platforms/iOS/
tests/
  SunCalc.Core.Tests/      # xUnit：太阳位置、遮挡角、阳台深度、气候基线、植物分级
```

分层约束（PRD 8.2）：`SunCalc.Core` 不引用 MAUI / UI，可独立单测；
地图 WebView 的 JS 桥接与坐标转换只出现在 App 层平台服务层；
数据库与 Core 只存 WGS-84。

## 在 Windows VS2022 / Mac 上打开

1. 安装 .NET 10 SDK（LTS，支持到 2028-11-10），仓库根目录有 `global.json`
  （`"version": "10.0.0", "rollForward": "latestMajor"`），会把本仓库的
   `dotnet` 命令锁定在 .NET 10 及以上——任意 10.0.x 都能用；没装 .NET 10 时会直接报错提示安装，而不是静默回落到 .NET 8。
   本机实测 SDK 10.0.404（运行时 10.0.15）。
2. 用 Visual Studio 2022 **17.14 或更高**（.NET 10 随 VS 17.14 发布；
   Microsoft Learn 的 MAUI 入门页把最低要求写为 17.12，17.14 是更稳妥的下限）
   或 VS Code + C# 扩展 + .NET MAUI 扩展。iOS 编译与真机调试必须在 Mac 上，
   并需要 Apple 开发者账号及与 MAUI 10.0.130 对应的 Xcode 版本
   （具体版本号以 Microsoft Learn“Release versions”页为准，首次编译时核对）。
3. 安装 MAUI workload（二选一）：
   ```bash
   dotnet workload install maui
   # 或只装手机目标：dotnet workload install maui-android maui-ios
   ```
   注意：iOS 编译与真机调试必须在 Mac 上，并需要 Apple 开发者账号；
   Android 可在 Windows 上构建调试。MVP 可先 Android 真机验收。
4. 用 VS2022（Windows）或 VS for Mac / VS Code + C# 扩展打开 `SunshineApp.sln`。
   解决方案里 `SunshineApp` 已勾选构建（2026-12-01 修复：之前 sln 里只有 ActiveCfg、没有 Build.0，
   VS 点“生成”只编了 Core + 测试，MAUI 工程根本没编，运行时就会报“无法为 Android 启动此项目 / .NET Android 不支持运行以前的版本”）。
   另需把 `SunshineApp` 设为启动项目（右键 → 设为启动项目），顶部调试目标选 Android 模拟器或真机，不要只留 Any CPU；
   或命令行：`dotnet build src/SunshineApp/SunshineApp.csproj -f net10.0-android`。
5. 还原 NuGet 后即可运行。MAUI 工程引用的包（均为 .NET 10 线最新稳定版，
   11.x 是 .NET 11 的线，本项目不跟进）：Microsoft.Maui.Controls 10.0.130、
   CommunityToolkit.Mvvm 8.4.2、CommunityToolkit.Maui 16.0.0、sqlite-net-pcl 1.11.285、
   SkiaSharp.Views.Maui.Controls 4.158.0、Microsoft.Extensions.Logging.Debug 10.0.15。
   最低系统版本：iOS 15.0（MAUI 10 本身只要求 iOS 11+，但 CommunityToolkit.Maui
   要求 iOS 15.0+，取高值）、Android 21.0（API 21）。

## 填高德 Key 的位置

地图方案已定最简版（PRD 8.3）：当前位置用 MAUI Essentials Geolocation，
遮挡规划用单个 WebView 嵌高德地图 JS API 2.0，点选障碍物自动算距离与方位角回填。
只需一份高德 Web 端 Key，不用原生 SDK 绑定。

1. 高德开放平台控制台 → 应用管理 → 创建 Key，服务平台选“Web 端（JS API）”，
   记下 Key 与安全密钥（securityJsCode）。
2. 打开 `src/SunshineApp/Resources/Raw/amap.html`，替换两处占位符：
   - `key=YOUR_AMAP_KEY` → 你的 Web 端 Key；
   - `securityJsCode: 'YOUR_AMAP_SECURITY_CODE'` → 你的安全密钥。
3. 不填 Key 时地图页加载失败是预期行为：按 FR-MAP-05 降级，
   改用指南针录入 + 直填距离，不阻塞计算。

## 跑 Core 测试（Linux 本机可跑）

```bash
export PATH="$HOME/.dotnet:$PATH" DOTNET_ROOT="$HOME/.dotnet"
cd ~/workspace/sunshine-app
dotnet build src/SunCalc.Core/SunCalc.Core.csproj   # Linux 上只编 Core；编整个 sln 会尝试编 MAUI 工程，需装 maui workload
DOTNET_SYSTEM_NET_DISABLEIPV6=1 dotnet test tests/SunCalc.Core.Tests/SunCalc.Core.Tests.csproj
# 想看每个校验值的实际输出：再加 --logger "console;verbosity=normal"
# 本机必须加 DOTNET_SYSTEM_NET_DISABLEIPV6=1（原因见下“本机实测”）；Windows/Mac 上可省略。
```

本机实测（.NET SDK 10.0.404，Linux x64，2026-12-01，升级后）：

```text
$ dotnet build src/SunCalc.Core/SunCalc.Core.csproj
Build succeeded.
    0 Warning(s)
    0 Error(s)

$ DOTNET_SYSTEM_NET_DISABLEIPV6=1 dotnet test tests/SunCalc.Core.Tests/SunCalc.Core.Tests.csproj
Test Run Successful.
Total tests: 14
     Passed: 14
```

升级前（.NET SDK 8.0.428，2026-12-01）同一批测试也是 14/14 通过，
校验值未变：北京冬至日正午高度 26.66°、日出 07:32、日落 16:52 等，见下表。

> 关键发现：本机 `dotnet test` 必须加 `DOTNET_SYSTEM_NET_DISABLEIPV6=1` 才能跑。
> 不加时 vstest/testhost 的回环 TCP 握手会被重定向到 egress 代理
> （宿主日志：socket 远端变成 `[fd8b:4f84:7d32:99::1]:3128`，收到代理数据后
> JSON 解析失败、通道死亡，vstest 永远等下去；另用最小 C# 程序证实
> `TcpClient.ConnectAsync(IPAddress.Loopback)` 在本机直接挂住，而 Python 的
> socket 回环连接正常）。禁 IPv6 后走 IPv4 回环，测试 2.8 秒跑完。
> 这是本机 VM 的网络环境限制，不是代码问题；Windows/Mac 上正常
> `dotnet test` 应无需该变量，如遇同类挂起再加。

## 升级记录（.NET 8 → .NET 10，2026-12-01）

| 项目 | 升级前 | 升级后 |
|---|---|---|
| 目标框架 | net8.0 / net8.0-android;net8.0-ios | net10.0 / net10.0-android;net10.0-ios |
| SDK | 8.0.428 | 10.0.404（并排安装，.NET 8 SDK 未删；`global.json` 为 10.0.0 + latestMajor，见 2026-12-01 修复） |
| Microsoft.Maui.Controls | 8.0.100 | **10.0.130**（10.x 最后一版；11.0.10 是 .NET 11 的线） |
| Microsoft.Extensions.Logging.Debug | 8.0.0 | **10.0.15**（10.x 最后一版） |
| CommunityToolkit.Mvvm | 8.2.2 | **8.4.2**（最新稳定版） |
| CommunityToolkit.Maui | 9.0.0 | **16.0.0**（针对 net10.0 的最新稳定版；17.0.0 只支持 .NET 11） |
| sqlite-net-pcl | 1.9.172 | **1.11.285**（最新稳定版） |
| SkiaSharp.Views.Maui.Controls | 2.88.9 | **4.158.0**（针对 net10.0 的最新稳定版） |
| Microsoft.NET.Test.Sdk | 17.8.0 | **17.14.2**（17.x 最后一版，.NET 10 时代的线；18.x 是 .NET 11 的线） |
| xunit / xunit.runner.visualstudio | 2.5.3 / 2.5.3 | **2.9.3 / 2.8.2**（v2 线最新；NuGet 上不存在 2.9.x 的 runner，2.8.2 是 v2 线最后一版） |
| coverlet.collector | 6.0.0 | **10.1.1**（与 .NET 10 同代的线） |
| iOS 最低版本 | 11.0 | **15.0**（CommunityToolkit.Maui 要求；iOS 目标版本为 26.0） |
| Android 最低版本 | 21.0（API 21） | 21.0（API 21，不变；Android 目标版本为 API 36） |

版本号核对方法：不是按搜索结果猜的，是直接读 NuGet（`api.nuget.org/v3-flatcontainer`
的版本列表 + 各版本的 `.nuspec` 目标框架与依赖）定的；11.x 一律排除，
因为它们的 nuspec 目标是 net11.0。

### .NET 10 对 MAUI 的优化（只写有来源的）

- **LTS 到 2028-11-10**：.NET 10 是长期支持版，支持三年（Microsoft《Announcing .NET 10》）。
- **启动更快**：MAUI 10 默认启用 Marshal 方法，改善启动性能（同上，平台更新一节）。
- **XAML 源生成器（可选，未启用）**：.NET 10 起 XAML 可在编译期生成为 C# 代码，
  不再运行时解析；Microsoft Learn 的 XAML 编译页写明 Debug 下膨胀速度快 100 倍、
  Release 下快 25%，且分配量同比例下降，XAML 错误在编译期就能发现。
  本项目暂未启用——它是预览特性，需加 `EnablePreviewFeatures` 与
  `MauiXamlInflator=SourceGen`，且与 Hot Reload 有冲突，等真机验证稳定后再评估；
  目前仍用默认的 XAML 编译（Debug 运行时膨胀、Release 编译为 IL）。
- **全局/隐式 XML 命名空间（可选，未启用）**：可把 `xmlns` 声明一次后全局复用，
  减少 XAML 样板（《Announcing .NET 10》XAML 改进一节），同样等稳定后再评估。
- **新平台绑定**：Android 16（API 36）与 iOS 26 的绑定（同上）。
- **质量优先**：MAUI 10 的定位是质量与性能重于新控件；iOS/Mac Catalyst 的
  CollectionView 与 CarouselView 在 .NET 10 默认使用新的优化 Handler
  （.NET 9→10 升级指南）。本项目三处列表用的本来就是 CollectionView，
  升级后直接受益，无需改代码。
- **破坏性变更自查（已做）**：.NET 10 中 ListView/TableView 已过时、
  MessagingCenter 已弃用——本项目未用这两个 API（列表全是 CollectionView，
  未用 MessagingCenter），无迁移工作；ViewModel 自己的 `IsBusy` 属性不受
  `Page.IsBusy` 弃用影响。

### 升级时遇到的两个本机问题（已解决，记下来防重踩）

1. **第一次装 SDK 10 失败**：直接跑 `dotnet-install.sh --channel 10.0` 时
   tar 报错 `No space left on device`——不是磁盘满（/home 有 148G 空闲），
   而是安装脚本默认用 `/tmp`（本机只有 512M 的 tmpfs）做临时目录，
   243MB 的包解开后超了。解决：先删掉残缺的 `sdk/10.0.404` 与
   `shared/*/10.0.15`，再用 `TMPDIR="$HOME/tmp-dotnet-install"` 重装成功。
   第二次装时 tar 还报了一串 `Cannot change ownership to uid 2001`
   （无 root 权限改属主），不影响文件内容，SDK 可正常使用。
2. **`dotnet test` 仍需 `DOTNET_SYSTEM_NET_DISABLEIPV6=1`**：与 .NET 8 时一样，
   本机回环 TCP 会被重定向到 egress 代理导致 vstest 挂起，见下“本机实测”一节；
   Windows/Mac 上无需该变量。

## 校验值对照（任务书第 4 条 + PRD AC-01～AC-03）

| 校验项 | 期望值 | 实测值（2026-12-01） |
|---|---|---|
| 北京（39.9°N, 116.4°E）冬至日（2026-12-21）正午高度 | 约 26.7°（±0.5°） | 26.66° ✓ |
| 北京冬至日日出 | 约 7:32（±5 分钟） | 07:32 ✓ |
| 北京冬至日日落 | 约 16:53（±5 分钟） | 16:52 ✓（差 1 分钟） |
| 无遮挡时理论日照 | = 昼长（约 9.35h） | 直射 9h10m，昼长 9h20m，差 10.1 分钟——见下注 ✓ |
| 遮挡角：20 层（60m）、距 30m、观测点 3 层（9m） | 约 59.5° | 59.53° ✓ |
| 遮挡角（PRD 6.3）：60m、距 40m、3 层（6.9m）/ 15 层（42.9m） | 约 53° / 约 23°（±1°） | 53.01° / 23.15° ✓；冬至直射 3 层 0h、15 层 3h03m ✓ |
| 阳台（PRD AC-03）：顶板 2.6m、摆放高 0.5m、高度角 35° 时照入深度 | 约 3.0m；2.5m 处有直射、3.5m 处无 | 3.00m ✓；2.5m 有、3.5m 无 ✓ |
| 阳台量级校验：进深 1.5m、顶板 2.8m，北京冬至正午 | 无约束深度 ≈ 5.6m（摆放高 0 时）> 进深，全阳台有直射 | 5.58m ✓，全阳台有直射 ✓ |

注：直射比昼长短约 10 分钟不是误差——日出/日落按天顶距 90.833° 定义
（太阳中心在地平线下 0.833°），日出后约 5 分钟、日落前约 5 分钟太阳中心
高度角仍 < 0，不计直射。测试断言已按此口径放宽到 15 分钟。

关于阳台“约 2.8m”的说明：任务书的 2.8m 是量级说法。按 PRD 6.4 公式
照入深度 = (顶板高 − 摆放点高) / tan(太阳高度角)，北京冬至正午高度约 26.7°、
顶板 2.8m、摆放高 0 时算得 2.8 / tan(26.7°) ≈ 5.6m，远大于进深 1.5m，
结论是整个阳台地面都能晒到——测试锁定的是这个结论（`Balcony_TaskCheck_…`），
而不是 2.8m 这个数本身。AC-03 的 3.0m 用例（顶板 2.6m、摆放 0.5m、35°）
则是精确校验，已同时覆盖。

气候基线（PRD 附录 D v0.1，兜底用）：拉萨 3028、北京 2515、上海 1965、
广州 1767、成都约 990、重庆约 950（小时/年，共 17 城，见 `ClimateBaselines.All`）。
联网时以 Open-Meteo 历史 `sunshine_duration` 近 5–10 年逐月均值覆盖基线；
上海、广州两条单年值与长期均值差异较大，已标注为首批复核对象。

## 已知限制（不要误以为已解决）

- **Linux 本机编不了 iOS/Android 包**：MAUI workload 未安装，iOS 不能在 Linux 编，
  Android 也很重，本次未强行安装。MAUI App 层为手写骨架（csproj/XAML/C#），
  未在本机编译验证——需在 Windows VS2022 17.14+ / Mac 上打开、装 workload、还原后
  首次编译验证；包版本号、图标等细节以那边首次编译为准。
  升级到 .NET 10 后本机试过 `dotnet restore src/SunshineApp/SunshineApp.csproj`，
  报错 `NETSDK1147：需安装 maui-android workload`，属预期情况；
  MAUI 各包版本只在 NuGet nuspec 层面核对过目标框架与依赖（见升级记录），
  真正的还原+编译必须在 Windows/Mac 上做，重点核对
  sqlite-net-pcl 1.11.285 与 SkiaSharp 4.158.0 这两个跨了大版本的包。
- **地图需联网**：WebView 高德 JS 地图无网络不可用；降级见 FR-MAP-05。
  高德 Key 需用户自己在高德开放平台申请并填进 `amap.html`（见上）。
- **指南针需真机校准**：模拟器/桌面读数不可信；真机上远离钢筋、电梯后做 8 字校准。
  磁偏角修正（FR-CMP-02）完整做法需接入 NOAA WMM 地磁模型，骨架阶段
  `CompassService.MagneticDeclinationDegrees` 默认 0 并在结果页注明未修正，
  接入 WMM 后再改为真值，切勿用固定值假装已修正。
- **住宅日照阈值表**：PRD 第 13 章待决策项，未收录城市只给时长、不给达标判定；
  达标判定页必须同时显示所用阈值与满窗参考高度。
- **气候接口**：Open-Meteo 在国内网络下可能不可达，失败时回退基线表，不阻塞核心计算。
