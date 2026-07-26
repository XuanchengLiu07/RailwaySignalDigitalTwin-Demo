---
name: 轨道交通信号数字孪生Demo
overview: 基于《Unity数字孪生开发入门与实战》已学内容（第2~8章），在空工作区从零搭建 Unity 2022.3 + URP 的"轨道交通信号数字孪生Demo"：程序化建模车站场景（股道/道岔/信号机/站台/列车），实现四大面板（项目介绍/今日天气/设备交互/信号控制），核心亮点为联锁逻辑模拟——进路办理→道岔转换→信号开放→列车运行→区段占用出清的完整闭环，设备物联数据采用纯软件模拟。
todos:
  - id: project-skeleton
    content: 创建Unity工程骨架：Packages/manifest.json、ProjectSettings、Assets目录与.meta约定
    status: pending
  - id: integrate-assets
    content: 复制书籍天气数据类/sky.hdr/按钮素材，用[skill:多模态内容生成]生成大屏横幅与面板底图
    status: pending
    dependencies:
      - project-skeleton
  - id: device-layer
    content: 实现设备层与数据层：RailDevice基类、信号机/道岔/区段、DeviceManager、MockIoTManager
    status: pending
    dependencies:
      - project-skeleton
  - id: interlocking-train
    content: 实现联锁进路与列车运行：RouteDefinition/RouteManager、TrainController占用出清闭环
    status: pending
    dependencies:
      - device-layer
  - id: interaction-weather
    content: 实现点击交互高亮、CameraRig漫游、天气面板（复用书籍API模式）
    status: pending
    dependencies:
      - device-layer
  - id: scene-builder
    content: 编写DemoSceneBuilder一键搭建：URP配置、程序化场景、全套UGUI大屏、引用连线保存
    status: pending
    dependencies:
      - interlocking-train
      - interaction-weather
      - integrate-assets
  - id: docs-verify
    content: 编写README验收文档，用[skill:verification-before-completion]完成结构化审查收尾
    status: pending
    dependencies:
      - scene-builder
---

## 用户需求

基于《Unity数字孪生开发入门与实战》（胡唯哲）已完成的第2~8章学习成果（URP渲染、PBR材质、C#脚本、UGUI、可视化大屏、天气API、构件交互），从零开发一个"轨道交通信号数字孪生Demo"Unity工程，作为阶段性综合实战项目。

## 产品概述

一个风格化铁路中间站的数字孪生大屏演示程序：3D场景内包含正线IIG、侧线1G、两组道岔（1#、2#）、进站信号机X、出站信号机S1/S2、站台站房与一列动车组；顶部为"轨道交通信号数字孪生大屏"标题，底部四大功能按钮（项目介绍/今日天气/设备交互/信号控制）。核心亮点是联锁闭环演示：办理接车/发车进路→道岔自动转换并锁闭→信号开放→列车运行→区段顺序占用（变红）/出清→信号自动关闭→进路解锁。

## 核心功能

- **三维车站场景**：程序化搭建双线股道、可动道岔、三显示信号机（红/黄/绿发光）、站台站房、风格化列车、天空盒与光照；相机支持环绕/缩放/平移漫游
- **项目介绍面板**：Demo功能与演示流程说明（对应书中第6章）
- **今日天气面板**：复用书籍聚合数据API方案，UnityWebRequest+JsonUtility解析，显示温度/湿度/天气/风向/风力/空气质量（对应第7章）
- **设备交互面板**：射线点击信号机/道岔/轨道区段→高亮→右侧属性面板显示名称、类型、实时状态及模拟物联数据（灯丝电流、缺口值、箱盒温度、轨道电压）（对应第8章）
- **信号控制面板**：接车进路（X→1G）、正线通过进路（X→S2）、发车进路（1G→S1）办理按钮，发车/复位控制，运行日志滚动区，超阈值报警（对应第9章，纯软件模拟替代Arduino）
- **联锁逻辑**：区段空闲检查、道岔位置确认与锁闭、信号开放条件、列车通过后自动关闭信号与解锁进路
- **物联数据模拟**：MockIoT定时生成设备传感器数据，属性面板实时刷新，异常写入日志

## 技术栈

- Unity 2022.3 LTS（ProjectVersion.txt 写 2022.3.34f1c1，Hub 自动适配用户 2022.3.62f3c1）+ URP 14
- C#（.NET Standard 2.1）、uGUI（Canvas + Legacy Button/Text，与书籍一致）、JsonUtility
- 无第三方插件；输入用旧版 Input Manager（activeInputHandler=0）

## 实现方案

**核心策略：Editor引导脚本一键搭建场景**。手写 .unity 场景YAML脆弱易错，改为提供 `DemoSceneBuilder` 编辑器脚本（菜单项"Tools/轨道交通数字孪生/一键搭建场景"），用代码程序化创建：URP管线资产并赋值Graphics/Quality、Linear色彩空间、地面/股道/站台/站房、信号机（灯泡Emission材质）、可动尖轨道岔、列车、全部Runtime组件挂载与引用连线、整套UGUI大屏，最后保存场景到 Assets/Scenes/Main.unity。用户：Unity Hub打开工程→点菜单→Play，零手动搭建。所有脚本/资产生成固定GUID的.meta，保证引用稳定与可复现。

