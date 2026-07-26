---
name: signal-train-linkage-panel
overview: 在现有站场Demo上新增第5栏目「信号与列车联动」：复兴号CR400AF程序化列车模型、驾驶室第一人称手动驾驶（ATP防护可关闭）、岔路选择、信号手动变灯（联锁自动/手动模式切换），全程不破坏现有四面板与联锁模拟。
design:
  styleKeywords:
    - 深蓝科技风
    - 数字孪生大屏
    - 工业写实
    - 复兴号红白配色
    - 数据可视化
  fontSystem:
    fontFamily: 思源黑体
    heading:
      size: 24px
      weight: 600
    subheading:
      size: 18px
      weight: 500
    body:
      size: 16px
      weight: 400
  colorSystem:
    primary:
      - "#00A8DB"
      - "#1A335C"
      - "#D2212D"
    background:
      - "#081220"
      - "#0D1626"
      - "#04090F"
    text:
      - "#EBF5FF"
      - "#8CB3D9"
      - "#59E5FF"
    functional:
      - "#22C55E"
      - "#FACC15"
      - "#EF4444"
todos:
  - id: fuxing-train
    content: CR400AF复兴号程序建模替换旧列车：新分部DemoBuilder_FuxingTrain+材质，长度对齐原车
    status: completed
  - id: driver-atp
    content: TrainDriver手动驾驶、岔路选择、ATP制动与冒进报警，TrainController区段检测提公共
    status: completed
    dependencies:
      - fuxing-train
  - id: mode-signal
    content: DriveModeManager模式切换、RouteManager入口守卫、SignalLight手动变灯接口
    status: completed
  - id: train-camera
    content: TrainCamera跟随与驾驶室视角、机位表扩至6个、F10与C键接线
    status: completed
    dependencies:
      - fuxing-train
  - id: linkage-panel
    content: 第5栏目「信号与列车联动」六分区面板UI、菜单扩5项、PanelManager接线
    status: completed
    dependencies:
      - driver-atp
      - mode-signal
      - train-camera
  - id: build-verify
    content: 批处理重建Demo.unity并运行LinkagePlayVerifier，用[skill:Windows 桌面控制]核验截图证据链
    status: in_progress
    dependencies:
      - linkage-panel
  - id: docs-review
    content: README补充联动栏目说明，用[skill:verification-before-completion]做交付审查
    status: completed
    dependencies:
      - build-verify
---

## 用户需求

在现有「轨道交通信号数字孪生系统」（Demo.unity，四大面板+联锁进路+北侧联动演示区）基础上，**新增第5个栏目「信号与列车联动」**，把信号控制里的联锁模拟通过列车运行客观体现出来。用户明确四块新能力：

1. **信号-列车联动客观化**：列车运行真实反映信号/进路/区段状态（遥测：当前区段、前方信号机+距离+灯位）
2. **进入列车内部控制速度**：驾驶室第一人称视角，简化内饰（操纵台、挡风玻璃边框），速度表+手柄滑条，可切车外跟随视角
3. **选择轨道岔路**：手动驾驶时可选 I道直股 / 1G侧线，道岔随之转换
4. **信号灯手动控制**：除联锁模拟外，可人工对 X/S1/S2 变灯（红/黄/绿循环）
5. **列车外观升级**：复兴号 CR400AF「红神龙」（流线车头、白车身、红色腰线、受电弓、前照灯），程序建模
6. **保护现有基础**：现有四大面板、联锁模拟、Basic.unity、北侧演示区全部保留，只做增量改进

## 已确认的设计决策

- 驾驶视角：驾驶室第一人称 + 可切换车外跟随
- **观察视角（用户追加确认）**：列车运行全程可随时切换第一视角（高铁驾驶室内）/第三视角（车外跟随）——不限手动驾驶，联锁自动发车走行时同样可上车观察；面板视角按钮与C键双入口
- 手动变灯与联锁共存：「联锁自动/手动控制」模式切换，手动时联锁挂起
- 红灯防护：默认 ATP 制动曲线自动停车（故障导向安全），可关闭，关闭后冒进触发报警日志
- 外观：CR400AF 红神龙

