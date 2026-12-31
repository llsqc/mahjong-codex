# 209 本机合成演示交付
Windows x64、SDK 10.0.405、Microsoft.WindowsDesktop.App 10.0.16。使用与 207 清单完全相同的 scratch/demo-v1 20 场合成牌谱，固定提交 26789b7f 的事件与总控提供的同版旁路注释。运行时只读应用目录 demo-v1。仅保留经过核验的合成包，未内置 .NET 运行时。
从本树 dotnet 下设置本树 scratch/packages 作为 NUGET_PACKAGES，从子总控缓存离线还原 tests/App.Tests --locked-mode 后，执行 dotnet test tests/App.Tests --no-restore -c Release --filter FullyQualifiedName~Task209 。回树根执行 ./migration/demo/Build.ps1 -Name Demo209Check，输出 scratch/Demo209Check 和同级 .sha256。每次另取新名称，不覆盖。
开发树无窗口测试和打包目录重载各 1/1。遍历 20 场、140 局、1498 巡，逐巡查手牌和座位、同序号注释、进度定位，校验首尾和播放暂停、结算。PE x64 校验通过，39 个文件，20 个 JSON 与应用分离。模拟数据不注入原助手，助手单独配置。测试运行器使用私有临时目录。
未运行 EXE 或窗口、未验证视觉和真实时序、未联机、未发布。真实两路保持关闭。仅此演示包含合成数据，正式 098 不自动纳入。
