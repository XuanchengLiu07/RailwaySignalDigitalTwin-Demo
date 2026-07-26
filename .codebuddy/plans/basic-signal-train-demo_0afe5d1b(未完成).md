---
name: basic-signal-train-demo
overview: 在现有工程中新增「基础教学场景」：一段直轨道+简化列车+红绿双色信号灯，实现匀速运动、定时/手动信号切换、红灯减速停车/绿灯重启的信号-列车联动闭环，菜单一键搭建，与现有站场Demo并存形成入门→进阶梯度。
todos:
  - id: basic-scripts
    content: 编写Basic教学脚本：BasicTrain匀速、BasicSignal切换、BasicSignalTrainLink联动、BasicHud
    status: pending
  - id: basic-builder
    content: 编写BasicSceneBuilder一键搭建基础教学场景Editor脚本与菜单项
    status: pending
    dependencies:
      - basic-scripts
  - id: basic-verify
    content: 批处理构建并用 [skill:Windows 桌面控制] 截屏验证联动全过程
    status: pending
    dependencies:
      - basic-builder
  - id: basic-docs
    content: README补充基础场景说明，用 [skill:verification-before-completion] 结构化审查
    status: pending
    dependencies:
      - basic-verify
---

## 用户需求

在已完成的「轨道交通信号数字孪生Demo」（完整站场联锁版）基础上，**新增一个可直观感受的基础运行模型**，形成"入门教学版 → 进阶联锁版"的梯度。用户明确给出四块规格：

1. **场景搭建**（纯 Unity）：一段直轨道（长条/方块拼搭）、一列车（简化方块车体即可）、一个信号灯（两个发光球，一红一绿）
2. **列车运动**（C#）：脚本挂在列车上，沿轨道方向匀速移动（最基础的 transform 位移，对应书中第7章脚本知识）
3. **信号灯逻辑**（C#）：定时自动切换（每5秒红绿交替）+ 按键手动切换（空格键）
4. **信号与列车联动**（C#，最有含金量）：列车"感知"信号状态——绿灯正常通行；红灯时减速并停在信号灯前；信号变绿后重新启动（联锁逻辑雏形，体现专业思考）

## 产品概述

独立的「基础教学场景」（Basic.unity），与现有 Demo.unity 并存互不干扰。画面：深蓝科技风极简布局，顶部标题"信号与列车联动教学 Demo"，底部状态条实时显示当前信号状态（红/绿）与列车速度；一条笔直轨道横贯画面，简化列车匀速行驶，轨道旁立着红绿双色信号灯。按空格手动切信号、勾选自动模式每5秒交替、按 R 复位列车。

## 核心功能

- **极简 3D 场景**：程序化生成地面、直轨道（道床+双钢轨）、简化列车（车体+车窗带）、双色信号灯（机柱+红绿发光球）、停止线，复用现有天空盒与光照
- **匀速列车**：`transform` 沿 +X 匀速移动，到终点自动回起点循环演示
- **双色信号灯**：红/绿 Emission 切换，支持空格手动切换与自动模式（5秒交替）
- **信号-列车联动**：列车按"到信号机的有向距离"判定——前方红灯时在制动距离内平滑减速、精准停在停止线前；变绿后平滑加速恢复巡航，全过程车速在 HUD 实时可见
- **极简 HUD**：标题、信号状态、实时车速、操作提示（空格/自动/R）
- **一键搭建**：菜单「Tools → 轨道交通数字孪生 → 一键搭建基础教学场景」零手动操作生成全部内容并保存场景

## 技术栈

- 沿用现有工程：Unity 2022.3 LTS + URP 14、C#、uGUI（Legacy Text/Button/Toggle）、旧版 Input Manager
- 新代码命名空间 `RailTwin.Basic`，与现有 `RailTwin`（进阶版）解耦
- 无第三方插件，不引入 DOTween

## 实现方案

**核心策略：与现有进阶版完全同构的"Editor 一键搭建"模式**。新增独立 Editor 脚本 `BasicSceneBuilder`（不复用 DemoBuilder partial 分部类，但复制其材质创建/URP 配置的成熟写法），菜单项「Tools → 轨道交通数字孪生 → 一键搭建基础教学场景」，输出 `Assets/Scenes/Basic.unity`。验证链路沿用已验证可靠的 `Unity.exe -batchmode -executeMethod` 批处理 + GUI 截屏。

**教学脚本设计原则：极简 + 逐行中文注释**，让用户能对照书中第7章知识（Update、transform、Input.GetKeyDown、协程）逐行读懂，刻意不使用基类继承/事件等进阶写法（YAGNI，教学纯粹性优先）：