## 产品概述

左侧菜单新增第5项「信号与列车联动」。打开后：复兴号列车静候西端起点；面板选择岔路与驾驶模式，推动手柄滑条发车；列车沿站场股道行驶，区段红光带逐段点亮，遥测行实时显示前方信号机距离与灯位；遇红灯 ATP 自动制动停稳，变灯后重启。C键循环 外部机位/列车跟随/驾驶室 三视角，驾驶室内透过前挡看道岔与信号机迎面而来。

## 核心功能

- 第5栏目面板：模式切换、岔路选择、驾驶台（速度大字/手柄滑条/常用与紧急制动/ATP开关/折返复位）、信号手动变灯（X/S1/S2）、视角切换、联动遥测
- 复兴号 CR400AF 程序建模列车（3节编组，含驾驶室简化内饰）
- 手动驾驶 + ATP 防护（目标-距离制动曲线 v=√(2·a·d)，黄灯限速，冒进报警）
- 联锁自动/手动双模式共存，随时切换互不干扰
- 三视角相机（轨道/跟随/驾驶室），列车运行全程随时切换第一/第三视角——联锁自动发车时同样可进驾驶室随车观察；机位表扩至6个，F10手势不变

## 技术栈

- 沿用现有工程：Unity 2022.3.62f1c1 + URP 14、C#、uGUI Legacy、旧版 Input Manager，零第三方插件
- 运行时命名空间 `RailTwin`；Editor 沿用 `RailTwin.EditorTools` 的 `DemoBuilder` 分部类模式
- 验证链路：`-batchmode -executeMethod` 批处理构建 + GUI 模式 Play 内自动验证器截屏（已验证可靠）

## 实现方案

**核心策略：全部增量叠加，不改写任何现有行为**。默认模式=联锁自动，现有四大面板、F1-F9快捷键、联锁闭环、北侧演示区逐字节不动；新能力全部经由新增组件 + 守卫拦截接入。