**联锁逻辑**：DeviceManager集中注册全部设备；RouteManager内置3条进路定义（途经区段+道岔位置要求+始端信号机），办理时按序检查→转换→锁闭→开放；列车用Trigger碰撞器与区段Trigger交互实现占用/出清（比距离判定鲁棒），出清末区段后自动解锁。复杂度O(设备数)，每帧仅列车运动，无性能瓶颈。

**复用书籍资产**：天气5个数据类（WeatherData/Result/Realtime/Future/Wid.cs）从配套资源原样复制；sky.hdr天空盒、按钮.png复制入工程（.meta配置sprite）；天气请求代码模式与书中SceneManager一致，API key留const配置位。

**避免技术债**：UI结构、命名、面板切换方式对齐书中第6章模式；设备层用统一基类+字典注册，便于后续扩展新设备类型；不引入ScriptableObject配置表等超出书的复杂度（YAGNI）。

## 实现要点

- 信号机灯光用URP Lit的Emission切换，发光灯泡单独子物体，避免换材质开销
- 高亮采用Emission变色而非描边shader，稳定且无需外部资源
- MockIoT用InvokeRepeating 2s节流刷新，避免每帧随机；日志面板限200行防内存膨胀
- 道岔转换用协程插值旋转，期间禁止重复操作（状态机锁）
- 中文路径（刘轩诚）Unity原生支持，无需处理；README注明天气key申请地址与填写位置

## 架构设计

分层：表现层（UGUI大屏/高亮/相机）→ 应用层（UIManager/RouteManager/MockIoT/WeatherManager）→ 领域层（Signal/Turnout/TrackSection/DeviceManager/Train）→ 基础设施（天气数据类/日志）。

```mermaid
graph TD
  UI[UGUI大屏 UIManager] --> RM[RouteManager 联锁进路]
  UI --> SM[SceneInteraction 点击交互]
  RM --> DM[DeviceManager 设备注册表]
  TR[TrainController 列车] -->|Trigger占用/出清| DM
  IO[MockIoTManager 模拟物联] --> DM
  WM[WeatherManager] --> API[聚合数据API]
  Builder[DemoSceneBuilder Editor脚本] -.一键生成.-> Scene[Main场景]
```

## 目录结构

```
20260725190120/  (工程根: RailSignalDigitalTwin)
├── Packages/manifest.json                    # [NEW] 声明URP14等依赖
├── ProjectSettings/                          # [NEW] ProjectVersion.txt + 最小YAML配置
├── README.md                                 # [NEW] 打开步骤/菜单操作/演示流程/key填写
└── Assets/
    ├── Editor/DemoSceneBuilder.cs            # [NEW] 核心：菜单一键生成URP配置+场景+大屏+连线保存
    ├── Scenes/                               # [NEW] 由Builder输出Main.unity
    ├── Scripts/
    │   ├── Core/{GameManager,DeviceManager,LogManager}.cs      # [NEW] 总控/设备注册/日志
    │   ├── Devices/{RailDevice,SignalMachine,Turnout,TrackSection}.cs # [NEW] 设备基类与三类设备
    │   ├── Interlocking/{RouteDefinition,RouteManager}.cs      # [NEW] 进路定义与办理/锁闭/解锁
    │   ├── Train/{TrainController,TrainPath}.cs                # [NEW] 路径点运行+占用触发
    │   ├── IoT/MockIoTManager.cs              # [NEW] 灯丝电流/缺口/温度模拟+阈值报警
    │   ├── Interaction/SceneInteraction.cs    # [NEW] 射线点击+高亮+属性面板绑定
    │   ├── Camera/CameraRig.cs                # [NEW] 环绕/缩放/平移漫游
    │   ├── UI/{UIManager,DevicePropertyPanel,SignalControlPanel,WeatherPanel,IntroPanel}.cs # [NEW] 四大面板
    │   └── Weather/{WeatherManager,WeatherData,Result,Realtime,Future,Wid}.cs # [NEW] 后5个复制自书籍配套资源
    └── Art/{sky.hdr,按钮.png,生成横幅与底图}      # [NEW] 复制书籍资源+AI生成大屏美术图
```

## 关键代码结构

```
public enum SignalAspect { Red, Yellow, Green }
public enum TurnoutPosition { Normal, Reverse }   // 定位/反位
public enum SectionState { Free, Occupied }

public abstract class RailDevice : MonoBehaviour {
    public string deviceId;      // "X" "1#" "1G"
    public abstract List<KeyValuePair<string,string>> GetProperties(); // 属性面板数据源
}

public class RouteDefinition {
    public string routeName;              // "1G接车进路"
    public string startSignalId;          // 始端信号机
    public string[] sectionIds;           // 途经区段(顺序)
    public Dictionary<string,TurnoutPosition> requiredTurnouts; // 道岔位置要求
    public SignalAspect openAspect;       // 开放显示(正线绿/侧线黄)
}
```

## Agent Extensions

### Skill

- **多模态内容生成**
- 用途：文生图生成大屏标题横幅背景图与面板科技蓝底图各1张，导入Assets/Art并在Builder中配置为Sprite引用
- 预期结果：大屏视觉效果专业美观，素材可被场景搭建脚本直接引用
- **verification-before-completion**
- 用途：收尾阶段对全部交付物做结构化审查（文件完整性、.meta配对、脚本编译风险点、README验收步骤可执行性）
- 预期结果：输出逐项验证证据，确保用户打开工程即可按README完成演示