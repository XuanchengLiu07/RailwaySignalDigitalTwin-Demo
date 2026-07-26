---
name: linkage-panel-enhancement
overview: 改进第五板块「信号与列车联动」：1)增加面板收起/展开按钮解决遮挡问题 2)驾驶室视角下将关键驾驶信息融合为仪表盘UI 3)增强ATP制动的可视化反馈并增加预设演示案例 4)增加手动驾驶道岔方向防护与报警
design:
  architecture:
    framework: html
  styleKeywords:
    - 深色科技风
    - 工业仪表台
    - 数字孪生
    - 功能导向
  fontSystem:
    fontFamily: Roboto
    heading:
      size: 20px
      weight: 700
    subheading:
      size: 17px
      weight: 500
    body:
      size: 16px
      weight: 400
  colorSystem:
    primary:
      - "#00A9DC"
      - "#0A2036"
      - "#1A3A5C"
    background:
      - "#081224"
      - "#030711"
      - "#0E1826"
    text:
      - "#EBF5FF"
      - "#8CB3D9"
      - "#59E6FF"
    functional:
      - "#22C55E"
      - "#FACC14"
      - "#F04444"
      - "#60A5FA"
todos:
  - id: train-driver-safety
    content: TrainDriver 增加道岔方向验证防护 + ATP制动遥测属性 + TrainCamera 视角事件
    status: completed
  - id: cab-dashboard-script
    content: 新建 CabDashboard 驾驶室仪表台脚本（速度/ATP/手柄/信号信息/显隐联动）
    status: completed
    dependencies:
      - train-driver-safety
  - id: linkage-panel-enhance
    content: LinkagePanel 重构：演示案例系统 + 遥测增强 + 道岔状态指示
    status: completed
    dependencies:
      - train-driver-safety
  - id: demo-builder-update
    content: DemoBuilder + PanelManager 更新：创建新UI元素、面板显隐开关并接线
    status: completed
    dependencies:
      - cab-dashboard-script
      - linkage-panel-enhance
---

## 用户需求

针对第五板块「信号与列车联动」的四项改进需求：

1. **控制界面遮挡列车运行画面** — 驾驶运行中三列控制面板大面积遮挡场景，需要增加按钮可随时显隐界面，并支持快捷键操作
2. **驾驶室第一视角 UI 融合** — Cab 视角下控制面板与驾驶舱脱节，需要将关键驾驶控件（速度表/手柄/制动/信号信息）以仪表台形式融合到画面底部，方便驾驶
3. **联锁制动演示不明显** — ATP 制动过程缺乏视觉反馈，无法直观看出是规划好的制动曲线；需要增加可选的演示案例（正确运行 + 错误案例），便于观看学习
4. **手动驾驶无道岔方向防护** — 手动模式下不切换轨道就能直接开车，没有报警或阻止机制

## 产品概述

在现有 Unity 数字孪生 Demo 基础上，对第五板块「信号与列车联动」进行四项功能增强：面板显隐切换、驾驶室仪表台 UI、制动可视化与演示案例系统、道岔方向验证防护。保持既有深色科技风格，提升演示效果与教学价值。

## 核心功能

- 面板一键显隐：浮动小按钮 + H 快捷键，隐藏后全屏观察列车运行
- 驾驶室仪表台（CabDashboard）：Cab 视角自动切换为底部仪表条，含大字速度、ATP 限速、手柄、制动、信号信息
- 演示案例系统：一键设置正确/错误场景（绿灯通行、ATP 防护停车、黄灯限速、ATP 关闭冒进、道岔错误防护），附操作引导
- 道岔方向验证：手动驾驶推手柄前检查道岔位置，不匹配则阻止并报警
- ATP 制动可视化：遥测区显示 ATP 限速、制动状态、距离等关键信息，速度颜色编码

## 技术栈

- Unity 2022.3 LTS + URP
- C# 运行时脚本（RailTwin 命名空间）
- uGUI（Canvas + RectTransform）UI 系统
- Editor 脚本（RailTwin.EditorTools 命名空间，partial class DemoBuilder）

## 实现方案

### 总体策略

在现有架构基础上进行增量改进，不引入新模式。UI 创建沿用 DemoBuilder 工厂方法（MakeRect/MakeButton/MakeLabel/MakeSlider/MakeToggle），运行时绑定沿用 LinkagePanel 的 AddListener 手法，刷新沿用 0.2s 节流模式。

### 功能1：面板显隐切换

在 PanelManager 中增加 panelRoot 引用和 TogglePanels() 方法，通过 SetActive 控制整个 PanelRoot 显隐。在 Canvas 上（PanelRoot 外）创建一个小型浮动按钮，点击切换。Update() 中检测 H 键。隐藏面板时菜单栏仍可见，方便切换面板。