1. **复兴号建模**（新分部 `DemoBuilder_FuxingTrain.cs`）：沿用 Cube/Cylinder 工厂，流线车头=多段递减截面方块+斜楔旋转块；白车身+红色飘带腰线（斜置红条）+黑车窗带+黑色前挡+Emission前照灯+转向架轮对+2车车顶受电弓与空调包；3节编组总长保持约33m与原车一致，避免1G斜股视觉脱轨；车头内嵌 `CabInterior` 子对象（操纵台暗盒+前挡框+顶棚，仅驾驶室视角可见）。`BuildTrain()` 签名不变仍返回 `TrainController`（联锁自动模式继续用它走进路），同时挂 `TrainDriver`。
2. **手动驾驶 `TrainDriver`**：复用 `RouteManager.routes` 的 trainPath（I道=0/1G=1 即岔路选择），逐段跟随+平滑转向；区段占用检测复用 `TrainController`（将其私有 UpdateSection/LeaveSection 提为公共 `RefreshSection()`）。ATP 前方信号表：X@-48、S1/S2@+46（按所选股道取 z=2.5/-5.5）；红灯→v=√(2·a·max(0,d-margin)) 制动曲线（演示区已验证公式），黄灯→限速8m/s，绿灯→不限；ATP关闭越过红灯→LogManager 报警「[ATP] 冒进信号！」。东端+85到终点自动停车，折返复位传送回西端-85。
3. **模式共存 `DriveModeManager`**：单例持有 ControlMode{Interlocking,Manual}。切手动→RouteManager.ResetAll()+列车激活至起点+所选进路区段亮白光带引导；`RouteManager.EstablishRoute/DispatchTrain` 入口加守卫：手动模式直接拒绝并日志提示（F5-F8经守卫自然失效，无需改 DemoAutoPilot 该部分）；切回自动→列车隐藏复位，一切如旧。
4. **信号手动变灯**：`SignalLight` 增加 `manualOverride` 标记与 `CycleAspect()`（红→绿→黄循环）；联锁自动模式下 SetAspect 照旧，手动模式下面板按钮直控；模式切回自动时清除 override 并复位全红。
5. **相机 `TrainCamera`**（新组件，与 CameraController 同挂相机，enabled 互斥，CameraController 本体零改动）：Orbit=现有轨道相机；Chase=列车后上方平滑跟随（位置阻尼+注视车头）；Cab=车头驾驶位（局部偏移约(0.75,3.1,13.2)，右拖小幅转头 yaw±60°/pitch±25°）。机位表扩为6个：0~3不变、4=联动驾驶全景（新面板机位，PanelManager.SwitchPanel(4)→FlyTo(4) 不变式保持）、5=联动演示（DemoAutoPilot F10 改 FlyTo(5)，用户手势不变）；C键循环三视角。**视角与驾驶模式解耦**：TrainCamera 仅跟随 Train transform、不依赖 TrainDriver——联锁自动模式列车自动走行时，随时可切驾驶室第一视角或跟随第三视角随车观察；列车未激活时视角按钮优雅回退外部机位。
6. **第5面板 `LinkagePanel`**：沿用 MakePanel/MakeButton/MakeToggle 工厂与深蓝科技风，六分区（模式/岔路/驾驶台/信号变灯/视角/遥测）；菜单 names 扩为5项（74px间距排布不变），PanelManager panels/menuButtons 扩为5。
7. **验证**：新 `LinkagePlayVerifier`（GUI批处理）：进Play→切手动→选1G→手动开X绿灯→脚本推目标速度→验证T1/T2反位+ATP在S2红灯前停车→截屏（驾驶室/跟随/面板）→关ATP冒进→验证报警日志→VERIFY PASS→Exit(0)；再批处理重建 Demo.unity 确认退出码0。

**性能**：ATP判定每帧仅遍历≤3架信号机 O(1)；遥测/HUD 0.2s节流刷新（同 BasicHud 手法）；相机模式切换仅 enable 开关零分配；程序建模全共享材质（sharedMaterial），批次友好。

**避免技术债**：相机不改 CameraController 而是新增互斥组件；联锁逻辑不改流程只加入口守卫；区段检测提公共而非复制；制动公式复用已验证实现。

## 实现要点

- 材质：`LoadMaterials` 增 M_FuxingRed（红腰线/飘带）、M_FuxingGlass（前挡）、M_Headlight（Emission前照灯）、M_CabInterior（内饰暗灰），Mat() 工厂幂等复用
- 旧 `BuildTrain()` 从 DemoBuilder_Scene.cs 删除，迁移为新分部文件；Build() 主流程调用点不变
- `DemoBuilder_Managers.cs`：poses 数组 5→6（索引5=联动演示）；DemoSystem 加挂 DriveModeManager
- `DemoAutoPilot.cs`：F10→FlyTo(5)；C键循环 TrainCamera 视角；注释更新
- `TrainController.cs`：仅将 UpdateSection/LeaveSection 访问性提为 public RefreshSection/LeaveSection，逻辑不动
- `RouteManager.cs`：EstablishRoute/DispatchTrain 首行加 `if (DriveModeManager.Instance != null && DriveModeManager.Instance.Mode == ControlMode.Manual)` 守卫+日志
- 日志规范：复用 LogManager，标签 [驾驶]/[ATP]/[信号]/[模式]，不输出坐标大对象
- 爆炸半径：Basic.unity、BasicSceneBuilder、BasicPlayVerifier、北侧演示区、四大面板、F1-F9 全部不动

## 架构设计

