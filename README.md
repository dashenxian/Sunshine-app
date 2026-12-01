# 日照计算 App（Sunshine App）

只做手机版（iOS + Android）、.NET MAUI、C# 单项目。需求见
`~/workspace/your_files/sunshine-app-prd/sunshine-app-prd.pdf`（V1.1，20 页）。

一句话：用户站在一个点上，用手机指南针对准前面的楼，填上它有多高、多远，
App 就算出这个点一年里每一天几点能晒到太阳、晒多久、被哪栋楼挡住，
并把结果翻译成买房能用的达标结论和养花能用的摆放建议。

## 项目结构

```text
SunshineApp.sln
src/
  SunCalc.Core/            # 纯 C# 类库（net8.0，零 MAUI 依赖），先开发、先冻结
    SolarCalculator.cs     # NOAA 太阳位置算法：方位角/高度角、日出日落、正午高度
    DaylightCalculator.cs  # 逐分钟直射判定、冬至日/大寒日/今日三种日期模式
    ObstructionCalculator.cs # 遮挡角 arctan((遮挡顶高-观测点高)/距离)、阳台照入深度
    Models.cs              # Listing / ObservationPoint / Obstacle / BalconyGeometry / Plant
    Climate.cs             # 气候基线表 v0.1（17 城）+ 气候修正 + WGS-84/GCJ-02 互转
    PlantLibrary.cs        # 植物库种子数据与匹配（全日照≥6h / 半日照3–6h / 耐阴<3h）
  SunshineApp/             # MAUI App 层（net8.0-android;net8.0-ios）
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

1. 安装 .NET 8 SDK（LTS），本项目锁定 .NET 8（开发机实测 SDK 8.0.428）。
2. 安装 MAUI workload（二选一）：
   ```bash
   dotnet workload install maui
   # 或只装手机目标：dotnet workload install maui-android maui-ios
   ```
   注意：iOS 编译与真机调试必须在 Mac 上，并需要 Apple 开发者账号；
   Android 可在 Windows 上构建调试。MVP 可先 Android 真机验收。
3. 用 VS2022（Windows）或 VS for Mac / VS Code + C# 扩展打开 `SunshineApp.sln`。
   解决方案里 MAUI 工程默认未勾选构建（Linux 下 `dotnet build` 不会编它）：
   在 VS 的“配置管理器”里勾选 `SunshineApp` 后即可构建手机包；
   或命令行：`dotnet build src/SunshineApp/SunshineApp.csproj -f net8.0-android`。
4. 还原 NuGet 后即可运行。MAUI 工程引用的包：Microsoft.Maui.Controls 8.0.100、
   CommunityToolkit.Mvvm 8.2.2、CommunityToolkit.Maui 9.0.0、sqlite-net-pcl 1.9.172、
   SkiaSharp.Views.Maui.Controls 2.88.9（若 NuGet 提示某版本不存在，改到同大版本最新 8.x）。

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
dotnet build SunshineApp.sln        # 只编 SunCalc.Core + 测试（MAUI 工程默认不参与）
DOTNET_SYSTEM_NET_DISABLEIPV6=1 dotnet test tests/SunCalc.Core.Tests/SunCalc.Core.Tests.csproj
# 想看每个校验值的实际输出：再加 --logger "console;verbosity=normal"
# 本机必须加 DOTNET_SYSTEM_NET_DISABLEIPV6=1（原因见下“本机实测”）；Windows/Mac 上可省略。
```

本机实测（.NET SDK 8.0.428，Linux x64，2026-12-01）：

```text
$ dotnet build SunshineApp.sln
Build succeeded.
    0 Warning(s)
    0 Error(s)

$ DOTNET_SYSTEM_NET_DISABLEIPV6=1 dotnet test tests/SunCalc.Core.Tests/SunCalc.Core.Tests.csproj
Test Run Successful.
Total tests: 14
     Passed: 14
 Total time: 2.7990 Seconds
```

> 关键发现：本机 `dotnet test` 必须加 `DOTNET_SYSTEM_NET_DISABLEIPV6=1` 才能跑。
> 不加时 vstest/testhost 的回环 TCP 握手会被重定向到 egress 代理
> （宿主日志：socket 远端变成 `[fd8b:4f84:7d32:99::1]:3128`，收到代理数据后
> JSON 解析失败、通道死亡，vstest 永远等下去；另用最小 C# 程序证实
> `TcpClient.ConnectAsync(IPAddress.Loopback)` 在本机直接挂住，而 Python 的
> socket 回环连接正常）。禁 IPv6 后走 IPv4 回环，测试 2.8 秒跑完。
> 这是本机 VM 的网络环境限制，不是代码问题；Windows/Mac 上正常
> `dotnet test` 应无需该变量，如遇同类挂起再加。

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
  未在本机编译验证——需在 Windows VS2022 / Mac 上打开、装 workload、还原后
  首次编译验证；包版本号、图标等细节以那边首次编译为准。
- **地图需联网**：WebView 高德 JS 地图无网络不可用；降级见 FR-MAP-05。
  高德 Key 需用户自己在高德开放平台申请并填进 `amap.html`（见上）。
- **指南针需真机校准**：模拟器/桌面读数不可信；真机上远离钢筋、电梯后做 8 字校准。
  磁偏角修正（FR-CMP-02）完整做法需接入 NOAA WMM 地磁模型，骨架阶段
  `CompassService.MagneticDeclinationDegrees` 默认 0 并在结果页注明未修正，
  接入 WMM 后再改为真值，切勿用固定值假装已修正。
- **住宅日照阈值表**：PRD 第 13 章待决策项，未收录城市只给时长、不给达标判定；
  达标判定页必须同时显示所用阈值与满窗参考高度。
- **气候接口**：Open-Meteo 在国内网络下可能不可达，失败时回退基线表，不阻塞核心计算。