### 功能2：驾驶室仪表台 CabDashboard

新建 `CabDashboard.cs` 脚本和对应 UI 容器。CabDashboard 作为 PanelRoot 的同级节点（Canvas 直接子对象），位于屏幕底部状态栏上方。TrainCamera 增加 `OnViewChanged` 事件，CabDashboard 监听该事件：Cab 模式时显示仪表台并自动隐藏 PanelRoot，非 Cab 模式时隐藏仪表台并恢复 PanelRoot。仪表台包含：大字速度+ATP限速+制动状态（左区）、牵引手柄+制动按钮（中区）、前方信号信息+ATP开关+区段（右区）。

### 功能3：演示案例系统 + 制动可视化

在 LinkagePanel 左列底部（替换原操作提示区域）增加「演示案例」分区，5 个紧凑按钮：

- 案例1「绿灯全程通行」（正确）：I道直股 + X绿 + S1绿 + ATP开
- 案例2「ATP红灯防护停车」（正确）：I道直股 + X绿 + S1红 + ATP开
- 案例3「黄灯限速通过」（正确）：I道直股 + X黄 + S1绿 + ATP开
- 案例4「ATP关闭冒进信号」（错误）：I道直股 + X红 + ATP关
- 案例5「道岔方向错误防护」（错误）：I道直股后故意错办T1道岔 + 推手柄被阻止

每个案例按钮执行：复位列车 → 设置信号/道岔/ATP → 日志输出观察引导。TrainDriver 增加 `AtpLimit`、`BrakeStatus` 属性供 UI 显示。

### 功能4：道岔方向验证防护

TrainDriver 增加 `TurnoutsReady` 属性，检查当前进路所有 TurnoutReq 是否满足。在 SetThrottle() 和 Update() 中，若 TurnoutsReady 为 false 且目标速度大于 0，则将速度钳制为 0 并输出报警日志（仅报一次）。面板上增加道岔状态指示。

### 关键决策与权衡

- CabDashboard 独立脚本而非集成到 LinkagePanel：职责分离，LinkagePanel 已较复杂，CabDashboard 有自己的显隐逻辑和布局
- 面板显隐通过 PanelRoot.SetActive 而非 CanvasGroup：简单直接，SetActive 会停止子对象 Update，但不影响功能（恢复时自动继续）
- 道岔验证在 TrainDriver 而非 DriveModeManager：TrainDriver 直接控制速度，验证逻辑与速度控制同层内聚
- 演示案例在 LinkagePanel 中实现：案例操作涉及 driver、signals、turnouts 等引用，LinkagePanel 已持有这些引用

### 性能与可靠性

- 所有 UI 刷新沿用 0.2s 节流，无额外性能开销
- 道岔验证仅在速度变化时触发，非每帧全量检查
- 冒进/道岔报警使用 HashSet 防重复，避免日志刷屏
- CabDashboard 显隐切换通过 SetActive，隐藏时不消耗 Update

## 架构设计

### 模块关系

```mermaid
graph LR
    subgraph UI层
        PM[PanelManager<br/>+面板显隐]
        LP[LinkagePanel<br/>+演示案例+遥测增强]
        CD[CabDashboard<br/>新: 驾驶室仪表台]
    end
    subgraph 控制层
        DMM[DriveModeManager]
        TD[TrainDriver<br/>+道岔验证+ATP遥测]
        TC[TrainCamera<br/>+OnViewChanged事件]
    end
    subgraph 设备层
        SL[SignalLight]
        TO[Turnout]
        TS[TrackSection]
    end

    PM -->|TogglePanels| PanelRoot[PanelRoot]
    LP -->|SetThrottle/Reset| TD
    LP -->|SetView| TC
    CD -->|监听| TC
    CD -->|读取| TD
    CD -->|读取| SL
    TD -->|验证道岔| TO
    TD -->|ATP限速| SL
    TD -->|区段占用| TS
```

### 数据流

1. 用户按 H 或点击浮动按钮 → PanelManager.TogglePanels() → PanelRoot.SetActive 切换
2. 用户切 Cab 视角 → TrainCamera.SetView(Cab) → OnViewChanged 事件 → CabDashboard 显示 + PanelRoot 隐藏
3. 用户点击案例按钮 → LinkagePanel.SetupDemoCase(n) → 复位列车 + 设置信号/道岔/ATP → 日志引导
4. 用户推手柄 → TrainDriver.SetThrottle() → CheckTurnouts() 验证 → 通过则正常行驶 / 不通过则阻止+报警