```mermaid
graph TD
  Panel[第5面板 LinkagePanel] --> Mode[DriveModeManager 模式单例]
  Panel --> Driver[TrainDriver 手动驾驶+ATP]
  Panel --> Cam[TrainCamera 三视角]
  Mode -->|守卫拦截| RM[RouteManager 联锁自动 原有]
  Mode -->|手动模式直控| Sig[SignalLight X/S1/S2]
  Driver -->|读取灯位 制动曲线| Sig
  Driver -->|岔路选择| TO[Turnout T1/T2]
  Driver -->|占用/出清 RefreshSection| Sec[TrackSection 光带]
  Driver --> Train[CR400AF 复兴号]
  Cam --> Train
  RM -.联锁自动模式照旧.-> Train
```

## 目录结构

在现有工程上增量改进，新代码集中于 Train/Interaction/UI/Core 四处，Editor 增加两个分部：

```
20260725190120/
├── README.md                                  # [MODIFY] 补充第5栏目「信号与列车联动」说明、CR400AF、三视角、模式切换、C键、验证工具
└── Assets/
    ├── Scenes/Demo.unity                      # [MODIFY] 由Builder重建（Basic.unity不动）
    ├── Scripts/
    │   ├── Core/
    │   │   ├── DriveModeManager.cs            # [NEW] 联锁自动/手动驾驶模式单例；模式切换时复位/引导/通知；selectedRouteIndex岔路选择
    │   │   └── SignalLight.cs                 # [MODIFY] 增 manualOverride 与 CycleAspect() 手动变灯；自动模式行为不变
    │   ├── Interlocking/
    │   │   └── RouteManager.cs                # [MODIFY] EstablishRoute/DispatchTrain 加手动模式守卫（仅入口拦截+日志）
    │   ├── Train/
    │   │   ├── TrainController.cs             # [MODIFY] UpdateSection/LeaveSection 提为公共 RefreshSection/LeaveSection 供驾驶复用
    │   │   └── TrainDriver.cs                 # [NEW] 手动驾驶核心：trainPath跟随、手柄目标速度、ATP制动曲线/黄灯限速/冒进报警、折返复位
    │   ├── Interaction/
    │   │   └── TrainCamera.cs                 # [NEW] Orbit/Chase/Cab三视角，与CameraController enabled互斥；Cab支持右拖小幅转头
    │   └── UI/
    │       ├── LinkagePanel.cs                # [NEW] 第5面板运行时绑定：模式/岔路/驾驶台/信号变灯/视角/遥测六区
    │       └── DemoAutoPilot.cs               # [MODIFY] F10→FlyTo(5)；C键循环视角；注释更新
    └── Editor/
        ├── DemoBuilder_FuxingTrain.cs         # [NEW] CR400AF程序建模分部：流线车头/红飘带/前照灯/转向架/受电弓/CabInterior，BuildTrain()同签名
        ├── DemoBuilder_Scene.cs               # [MODIFY] 删除旧方块 BuildTrain()（迁移至新分部）
        ├── DemoBuilder_Main.cs                # [MODIFY] LoadMaterials 增复兴号材质（红/玻璃/前照灯/内饰）
        ├── DemoBuilder_Managers.cs            # [MODIFY] poses扩至6（5=联动演示）；DemoSystem加挂DriveModeManager
        ├── DemoBuilder_UI.cs                  # [MODIFY] BuildMenu names扩为5项（第5项「信号与列车联动」）
        ├── DemoBuilder_Panels.cs              # [MODIFY] 新增 BuildLinkagePanel 六分区构建与接线
        └── LinkagePlayVerifier.cs             # [NEW] GUI自动验证：手动驾驶闭环+ATP停车+冒进报警+三视角截屏，VERIFY PASS后Exit(0)
```

## 关键代码结构