- `BasicTrain.cs`（约20行）：`public float speed = 8f`，Update 中 `transform.Translate(Vector3.right * speed * dt)`；越过终点 x=25 时瞬移回起点 x=-25 循环。提供 `currentSpeed` 字段供联动脚本改写（联动脚本直接控制本字段，无需接口）。
- `BasicSignal.cs`（约30行）：`public bool isGreen`，红/绿两个 Renderer 引用 + 亮灭材质切换 `SetGreen()/SetRed()/Toggle()`；`autoMode` 开启时 `InvokeRepeating` 每5秒 Toggle；Update 监听空格键手动 Toggle。
- `BasicSignalTrainLink.cs`（约35行，含金量核心）：引用 signal、train、signalPosX（信号机x坐标）、stopOffset=3m（停止线提前量）、brakeDistance=12m。每帧计算有向距离 `d = signalPosX - stopOffset - train.position.x`：信号红且 `0<d<brakeDistance` → 目标速度按 `cruise * d/brakeDistance` 线性衰减；`d<=0` → 目标速度 0（停车）；信号绿 → 目标速度巡航值。用 `Mathf.MoveTowards(current, target, accel*dt)` 平滑加减速。判定为 O(1)/帧，零性能开销。
- `BasicHud.cs`（约40行）：每0.2s刷新信号状态文本（红/绿着色）、车速文本（F1）、操作说明；自动模式 Toggle 绑定 `BasicSignal.autoMode`。

**检测方案选型说明**：采用"有向距离判定"而非 Trigger 碰撞体——教学上更直观（一眼看懂"车怎么知道灯在前方"），且无 Rigidbody/Collider 配置负担；后续进阶版可对照讲解 Trigger 方案（Demo.unity 已用范围检测，形成教学呼应）。

**相机**：直接复用现有通用 `CameraController`（轨道相机，target/yaw/pitch/distance 参数化），不启用 poses 机位，Builder 配置为轨道侧前方固定俯视角，保留右键旋转/滚轮缩放。

**材质**：红球/绿球各做亮（Emission×4）灭（暗色）2个材质，切换 sharedMaterial 点灯（与进阶版 SignalLight 同手法，保持工程内一致性）。

## 实现要点

- `BasicSceneBuilder` 复用成熟写法：URP 管线检查、材质 `AssetDatabase.CreateAsset` 落盘（存 Assets/Art/Materials/，前缀 M_Basic*）、天空盒引用现有 M_Skybox、平行光+补光、场景保存后写入 EditorBuildSettings
- 信号灯布局：轨道 z=0，信号机 x=10、z=2.5（右侧），灯球面向 -X 来车方向；停止线 x=13 处白色窄条贴地
- HUD 风格沿用现有深蓝科技风（C_Panel/C_Accent 同值），Canvas Scaler 1920×1080
- Builder 幂等：重复执行菜单在新空场景重建，材质资产已存在则直接复用
- 教学注释密度：每个字段/每行关键逻辑配中文注释，文件头注明"对应书中第X章知识点"

## 架构设计

```mermaid
graph TD
  Builder[BasicSceneBuilder Editor脚本] -.一键生成.-> Scene[Basic.unity]
  Scene --> Train[BasicTrain 匀速运动]
  Scene --> Signal[BasicSignal 红绿切换]
  Link[BasicSignalTrainLink 联动判定] -->|读取 isGreen| Signal
  Link -->|改写 currentSpeed| Train
  HUD[BasicHud 状态显示] --> Link
  HUD --> Signal
```

与进阶版关系：两场景独立，脚本零耦合；教学版讲"单车单灯的距离防护"，进阶版讲"多设备联锁进路"，注释中互相指引对照阅读。

## 目录结构

```
20260725190120/
├── README.md                                 # [MODIFY] 补充基础教学场景的打开与演示说明
└── Assets/
    ├── Scenes/Basic.unity                    # [NEW] 由Builder输出
    ├── Scripts/Basic/
    │   ├── BasicTrain.cs                     # [NEW] 列车匀速运动+终点回环（约20行，教学注释）
    │   ├── BasicSignal.cs                    # [NEW] 红绿灯定时/手动切换（约30行）
    │   ├── BasicSignalTrainLink.cs           # [NEW] 联动核心：有向距离判定+平滑减速停车/重启（约35行）
    │   └── BasicHud.cs                       # [NEW] 信号状态/车速/操作提示显示（约40行）
    └── Editor/
        └── BasicSceneBuilder.cs              # [NEW] 菜单「一键搭建基础教学场景」：轨道/列车/信号灯/相机/灯光/HUD生成与连线保存
```

## 关键代码结构

```
public class BasicSignal : MonoBehaviour {
    public bool isGreen;                 // 当前信号状态
    public bool autoMode;                // 自动交替开关
    public float autoInterval = 5f;      // 自动切换间隔
    public void SetGreen(); public void SetRed(); public void Toggle();
}

public class BasicSignalTrainLink : MonoBehaviour {
    public BasicSignal signal;           // 感知的信号机
    public BasicTrain train;             // 被控列车
    public float signalPosX;             // 信号机x坐标
    public float stopOffset = 3f;        // 停止线距信号机距离
    public float brakeDistance = 12f;    // 制动距离（进入即开始减速）
    public float accel = 6f;             // 加/减速度 m/s²
}
```

## Agent Extensions

### Skill

- **Windows 桌面控制**
- 用途：批处理构建后，GUI 打开 Basic 场景进入 Play，通过截屏连拍验证列车运行、信号切换、红灯减速停车、变绿重启的全过程
- 预期结果：获得联动闭环的截图证据链（红灯停车画面+绿灯行驶画面）
- **verification-before-completion**
- 用途：交付前对新增文件做结构化审查（脚本编译风险点、Builder幂等性、场景YAML引用完整性、README步骤可执行性）
- 预期结果：逐项验证证据清单，确保用户点菜单即可复现