## 目录结构

```
Assets/
├── Scripts/
│   ├── Train/
│   │   └── TrainDriver.cs          # [MODIFY] 增加道岔方向验证（TurnoutsReady属性+CheckTurnouts方法）、
│   │                                 #         ATP制动状态遥测属性（AtpLimit/BrakeStatus）、
│   │                                 #         SetThrottle中阻止未验证道岔的行驶
│   ├── Interaction/
│   │   └── TrainCamera.cs          # [MODIFY] 增加 OnViewChanged 事件（Action<ViewMode>），
│   │                                 #         在 SetView() 中触发，供 CabDashboard 监听
│   ├── UI/
│   │   ├── LinkagePanel.cs         # [MODIFY] 增加演示案例按钮处理（SetupDemoCase方法）、
│   │   │                           #         增强遥测显示（ATP限速/制动状态/道岔状态）、
│   │   │                           #         增加面板显隐联动（配合PanelManager）
│   │   ├── CabDashboard.cs         # [NEW] 驾驶室仪表台脚本。监听TrainCamera.OnViewChanged，
│   │   │                           #       Cab模式时显示自身并隐藏PanelRoot，非Cab时恢复。
│   │   │                           #       0.2s节流刷新速度/ATP限速/制动状态/信号信息。
│   │   │                           #       持有cabDash自身RectTransform引用和所有子UI元素引用。
│   │   └── PanelManager.cs         # [MODIFY] 增加panelRoot字段引用、TogglePanels()方法、
│   │                                 #         Update()中H键检测
│   └── Editor/
│       ├── DemoBuilder_Panels.cs   # [MODIFY] BuildLinkagePanel()中增加演示案例按钮区域、
│       │                           #         道岔状态指示器；新增BuildCabDashboard()方法
│       │                           #         创建驾驶室仪表台UI布局（三区域横条）
│       └── DemoBuilder_UI.cs       # [MODIFY] BuildUI()中创建面板显隐浮动按钮、
│                                   #         调用BuildCabDashboard()、
│                                   #         将panelRoot引用传给PanelManager
└── Scripts/UI/
    └── CabDashboard.cs.meta        # [NEW] 元文件（自动生成）
```

## 设计风格

沿用现有深色科技风（数字孪生大屏风格），新增 UI 元素保持视觉一致。所有新增界面元素基于 Unity uGUI 实现。

### 面板显隐按钮

- 位置：屏幕右上角（顶栏下方 16px 处）
- 大小：40x40px 圆角矩形
- 样式：半透明深色底（C_Btn 色系），hover 时高亮为 C_Accent 青色
- 文字：「◀ 面板」（面板显示时）/「▶ 面板」（面板隐藏时）
- 快捷键提示：按钮 tooltip 或文字中标注 H

### 驾驶室仪表台 CabDashboard

- 位置：屏幕底部，紧贴状态栏上方，左右各留 16px 间距
- 高度：约 130px
- 背景：深色半透明（比主面板更深，alpha 0.85），顶部 1px 青色高亮分隔线
- 布局（三区域横条）：
- 左区（28%）：大字速度（48px 白色加粗 m/s），下方 km/h 换算（16px 灰色），ATP 限速值（18px 青色/黄色/红色根据状态变化），制动状态文字（14px）
- 中区（42%）：牵引手柄滑条（加粗轨道 12px 高），下方三个紧凑按钮（常用制动/紧急制动/折返复位）
- 右区（30%）：前方信号机名称+距离+灯位圆点（水平排列），当前区段，ATP 开关（紧凑 Toggle）
- 整体观感类似真实列车 DMI（Driver Machine Interface）

### 演示案例按钮

- 位于 LinkagePanel 左列底部（替换原操作提示区域，提示文字精简为一行）
- 5 个紧凑按钮垂直排列（每个 36px 高，间距 4px）
- 正确案例（1-3）：深蓝底色（C_Btn），文字前加绿色 ● 标记
- 错误案例（4-5）：深红底色（类似紧急制动按钮色），文字前加红色 ● 标记
- 按钮文字简洁：如「1.绿灯通行」「2.ATP红灯停车」「4.冒进信号」

### 遥测增强

- 遥测区域增加 ATP 限速行和制动状态行
- 速度数字颜色编码：绿色=正常行驶、黄色=ATP制动减速中、红色=紧急制动/停车
- 道岔状态指示：绿色✓=道岔就绪 / 红色✗=道岔未开通

### 响应式

- Canvas Scaler 沿用 ScaleWithScreenSize（1920x1080 参考分辨率）
- CabDashboard 使用 anchor 拉伸适配不同宽度