```
public enum ControlMode { Interlocking, Manual }
public class DriveModeManager : MonoBehaviour {
    public static DriveModeManager Instance { get; }
    public ControlMode Mode { get; }
    public int SelectedRouteIndex;              // 0=I道直股 1=1G侧线（岔路选择）
    public event System.Action<ControlMode> OnModeChanged;
    public void SetMode(ControlMode m);
}

public class TrainDriver : MonoBehaviour {
    public float targetSpeed;                   // 手柄滑条 0~15 m/s
    public float CurrentSpeed { get; }
    public bool atpEnabled = true;
    public void SelectRoute(int index);         // 动车前选岔路，走行中拒绝
    public void EmergencyBrake();
    public void ResetToOrigin();                // 折返复位回西端
    public SignalLight NextSignal { get; }      // 遥测：前方信号机
    public float NextSignalDistance { get; }
}

public class TrainCamera : MonoBehaviour {
    public enum ViewMode { Orbit, Chase, Cab }
    public ViewMode Mode { get; }
    public void SetView(ViewMode m);            // 与 CameraController enabled 互斥
    public void CycleView();
}
```

## 设计风格

沿用现有深蓝科技风数字孪生大屏语言（C_Panel半透明深蓝底板、青色标题带、C_Accent高亮），新增内容无缝融入；列车本体为 CR400AF 写实工业风：珍珠白车身+中国红飘带腰线+黑色车窗带。

## 第5面板「信号与列车联动」布局（自上而下六块）

1. **驾驶模式块**：两枚互斥大按钮「联锁自动 / 手动驾驶」，当前模式青色高亮，切换时按钮呼吸微动效；切手动后下方区块亮起可用
2. **岔路选择块**：「I道直股 / 1G侧线」两按钮，选中态青色描边；列车走行中置灰禁用并提示
3. **驾驶台块**：左侧大号速度表（当前速度 m/s 大字 + km/h 换算小字，青绿渐变着色），右侧目标速度手柄滑条（0-15 m/s）；下方「常用制动」「紧急制动（红）」「折返复位」三按钮 + ATP防护 Toggle（开启时青色对勾）
4. **信号手动控制块**：X/S1/S2 三行，每行=信号机名+当前灯位色点（红/黄/绿发光圆点）+「变灯」按钮（红→绿→黄循环）；仅手动模式可用，自动模式整块半透明置灰
5. **视角块**：「外部机位 / 列车跟随 / 驾驶室」三按钮互斥高亮，标注 C 键循环；任何模式下列车走行中均可随时切换第一/第三视角观察（含联锁自动发车）
6. **联动遥测块**：一行实时数据条——当前区段名、前方信号机名+距离（m）、灯位色点着色，0.2s刷新；即"信号控制模拟通过列车运行客观体现"的直接证据

## 驾驶室视角

相机位于车头驾驶位：简化内饰为暗色操纵台盒+前挡风玻璃黑框+顶棚边线，透过前挡看到钢轨、道岔尖轨、信号机迎面接近；右拖可小幅转头；速度变化时视野平稳（阻尼跟随车体无抖动）。

## 交互与动效

按钮 hover 提亮 18%、按压变暗（沿用 MakeButton 既有参数）；模式切换时面板区块淡入淡出（CanvasGroup 0.2s）；相机飞行沿用 SmoothStep 1.6s 缓动；跟随/驾驶室切换为 0.8s 位置阻尼过渡避免硬跳。

## Agent Extensions

### Skill

- **Windows 桌面控制**
- 用途：GUI 验证阶段截取 Play 画面（驾驶室/跟随/面板三视角）、监控 Unity 进程状态、验证结束后清理进程
- 预期结果：获得手动驾驶闭环的截图证据链（ATP红灯停车、驾驶室视角、冒进报警面板），与 [Verify] 日志互证
- **verification-before-completion**
- 用途：交付前结构化审查（新增脚本编译风险、Builder幂等性、机位表索引一致性、模式守卫完整性、README步骤可执行性、现有功能零回归）
- 预期结果：逐项验证证据清单，确认一键重建后新旧功能全部可用