# Unity 项目代码架构与阅读指南（供 AI 助教使用）

> **分析对象**：本仓库中的完整 Unity 工程 `RealityTrainingCamp2026`（Unity 2022.3.6f1c1；`Assets`、`Scenes`、`ProjectSettings`、`Packages` 均在仓库内）。  
> **分析方式**：实际读取 C# 源码、场景/预制体 YAML、Animator Controller/Animation、ProjectSettings 与 Addressables 配置；只读，未修改任何项目文件。生成日期：2026-12-19。  
> **路径约定**：`S/` = `Assets/Scripts/`，路径均相对于工程根目录；行号来自实际文件。  
> **范围**：`Assets` 下共 54 个 `.cs`：43 个手写运行时脚本 + 1 个 Editor 工具 + 1 个 Input System 自动生成封装 + 9 个 DOTween 第三方模块。本报告完整读取并分析 44 个自有脚本；自动生成的 `Assets/Settings/Input_System/PlayerInputControl.cs` 只在输入部分说明；DOTween 模块不展开。未运行 Unity；凡是需要运行/打包才能确认的结论均标为“待验证”。Library/Temp/Obj/Build 等生成目录不纳入分析。  
> **编码注意**：13 个手写脚本是 GBK 编码（`AudioManager、BoarPatrolState、PhysicsCheck、Sign、DataManager、FadeEventSO、SceneLoadEventSO、SceneLoader、TeleportPoint、FadeCanvas、PlayerStatBar、UIManager、CameraControl`），已按 GBK 读取；如果所用的阅读工具不支持 GBK，请先转码，避免把中文注释误判为乱码或文件损坏。

---

## 1. 项目基本信息

### 1.1 Unity 版本与渲染管线

| 项目 | 值 | 依据 |
|---|---|---|
| Unity 版本 | **2022.3.6f1c1**（中国版） | `ProjectSettings/ProjectVersion.txt` |
| 渲染管线 | **URP（Universal Render Pipeline）14.0.8，2D** | `Packages/manifest.json` 中 `com.unity.render-pipelines.universal`；`ProjectSettings/GraphicsSettings.asset` 的 `m_CustomRenderPipeline` 指向 `Assets/Settings/UniversalRP.asset`；`Assets/Settings/Renderer2D.asset` |
| 颜色空间 | Linear（`m_ActiveColorSpace: 1`） | `ProjectSettings/ProjectSettings.asset` |
| Active Input Handling | Input System Package only（`activeInputHandler: 1`） | `ProjectSettings/ProjectSettings.asset` |
| 产品名/公司 | `2DAdventure` / `DefaultCompany` | `ProjectSettings/ProjectSettings.asset` |
| 目标分辨率 | 1920×1080（Web 960×600） | `ProjectSettings/ProjectSettings.asset` |

### 1.2 关键 Package（`Packages/manifest.json`）

| Package | 版本 | 实际用途/证据 |
|---|---|---|
| `com.unity.inputsystem` | 1.6.3 | `PlayerInputControl.inputactions`、自动生成 `PlayerInputControl.cs`；`PlayerController`、`Sign` 使用 |
| `com.unity.cinemachine` | 2.9.7 | `S/Utilities/CameraControl.cs` 使用 `CinemachineConfiner2D`、`CinemachineImpulseSource` |
| `com.unity.addressables` | 1.21.21 | `GameSceneSO.sceneReference`、`S/Transition/SceneLoader.cs` 的 `LoadSceneAsync/UnLoadScene` |
| `com.unity.render-pipelines.universal` | 14.0.8 | URP 管线与 2D Renderer |
| `com.unity.feature.2d` | 2.0.0 | 2D 功能套件 |
| `com.unity.ugui` | 1.0.0 | UI（Image、Slider、Button、EventSystem） |
| `com.unity.textmeshpro` | 3.0.7 | TextMesh Pro 资源随工程存在 |
| `com.unity.timeline` | 1.7.7 | 已安装；自有脚本未见直接使用 |
| `com.unity.visualscripting` | 1.9.4 | 已安装；自有脚本未见直接使用 |
| `com.unity.test-framework` | 1.1.33 | 已安装；未见专门测试脚本（未确认是否有外部测试） |
| `com.unity.collab-proxy`、IDE 包 | 2.12.4 / Rider 3.0.36 / VS 2020.2.29 / VSCode 1.2.5 | 编辑器协作与 IDE 集成 |
| DOTween（非 UPM） | 工程内插件 | `Assets/Plugins/Demigiant/DOTween/`；`FadeCanvas.cs` 用 `DG.Tweening` |

### 1.3 输入配置

- 动作资产：`Assets/Settings/Input_System/PlayerInputControl.inputactions`；生成类 `Assets/Settings/Input_System/PlayerInputControl.cs`。
- `Gameplay` 映射的实际绑定（从此文件解析）：
  - `Move`：WASD / 方向键、手柄左摇杆 / D-pad、`Joystick`、XR 控制器。
  - `Jump`：Space / 手柄 South。
  - `Attack`：J / 手柄 West。
  - `Confirm`：E / 手柄 East。
- 还有 `UI` 映射（由 UGUI/Input System 使用）。
- 注意：滑铲（左 Ctrl 或 C）、走/跑（按住 Shift，默认跑步）、调试读档（L）是**直接读 `Keyboard.current`**，不经过 InputAction 绑定，因此没有手柄等价键。见 `PlayerController.cs:159-163,207-208`、`DataManager.cs:41-47`。

### 1.4 场景及加载关系

| 场景 | GameSceneSO | 类型 | Addressables 地址 | 加载/用途 |
|---|---|---|---|---|
| `Assets/Scenes/Persistent.unity` | 无（不是 GameSceneSO） | 基础常驻场景 | `Persistent`（仅登记在 Scenes 组） | 放置玩家、管理器、UI、音频、相机、EventSystem；**SceneLoader 不加载也不卸载它** |
| `Assets/Scenes/Menu.unity` | `Assets/Data SO/Game Scenes/Menu.asset` | Menu | `Menu` | `SceneLoader.Start()` 首次加载；返回菜单时加载 |
| `Assets/Scenes/Home.unity` | `Assets/Data SO/Game Scenes/Home.asset` | Location（`scenType` 默认 0） | `Home` | **New Game 后加载的第一个关卡**（SceneLoader 的 `firstLoadScene` 指向 Home.asset） |
| `Assets/Scenes/TheFirst.unity` | `Assets/Data SO/Game Scenes/TheFirst.asset` | Location | `TheFirst` | 从 Home 的 Teleport Point 进入 |
| `Assets/Settings/Scenes/URP2DSceneTemplate.unity` | — | 模板 | 不在游戏地址组 | 不是游戏场景 |

**加载关系（实际代码和场景绑定）**：

```
[Persistent：底仓，手动/编辑器启动打开，场景内对象见 §2]
      │ SceneLoader.Start()（SceneLoader.cs:59-63）→ Menu
      ▼
    Menu（Additive）
      │ New Game 按钮 → New Game Event → SceneLoader.NewGame() → Home（firstLoadScene）
      ▼
    Home（Additive）
      │ 交互 Teleport Point（Chest.cs 同接口 IInteractable）→ TheFirst 事件请求
      ▼
    TheFirst（Additive，有 Boar/Bee/Enemy_1 各 1 个）
      │ Teleport → Home
      ▼
    Home / TheFirst
      │ UI “back to menu” 按钮 → BackToMenu Event → Menu
```

- `SceneLoader.OnLoadRequestEvent`（`SceneLoader.cs:105-122`）：当前 `currentLoadedScene` 非空时先 `UnLoadPreviousScene()`，否则直接 `LoadNewScene()`。`UnLoadPreviousScene`（`:123-144`）渐暗、等待 `fadeDuration=0.5`、发 `unloadedSceneEvent`、卸载旧场景、禁用玩家、加载新场景；`LoadNewScene`（`:146-159`）用 `sceneReference.LoadSceneAsync(LoadSceneMode.Additive, true)`。
- `OnLoadCompleted`（`:164-181`）设置 `currentLoadedScene`、把玩家放到目标坐标、启用玩家、渐亮；**只有 Location 场景才触发 `afterSceneLoadedEvent`**（`:178-180`）。
- Addressables 组：`Assets/AddressableAssetsData/AssetGroups/Scenes.asset` 有 `Persistent/TheFirst/Home/Menu` 四个地址；另有 `Enemies.asset`（`Boar`、`Enemy_1`）和 `Built In Data.asset`。
- **构建启动配置不完整**：`ProjectSettings/EditorBuildSettings.asset` 只列出 `Assets/Scenes/TheFirst.unity` 且 `enabled: 0`；没有启用任何构建场景，Persistent 也没有进入 Build Settings。仓库里没有任何脚本加载 Persistent，也没有 `DontDestroyOnLoad`。因此“Persistent 常驻”依赖：把 Persistent 作为编辑器打开/运行的起始场景，且 SceneLoader 从不卸载它；但这套构建启动路径目前没闭环，详见 §7。

### 1.5 主要功能与当前完成度

| 功能 | 当前实现 | 完成度/说明 |
|---|---|---|
| 玩家移动 | 加速度移动、走/跑切换、土狼时间、跳跃缓冲、可变跳高、二段跳、蹬墙跳、贴墙下滑、滑铲、翻转；`PlayerController` | 代码完整；依赖 `PhysicsCheck` 的 Update 检测值 |
| 玩家动画 | `PlayerAnimation` 写 Animator 参数/触发器；`Player.controller` 含 Idle/Run/Walk/Jump/Land/Attack1-3/Hurt/Dead/Slide | 攻击三连的转换/选择由 Animator Controller 决定（未在代码中硬编码） |
| 玩家战斗 | 三个攻击动画分别激活 `Attack Area/Attack1..3`；伤害 10/10/20；命中后敌人受伤/死亡；玩家受击、击退、无敌 2 秒、死亡/GameOver | 受击和死亡由 `Character` UnityEvent 接线驱动，不是代码直接 new 调用 |
| 敌人 AI | `Enemy` 状态机（Patrol/Chase）；Boar、Bee、Enemy_1 三套状态 | Enemy_1 有 Chase 内的攻击计时；Boar/Bee 没有独立攻击状态，接触/触发伤害 |
| 场景/关卡 | Menu → Home ⇄ TheFirst；Addressables Additive 加载；渐入渐出 | 运行逻辑在代码中；构建启动配置未完成（§7） |
| 交互 | `Sign` + Confirm；Chest、SavePoint、TeleportPoint 实现 `IInteractable` | 可用；Chest/SavePoint 的 `isDone` 不进入存档 |
| UI | 菜单、HUD 血条、暂停/设置面板、音量滑条、GameOver 面板、返回菜单 | 菜单“Continue”没有存档时无效果；断电/重启后无存档 |
| 音频 | BGM/FX 通过 SO 事件；主音量混音器；暂停时同步 UI | 运行时逻辑完整；BGM/FX 走同一套事件总线 |
| 存档 | SavePoint 触发内存快照；Player/SceneLoader 实现 `ISaveable`；DataManager 保存/读取 | **仅内存**，不写磁盘；细节与缺口见 §7 |
| 相机 | CinemachineConfiner2D 跟随场景 Bounds；受击/敌人伤害触发震屏 | 需要在场景中找 tag `Bounds` |
| 电量/技能 | `powerImage` 字段存在，`power` 相关保存代码被注释；`NPCState.Skill` 未使用 | 未实现/预留 |
| 工程构建 | 见 §1.4 与 §7 | **未闭环（需修复）** |

---

## 2. 项目目录与场景结构

### 2.1 目录概览

```
Assets/
  Scenes/                 Home.unity, Menu.unity, Persistent.unity, TheFirst.unity
  Scripts/
    Audio/                AudioDefination.cs, AudioManager.cs
    Enemy/                Enemy.cs + BaseState.cs + Boar/Bee/Enemy_1 及其巡逻/追击状态脚本
    General/              Attack.cs, AttackFinish.cs, Character.cs, Chest.cs, PhysicsCheck.cs
    Player/               PlayerController.cs, PlayerAnimation.cs, HurtAnimation.cs, Sign.cs
    "Save Load"/          Data.cs, DataDefinition.cs, DataManager.cs, ISaveable.cs, SavePoint.cs
    ScriptableObject/     7 个事件/场景 SO 类
    Transition/           SceneLoader.cs, TeleportPoint.cs
    UI/                   FadeCanvas.cs, Menu.cs, PlayerStatBar.cs, UIManager.cs
    Utilities/            CameraControl.cs, Enums.cs, IInteractable.cs
  Editor/BoarMigration.cs  （仅编辑器菜单工具）
  Data SO/Events/          16 个事件资产
  Data SO/Game Scenes/     Home.asset, Menu.asset, TheFirst.asset
  Animations/Player/       Player.controller + blue*.anim
  Animations/Enemy/        Bee/Boar/Enemy_1 的 controller 与动画
  Prefabs/                 Bee.prefab, Boar.prefab, Enemy_1.prefab
  AddressableAssetsData/   AssetGroups/Scenes.asset, Enemies.asset, Built In Data.asset
  Settings/                UniversalRP.asset, Renderer2D.asset, Input_System/, Audio Mixer/ 等
  Docs/                    00~06 学习文档（不是运行时依赖）
```

### 2.2 Persistent 场景内的运行时对象

| 对象 | 组件（自有脚本） | 关键序列化字段/绑定 |
|---|---|---|
| `Player` | `PlayerController, PhysicsCheck, PlayerAnimation, Character, AudioDefination, DataDefinition`；另有 SpriteRenderer、Animator、Rigidbody2D、CapsuleCollider2D | Player 层 = 7；`Character.maxHealth=100`、`invulnerableDuration=2`；`DataDefinition.persistentType=ReadWrite`；子物体见下 |
| `Player/Attack Area/Attack1..3` | 每个：`Attack` + `AudioDefination` + 触发器 Collider | 攻击子物体默认 `m_IsActive: 0`；`Attack.damage` 分别 10 / 10 / 20；`AudioDefination.playOnEnable=1`、FX 事件；由攻击动画的 `m_IsActive` 曲线开关 |
| `Player/Sign` | `Sign` + `AudioDefination` | `playerTrans=Player`，`signSprite`；FX 事件、Confirm 音效 |
| `SceneLoad Manager` | `SceneLoader` + `DataDefinition` | `loadEventSO=Scene Load Event SO`；`newGameEvent=New Game Event`；`backToMenuEvent=BackToMenu Event`；`afterSceneLoadedEvent=AfterSceneLoaded Event`；`fadeEvent=Fade Event SO`；`unloadedSceneEvent=Scene Unloaded Event SO`；`firstLoadScene=Home.asset`；`menuScene=Menu.asset`；`fadeDuration=0.5` |
| `Audio Manager` | `AudioManager`（+ AudioSource ×2、AudioMixer） | `FXEvent=FX Audio Event SO`、`BGMEvent=BGM Audio Event SO`、`volumeEvent=VolumeChange Event SO`、`pauseEvent=Pause Event SO`、`syncVolumeEvent=Sync Volume Event`；`bgmClip` |
| `DataManager` | `DataManager` | `saveDataEvent=SaveData Event`、`loadDataEvent=LoadData Event` |
| `UI Manager` | `UIManager` | `healthEvent=Character Event SO`、`unloadedSceneEvent=Scene Unloaded Event SO`、`loadDataEvent=LoadData Event`、`gameOverEvent=GameOver Event`、`backToMenuEvent=BackToMenu Event`、`syncVolumeEvent=Sync Volume Event`、`pauseEvent=Pause Event SO`；`playerStatBar`、`gameOverPanel`、`restartBtn`、`settingsBtn`、`pausePanel`、`volumeSlider` |
| `Player State Bar`（Canvas 下） | `PlayerStatBar` | `healthImage`、`healthDelayImage`、`powerImage`；初始 `m_IsActive: 0`，场景加载事件里按 Location/Menu 开关 |
| `Fade Canvas` | `FadeCanvas` | `fadeEvent=Fade Event SO`、`fadeImage` |
| `Virtual Camera` | `CameraControl`（+ Cinemachine 组件） | `afterSceneLoadedEvent=AfterSceneLoaded Event`、`cameraShakeEvent=Camera Shake Event`、`impulseSource` |
| `EventSystem` | UGUI EventSystem | 供 `Menu.OnEnable`、`UIManager.OnGameOverEvent` 选择按钮 |

> 以上绑定均来自 `Assets/Scenes/Persistent.unity` 的 YAML（如 `Character` 的 OnTakeDamage/OnDie UnityEvent、各组件字段），不是仅凭类名推断。

### 2.3 其他场景关键对象

- **Menu**：`Menu`（`Menu.cs`）挂在 `Menu Canvas`；按钮 `New Game → New Game Event`、`Continue → LoadData Event`、`Exit → Menu.ExitGame`（inspector 绑定）；场景中有主相机、背景、平台等 UI/装饰对象。菜单脚本 `OnEnable` 把 EventSystem 选中项设为 `newGameButton`。
- **Home**：`Teleport Point`（`TeleportPoint`，tag=`Interactable`；`sceneToGo=TheFirst.asset`）；`Spike`（`Attack`）；`Water`（tag=`Water`，`Character.OnTriggerStay2D` 处理）；无敌人预制体实例。
- **TheFirst**：`Teleport`（`TeleportPoint`，tag=`Interactable`，`sceneToGo=Home.asset`）；`Chest_1`（`Chest` + tag=`Interactable`）；`Save Point Rock`（`SavePoint` + tag=`Interactable`）；`BGM`（`AudioDefination`，`playOnEnable=1`，BGM Audio Event）；`Spike`（`Attack`）；`Water`；预制体实例：`Bee`、`Boar`、`Enemy_1` 各 1 个；另有 `Bounds`（tag `Bounds`，供 `CameraControl` 的 Cinemachine Confiner 使用）。
- TagManager：自定义 tags `Bounds, Water, Interactable`；Layer 4=Water、5=UI、6=Ground、7=Player、8=Enemy。敌人 `attackLayer` 的 `m_Bits=128` 即 Player 层（7），所以 `FoundPlayer/PlayerInRange` 只检测 Player 层。
- 动画资产：`Player.controller` 3 处引用 `AttackFinish`、1 处引用 `HurtAnimation`；`blueAttack1/2/3.anim` 用 `m_IsActive` 曲线开关 `Attack Area/Attack1/2/3`（`blueAttack1.anim:63-64`、`blueAttack2.anim:45-46`、`blueAttack3.anim:63-64`）；`enemy1Attack.anim:63-64` 开关 `Attack Area/Attack1`。三个敌人的死亡动画都带 `functionName: DestroyAfterAnimation` 事件，`Enemy.OnDie` 另有 1.5 秒兜底销毁。
- `Docs/` 下有 `00_从这里开始.md` 到 `06_给ChatGPT的项目说明书.md`，是学习辅助文档；本报告结论优先以源代码、场景 YAML 与配置为依据。

---

## 3. C# 脚本分类清单

> `S/` = `Assets/Scripts/`。共 43 个手写运行时脚本 + 1 个 Editor 工具。下表列出每个自有脚本的路径、类名、职责、关键成员、依赖与调用/读取者。关键行号在 §5/§7 进一步给出。

### 3.1 玩家与通用系统

| 文件（类） | 主要职责、重要字段/方法 | 依赖及调用/读取者 |
|---|---|---|
| `S/Player/PlayerController.cs` (`PlayerController`) | 玩家主控：读取输入、移动/跳跃/滑墙/滑铲、翻转、受伤/死亡状态标志、监听场景加载/读档事件。重要字段 `inputControl, rb, physicsCheck, playerAnimation, coll, walkSpeed=2, runSpeed=6.5, jumpForce=16.5, doubleJumpForce=14.5, wallJumpForce=15, hurtForce=8, isHurt/isDead/isAttack/isSlide`；方法 `Awake, OnEnable, OnDisable, Update, FixedUpdate, Move, TryStartSlide, SlideMove, EndSlide, OnJumpPressed/Released, UpdateJumpTimers, HandleJump, PerformJump, PlayerAttack, GetHurt, PlayerDead, CheckState`（109-394） | 依赖 Input System（`PlayerInputControl`）、`PhysicsCheck`、`PlayerAnimation`、`Rigidbody2D`、`CapsuleCollider2D`、场景/读档事件 SO。被 InputAction 回调调用；被 `Character` 的 UnityEvent 调用 `GetHurt/PlayerDead`；`is*` 标志被 `PlayerAnimation`、Animator 状态行为读取 |
| `S/Player/PlayerAnimation.cs` (`PlayerAnimation`) | 每帧把移动/状态同步到 Animator；`SetAnimation()` 设置 `velocityX/velocityY/isGround/isDead/isAttack/isSlide`（26-35）；`PlayHurt()` 触发 `hurt`；`PlayAttack()` 触发 `attack`（37-45） | 依赖 Animator、Rigidbody2D、`PhysicsCheck`、`PlayerController`。`Update` 每帧调用；`PlayerController.PlayerAttack` 调用 `PlayAttack`；场景中 `Character.OnTakeDamage` 的 UnityEvent 调用 `PlayHurt` |
| `S/Player/HurtAnimation.cs` (`HurtAnimation : StateMachineBehaviour`) | 玩家受伤动画状态退出时把 `PlayerController.isHurt` 置 false（OnStateExit, 20-23） | 由 `Player.controller` 状态机调用；读写 `PlayerController` |
| `S/Player/Sign.cs` (`Sign`) | 交互提示与确认：Trigger 检测 tag `Interactable`，`Confirm` 按下时调用 `targetItem.TriggerAction()` 并播音频；设备动作开始时切换键盘/PS 图标（61-81）。字段 `playerInput, playerTrans, signSprite, targetItem, canPress`；方法 `Awake, OnEnable, OnDisable, Update, OnConfirm, OnActionChange, OnTriggerStay2D, OnTriggerExit2D` | 依赖自己的 `PlayerInputControl`、`IInteractable`、`AudioDefination`。调用方：场景中 tag Interactable 的 `Chest/SavePoint/TeleportPoint` 通过 Trigger 被它发现；确认时由它调用目标 `TriggerAction` |
| `S/General/Character.cs` (`Character : MonoBehaviour, ISaveable`) | 角色属性与生命：`maxHealth/currentHealth/invulnerableDuration/invulnerable`；`NewGame, Start, HealFull, Update, OnTriggerStay2D(Water), TakeDamage(Attack), TriggerInvulnerable, GetDataID/GetSaveData/LoadData`；事件 `OnHealthChange(Character)`、`OnTakeDamage(Transform)`、`OnDie()` | 被 `Attack.OnTriggerStay2D` 调用 `TakeDamage`；被 `SavePoint.TriggerAction` 调用 `HealFull`；`DataManager` 通过 `ISaveable` 调 `GetSaveData/LoadData`；`UIManager` 读取 `currentHealth/maxHealth`；UnityEvent 在场景/预制体中接到 `Enemy.OnTakeDamage/OnDie`、`PlayerController.GetHurt/PlayerDead`、`PlayerAnimation.PlayHurt` 以及事件 SO |
| `S/General/Attack.cs` (`Attack`) | 伤害触发体：字段 `damage, attackRange, attackRate`；`OnTriggerStay2D` 对碰到的 `Character` 调 `TakeDamage(this)`（13-17） | 依赖 `Character`；挂在玩家 `Attack Area/Attack1..3` 与敌人（Bee/Boar/Enemy_1 及 Enemy_1/Attack1）。`attackRange/attackRate` 在运行时代码中未被读取（`BoarMigration` 编辑器只读 `attackRange` 做比较日志） |
| `S/General/AttackFinish.cs` (`AttackFinish : StateMachineBehaviour`) | 进入攻击动画状态时置 `PlayerController.isAttack=true`，退出时置 false（OnStateEnter 8-11, OnStateExit 20-23） | 由 `Player.controller` 的状态机行为调用；读写 `PlayerController.isAttack` |
| `S/General/PhysicsCheck.cs` (`PhysicsCheck`) | 用 `Physics2D.OverlapCircle` 每帧检测地面/左右墙；字段 `manual, bottomOffset, leftOffset, rightOffset, checkRaduis, groundLayer, isGround, touchLeftWall, touchRightWall`；方法 `Awake, Update, Check, OnDrawGizmosSelected` | 依赖 `CapsuleCollider2D`、LayerMask；更新结果被 `PlayerController`、`PlayerAnimation`、`Enemy` 及各敌人状态读取；`manual=false` 时 Awake 自动计算左右偏移 |
| `S/General/Chest.cs` (`Chest : IInteractable`) | 宝箱交互：`isDone`、开/关 Sprite；`TriggerAction()` 首次调用后换图、`isDone=true`、tag 改为 `Untagged`（25-40） | 被 `Sign` 通过 `IInteractable` 调用；`OnEnable` 恢复 sprite；`isDone` 不进存档 |

### 3.2 敌人与状态机

| 文件（类） | 主要职责、重要字段/方法 | 依赖及调用/读取者 |
|---|---|---|
| `S/Enemy/Enemy.cs` (`Enemy`) | 敌人基类：组件缓存、巡逻/追击状态持有与切换、移动、检测玩家、计时器、受伤/死亡、飞行敌人辅助。字段分四组：基础 `normalSpeed, chaseSpeed, currentSpeed, faceDir, attacker, hurtForce`；检测 `centerOffset, checkSize, checkDistance, attackLayer`；飞行/范围 `patrolRange, stingRange, verticalRange, verticalSpeed`；计时 `waitTime, waitTimeCounter, wait, lostTime, lostTimeCounter`；状态 `isHurt, isDead, currentState, patrolState, chaseState`。方法 `Awake, OnEnable, Update, FixedUpdate, Move, TimeCounter, FoundPlayer, TurnAtPatrolBoundary, BounceAtWall, IsBlocked, ResetBlockedTimer, FlipFacing, FaceTowards, HoldHorizontal, InPatrolRange, IsInPatrolRange, HomeY, PlayerInRange, SwitchState, OnTakeDamage, OnHurt, OnDie, DestroyAfterAnimation` | 依赖 Animator、Rigidbody2D、`PhysicsCheck`。状态脚本通过 `currentEnemy` 调用它的字段/方法；`Update` 调 `currentState.LogicUpdate`、`FixedUpdate` 调 `PhysicsState`；`Character` 的 UnityEvent 在三个敌人预制体中调用 `OnTakeDamage/OnDie`；预制体数值：Boar/Bee maxHealth 50，Enemy_1 maxHealth 200；normalSpeed 100~120、chaseSpeed 240~300；attackLayer=Player 层 |
| `S/Enemy/BaseState.cs` (`BaseState`) | 抽象状态基类：`protected Enemy currentEnemy`；`OnEnter(Enemy), LogicUpdate(), PhysicsUpdate(), OnExit()` | 被所有 Patrol/Chase 状态类继承；由 `Enemy` 的 `currentState` 驱动 |
| `S/Enemy/Boar.cs` (`Boar : Enemy`) | 只重写 `Awake`：`base.Awake()` 后 new `BoarPatrolState`、`BoarChaseState` | 由 `Boar.prefab` 上挂的组件实例化；无独立攻击状态，接触伤害来自预制体上的 `Attack` |
| `S/Enemy/BoarPatrolState.cs` (`BoarPatrolState : BaseState`) | 进入：速度=normalSpeed、`anim.SetBool("walk",true)`；Logic：`FoundPlayer()` → `SwitchState(Chase)`；离地或朝墙 → `wait=true`、`walk=false`；OnExit 只 Debug.Log（37） | 由 `Enemy.Update` 调用；读取 `Enemy.FoundPlayer/physicsCheck/faceDir/anim`；第 17 行有 TODO 注释（逻辑实际已实现） |
| `S/Enemy/BoarChaseState.cs` (`BoarChaseState : BaseState`) | 进入：速度=chaseSpeed、`anim.SetBool("run",true)`；Logic：`lostTimeCounter<=0` → Patrol；离地/朝墙时翻转 localScale；**没有主动朝玩家转向** | 由 `Enemy.Update` 调用；OnExit 把 `run` 置 false |
| `S/Enemy/Bee.cs` (`Bee : Enemy`) | 只重写 `Awake`：new `BeePatrolState`、`BeeChaseState` | 由 `Bee.prefab` 实例化；根对象 `Attack` 造成接触伤害；`patrolRange=5` |
| `S/Enemy/BeePatrolState.cs` (`BeePatrolState : BaseState`) | 进入：normalSpeed、恢复水平移动；Logic：FindPlayer→Chase，然后 `BounceAtWall`、`TurnAtPatrolBoundary`、`IsBlocked→FlipFacing` | 由 `Enemy.Update` 调用；读取 Enemy 的 `patrolRange` 与 PhysicsCheck |
| `S/Enemy/BeeChaseState.cs` (`BeeChaseState : BaseState`) | 飞行追击：OnEnter 先找 `PlayerController`（缓存 player/playerCollider）；Logic 处理丢失玩家、贴身/超出巡逻范围时 `HoldHorizontal`、撞墙/边界/卡住时掉头、朝玩家 `FaceTowards`、设置 Animator `attack` bool；PhysicsUpdate 在出生高度 ±verticalRange 内竖直跟随并 Raycast 避地；OnExit 清 `attack`、恢复水平、vy=0 | 被 `Enemy.Update/FixedUpdate` 调用；依赖 PlayerController、PhysicsCheck（Raycast 用 groundLayer）；无独立伤害方法，伤害来自预制体上的 `Attack` |
| `S/Enemy/Enemy_1.cs` (`Enemy_1 : Enemy`) | 近战敌人参数：`attackRange=0.8, attackDuration=0.6667, attackCooldown=1.2`；Awake 设置 `Enemy_1PatrolState/Enemy_1ChaseState` | 由 `Enemy_1.prefab` 实例化；`Attack`（根）与子物体 `Attack Area/Attack1` 均带 `Attack`（伤害 5） |
| `S/Enemy/Enemy_1PatrolState.cs` (`Enemy_1PatrolState : BaseState`) | 进入：normalSpeed、walk=true；Logic：死亡直接返回；FoundPlayer→Chase；边缘/朝墙→wait=true、walk=false | 由 `Enemy.Update` 调用；读取 `Enemy.isDead` |
| `S/Enemy/Enemy_1ChaseState.cs` (`Enemy_1ChaseState : BaseState`) | 进入：chaseSpeed、walk=true；Logic：死亡返回；`attackTimer>0` 时原地等待并计时，结束后恢复 chaseSpeed/walk；`lostTimeCounter<=0`→Patrol；冷却递减；边缘/撞墙翻转；冷却结束、未受伤且 `PlayerInAttackRange()` 时 `StartAttack()`：停速、关 walk、`anim.SetTrigger("attack")`、设置计时；OnExit 清 `attackTimer`、恢复 chaseSpeed | 由 `Enemy.Update` 调用；`PlayerInAttackRange()` 用 `Physics2D.BoxCast`（Enemy 的 `centerOffset/checkSize/faceDir/attackRange/attackLayer`）；攻击实际命中由 Animation 激活的 `Attack` 组件或根 `Attack` 完成 |

### 3.3 场景、UI、音频、存档、事件与工具

| 文件（类） | 主要职责、重要字段/方法 | 依赖及调用/读取者 |
|---|---|---|
| `S/Audio/AudioDefination.cs` (`AudioDefination`) | 音频触发组件：`playAudioEvent`（PlayAudioEventSO）、`audioClip`、`playOnEnable`；`OnEnable` 可选播放；`PlayAudioClip()` 调 `playAudioEvent.RaiseEvent(audioClip)`（21-24） | 被 `PlayerController.PerformJump`、`Sign.OnConfirm` 直接调用；攻击子物体 `Attack1..3` 及 Enemy_1/Attack1 通过激活 GameObject 触发 `OnEnable`（playOnEnable=1）；被 `AudioManager.OnFXEvent` 接收 |
| `S/Audio/AudioManager.cs` (`AudioManager`) | 音频总线：监听 FX/BGM/音量/暂停；`Start` 播初始 `bgmClip`；OnFX/OnBGM 设置 clip+Play；OnVolume 写 `mixer.SetFloat("MasterVolume", amount*100-80)`；OnPause 读取 MasterVolume 并 Raise syncVolumeEvent（32-80） | 依赖 `AudioSource`×2、`AudioMixer`、5 个事件 SO；在 Persistent 中由序列化字段绑定；被 `AudioDefination`、`UIManager`（pause/sync）间接驱动 |
| `S/Transition/SceneLoader.cs` (`SceneLoader : ISaveable`) | 场景切换中心：`playerTrans, firstPosition, menuPosition, fadeDuration`、场景/事件 SO 字段、`currentLoadedScene, sceneToLoad, positionToGo, fadeScreen, isLoading`；`Start/OnEnable/OnDisable/OnBackToMenuEvent/NewGame/OnLoadRequestEvent/UnLoadPreviousScene/LoadNewScene/OnLoadCompleted/GetDataID/GetSaveData/LoadData` | 依赖 Addressables、GameSceneSO、事件 SO、`DataManager/ISaveable`；被 `SceneLoadEventSO`、`New Game Event`、`BackToMenu Event` 触发；`DataManager.Load` 会调用它的 `LoadData`；由 Persistent 场景序列化绑定 |
| `S/Transition/TeleportPoint.cs` (`TeleportPoint : IInteractable`) | 字段 `loadEventSO, sceneToGo, positionToGo`；`TriggerAction()` 调 `loadEventSO.RaiseLoadRequestEvent(sceneToGo,positionToGo,true)`（13-18） | 实现 `IInteractable`，由 `Sign.OnConfirm` 调用；场景中 tag=Interactable |
| `S/UI/FadeCanvas.cs` (`FadeCanvas`) | 监听 FadeEventSO，用 DOTween `fadeImage.DOBlendableColor(target,duration)` 做渐变（25-28）；`fadeIn` 参数当前未使用 | 依赖 DOTween、Image、FadeEventSO；被 `SceneLoader` 的 FadeIn/FadeOut 间接驱动 |
| `S/UI/Menu.cs` (`Menu`) | 菜单：`newGameButton`；`OnEnable` 选中按钮；`ExitGame()` 调 `Application.Quit()` | 依赖 EventSystem、UGUI；由 Menu 场景的 `Menu Canvas` 挂载；按钮 Exit 通过 inspector 调用 |
| `S/UI/PlayerStatBar.cs` (`PlayerStatBar`) | 血条 UI：`healthImage, healthDelayImage, powerImage`；`Update` 让延迟血条向当前血条递减；`OnHealthChange(float)` 设置 `healthImage.fillAmount` | 被 `UIManager.OnHealthEvent` 调用；`healthImage/healthDelayImage` 由 Persistent 场景绑定；`powerImage` 未被代码引用 |
| `S/UI/UIManager.cs` (`UIManager`) | 监听 blood/event/场景 UI：维护 `playerStatBar, gameOverPanel, restartBtn, settingsBtn, pausePanel, volumeSlider`；`Awake` 给 settingsBtn 绑 `TogglePausePanel`；`OnEnable/OnDisable` 订阅/退订 6 个事件；`OnHealthEvent(Character)` 计算血量比例；`OnGameOverEvent` 显示面板并选 Restart；`TogglePausePanel` 切换暂停面板/Time.timeScale 并 Raise pauseEvent；`OnUnLoadedSceneEvent` 按场景类型开关血条 | 依赖事件 SO、UGUI、EventSystem、`PlayerStatBar`、`AudioManager`（通过事件）；由 Persistent 场景绑定 |
| `S/ScriptableObject/CharacterEventSO.cs` (`CharacterEventSO`) | `UnityAction<Character> OnEventRaised`；`RaiseEvent(Character)` | 血量事件资产；`Character.OnHealthChange` 的 inspector UnityEvent 调用其 `RaiseEvent`；`UIManager` 订阅 |
| `S/ScriptableObject/VoidEventSO.cs` (`VoidEventSo`) | `UnityAction OnEventRaised`；`RaiseEvent()` | 多个 Void 事件资产（NewGame、SaveData、LoadData、GameOver、BackToMenu、Pause、Camera Shake、AfterSceneLoaded 等）的脚本类型 |
| `S/ScriptableObject/FloatEventSO.cs` (`FloatEventSO`) | `UnityAction<float> OnEventRaised`；`RaiseEvent(float)` | VolumeChange、Sync Volume 事件类型 |
| `S/ScriptableObject/PlayAudioEventSO.cs` (`PlayAudioEventSO`) | `UnityAction<AudioClip> OnEventRaised`；`RaiseEvent(AudioClip)` | FX/BGM 音频事件类型 |
| `S/ScriptableObject/SceneLoadEventSO.cs` (`SceneLoadEventSO`) | `UnityAction<GameSceneSO,Vector3,bool> LoadRequestEvent`；`RaiseLoadRequestEvent` | 用两个资产：`Scene Load Event SO` 由 `SceneLoader`/`TeleportPoint` 触发、`SceneLoader`/`PlayerController` 订阅；`Scene Unloaded Event SO` 由 `SceneLoader` 触发、`UIManager` 订阅 |
| `S/ScriptableObject/FadeEventSO.cs` (`FadeEventSO`) | `UnityAction<Color,float,bool> OnEventRaised`；`FadeIn/FadeOut/RaiseEvent` | `SceneLoader` 调 FadeIn/FadeOut；`FadeCanvas` 订阅 |
| `S/ScriptableObject/GameSceneSO.cs` (`GameSceneSO`) | `SceneType scenType`、`AssetReference sceneReference` | 三个资产：Home（Location）、Menu（Menu）、TheFirst（Location）；`SceneLoader`/`UIManager`/`TeleportPoint` 读取 |
| `S/Save Load/Data.cs` (`Data`) | 内存存档结构：`sceneToSave`、`Dictionary<string,Vector3> characterPosDict`、`Dictionary<string,float> floatSaveData`；`SaveGameScene(GameSceneSO)` 用 `JsonUtility.ToJson`；`GetSaveScene()` 反序列化创建新 SO | 被 `DataManager`、`Character.GetSaveData/LoadData`、`SceneLoader.GetSaveData/LoadData` 使用 |
| `S/Save Load/DataDefinition.cs` (`DataDefinition`) | 角色/对象 ID 与持久化类型：`ID`、`persistentType`；`OnValidate()` 在 ReadWrite 且 ID 为空时生成 GUID，否则清空 ID | 被 `Character`、`SceneLoader` 通过 `GetComponent<DataDefinition>()` 读取；Player、SceneLoad Manager、三个敌人 Prefab 都有 |
| `S/Save Load/DataManager.cs` (`DataManager`) | 单例（`instance`）与存档注册表；字段 `saveDataEvent, loadDataEvent, saveableList, saveData`；`Awake` 创 Data；`OnEnable/OnDisable` 订阅/退订事件；`Update` 按 L 调试读档；`RegisterSaveData/UnRegisterSaveData/Save/Load` | 依赖事件 SO、`ISaveable`；`Character`/`SceneLoader` 的 `OnEnable` 注册、`OnDisable` 注销；`SavePoint` 等触发事件间接调用 `Save` |
| `S/Save Load/ISaveable.cs` (`ISaveable`) | 接口：`GetDataID/GetSaveData/LoadData`；默认接口方法 `RegisterSaveData/UnRegisterSaveData` 调 `DataManager.instance` | 实现者：`Character`、`SceneLoader` |
| `S/Save Load/SavePoint.cs` (`SavePoint : IInteractable`) | 存档点交互：`saveDataEvent, spriteRenderer, lightObj, darkSprite, lightSprite, isDone`；`TriggerAction()` 首次触发时点亮、调用 `PlayerController` 的 `Character.HealFull()`、Raise SaveData、tag 改 Untagged（28-44） | 被 `Sign.OnConfirm` 调 `TriggerAction`；触发 `DataManager.Save`；`isDone` 不进存档 |
| `S/Utilities/CameraControl.cs` (`CameraControl`) | 监听 afterSceneLoaded 与 cameraShake：`GetNewCameraBounds` 找 tag `Bounds` 的 Collider 赋给 `CinemachineConfiner2D` 并 `InvalidateCache`；震屏调用 `impulseSource.GenerateImpulse()` | 依赖 Cinemachine；由 Persistent 中 Virtual Camera 挂载；场景 Bounds 对象存在时有效 |
| `S/Utilities/Enums.cs` (`NPCState/SceneType/PersistentType`) | 枚举：Patrol/Chase/Skill；Location/Menu；ReadWrite/DoNotPersist | `NPCState` 被 Enemy 状态机使用（Skill 未使用）；`SceneType` 被 SceneLoader/UIManager/GameSceneSO 使用；`PersistentType` 被 DataDefinition 使用 |
| `S/Utilities/IInteractable.cs` (`IInteractable`) | 交互接口：`void TriggerAction()` | 实现者：Chest、SavePoint、TeleportPoint；调用者：Sign |
| `Assets/Editor/BoarMigration.cs` (`BoarMigration`) | 仅编辑器工具（菜单 `Tools/野猪迁移/`）：把场景中 `Enemy_1` 的组件/数值复制到选中的野猪，保留野猪 sprite，拟合 Box/Capsule Collider；另有比较工具 | 依赖 UnityEditor、`Enemy_1` 对象、`Attack/Character/Enemy` 等组件；不参与运行时；不修改 `Enemy_1` 自身 |

---

## 4. 核心脚本职责与依赖关系

### 4.1 玩家对象的关系图（Persistent 场景）

```
Player (GameObject)
 ├─ Rigidbody2D / CapsuleCollider2D / Animator / SpriteRenderer
 ├─ PlayerController ──读取──> PhysicsCheck, Rigidbody2D, CapsuleCollider2D, PlayerInputControl
 │        ├──调用──> PlayerAnimation.PlayAttack()
 │        ├──公开可写──> isHurt, isDead, isAttack, isSlide（被 PlayerAnimation/Animator 行为读取）
 │        └──监听──> Scene Load Event / AfterSceneLoaded / LoadData / BackToMenu
 ├─ PhysicsCheck ──每帧输出──> isGround, touchLeftWall, touchRightWall
 ├─ PlayerAnimation ──写──> Animator 参数/触发器；读取 PlayerController 的 is* 标志
 ├─ Character ──UnityEvent（场景接线）──>
 │        ├─ OnHealthChange ─> CharacterEventSO.RaiseEvent(Character) ─> UIManager.OnHealthEvent
 │        ├─ OnTakeDamage ─> PlayerAnimation.PlayHurt() + PlayerController.GetHurt(attacker) + Camera Shake Event
 │        ├─ OnDie ─> PlayerController.PlayerDead() + GameOver Event
 │        └─ newGameEvent 订阅 ─> NewGame()
 ├─ DataDefinition ──被 Character/SceneLoader 读取 ID
 ├─ AudioDefination ──被 PlayerController.PerformJump 调用
 ├─ Attack Area/Attack1..3（默认 inactive）──Attack + AudioDefination
 └─ Sign ──Confirm──> IInteractable.TriggerAction()（Chest/SavePoint/TeleportPoint）
```

- `PlayerController` 不直接引用 `Character`；玩家受伤/死亡是 `Character` 的 UnityEvent 在 Persistent 场景里回调 `PlayerController`、`PlayerAnimation`，再通过事件 SO 通知 UI/相机。
- `isHurt` 由 `HurtAnimation.OnStateExit` 复位；`isAttack` 在 `PlayerController.PlayerAttack` 先置 true，再由 `AttackFinish` 的进入/退出复位；`isDead` 由 `PlayerController.PlayerDead` 置 true，由 `OnLoadDataEvent`（LoadData/BackToMenu）复位；`isSlide` 由 `EndSlide` 复位。
- `Character.OnTakeDamage` 仅在**非致死**分支触发；致死分支只触发 `OnDie`，不触发受击动画/击退（`Character.cs:102-114`）。

### 4.2 敌人继承与状态机

```
Enemy (MonoBehaviour)
 ├─ Boar    : patrolState=BoarPatrolState,  chaseState=BoarChaseState
 ├─ Bee     : patrolState=BeePatrolState,   chaseState=BeeChaseState
 └─ Enemy_1 : patrolState=Enemy_1PatrolState, chaseState=Enemy_1ChaseState
BaseState 抽象基类 ← 各 Patrol/Chase 状态类；Enemy 内部持有 currentState
```

- `Enemy.Awake` 缓存组件、记录 `homePosition/lastX`、`currentSpeed=normalSpeed`（`Enemy.cs:76-85`）。
- `Enemy.OnEnable` 把 `currentState` 设为 `patrolState` 并 `OnEnter`（`:87-91`）；`Update` 先根据 localScale 算 `faceDir`（本地 scale.x=1 时 faceDir=-1），再调 `currentState.LogicUpdate()` 和 `TimeCounter()`（`:93-98`）；`FixedUpdate` 在 `!isHurt && !isDead && !wait` 时 `Move()`，然后 `currentState.PhysicsUpdate()`（`:100-105`）。
- `SwitchState`（`:284-296`）只映射 Patrol/Chase，`NPCState.Skill` 没有实现；状态切换统一是 `currentState.OnExit()` → 新状态 → `OnEnter(this)`。
- 玩家检测：`FoundPlayer()` 从 `transform.position+centerOffset` 以 `faceDir` 做 `BoxCast(checkSize, checkDistance, attackLayer)`（`:147-151`）；`attackLayer` 在三个敌人预制体都是 Player 层（m_Bits 128），所以只检测玩家。检测是**朝前**的 BoxCast，不是 360°。
- 敌人伤害：三个敌人预制体都有 `Attack`（Bee damage=10、Boar=15、Enemy_1 根=5）；`Attack.OnTriggerStay2D` 对玩家 `Character` 调 `TakeDamage`。Enemy_1 另有子物体 `Attack Area/Attack1`（ Attack damage=5，默认 inactive，由 `enemy1Attack.anim` 的 m_IsActive 曲线激活），所以其攻击动作会打开额外判定。是否存在同时命中造成两次伤害需运行时验证（见 §7）。
- 敌人死亡：`Character.OnDie` 在 prefab 中接到 `Enemy.OnDie`；`Enemy.OnDie` 设 layer=2、`anim.SetBool("dead",true)`、`isDead=true`、`Destroy(gameObject,1.5f)`（`:325-333`）。死亡动画也有 `DestroyAfterAnimation` 事件；`Enemy.onHurt` 协程 0.45 秒后复位 `isHurt`。

### 4.3 场景与事件通信

- **场景加载集中化**：`SceneLoader` 订阅 `SceneLoadEventSO.LoadRequestEvent`，同时它自己又触发该事件（Start/NewGame/BackToMenu）；`TeleportPoint` 也触发它。加载中 `isLoading` 防重入。
- **事件总线**：所有事件资产继承自 ScriptableObject，内部是 `UnityAction` 字段而非 UnityEvent；由脚本 `OnEnable` 订阅、`OnDisable` 退订。`Character` 的 `OnHealthChange/OnTakeDamage/OnDie` 是 UnityEvent，在场景/Prefab 的 Inspector 中桥接到事件 SO 的 `RaiseEvent` 或目标脚本方法。
- **UI**：`UIManager` 是 Persistent 中唯一统一管理 UI 的脚本；`PlayerStatBar` 只负责血条绘制；UI 与角色通过 `CharacterEventSO` 解耦。
- **音频**：`AudioDefination` 只负责把 `AudioClip` 丢给 `PlayAudioEventSO`；`AudioManager` 统一持有 AudioSource/AudioMixer，因此场景对象不需要直接找音频管理器。
- **存档**：`DataManager` 通过 `ISaveable` 注册表驱动 `Character` 和 `SceneLoader`，并持有唯一的 `Data` 快照；`SavePoint` 触发保存；`LoadData Event` 触发读取。`SceneLoader` 自身实现 `ISaveable`，所以场景与玩家位置一起保存。

---

## 5. 关键方法调用链

> 行号均为对应文件的实际行号；`Persistent.unity/Menu.unity` 的 Inspector 绑定用于连接事件，不以代码调用出现。

### 5.1 输入 → 移动/跳跃/滑铲

`PlayerController.Awake`（`PlayerController.cs:109-132`）先缓存 `Rigidbody2D/PhysicsCheck/PlayerAnimation/CapsuleCollider2D`，然后 `new PlayerInputControl()`，订阅 `Gameplay.Jump.started/canceled` 和 `Gameplay.Attack.started`，最后 `inputControl.Enable()`。`Update` 每帧读取 `Gameplay.Move` 的值；滑铲和走/跑则直接读 `Keyboard.current`。受伤/死亡/场景加载时输入会被禁用，具体见本节末尾与 §5.5。

```
Input System (Gameplay)
  ├─ Move: PlayerController.Update (154-167) → inputControl.Gameplay.Move.ReadValue<Vector2>() (156)
  │        → FixedUpdate (169-180) → Move() (204-242)
  │           ├─ Shift 直读 Keyboard.current → 选 walkSpeed/runSpeed (207-209)
  │           ├─ 读 PhysicsCheck.isGround → 选加速度/减速度 (217,224)
  │           ├─ Rigidbody2D.AddForce / velocity（218-229）
  │           └─ 用 inputDirection.x 翻转 localScale (236-241)
  ├─ Jump.started → OnJumpPressed (292-295) 写 jumpBufferTimer
  │   Jump.canceled → OnJumpReleased (297-302) 上升中削减 Y 速度
  │   Update → UpdateJumpTimers (304-317)：贴地充满 coyote、落地清 jumpCount、缓冲递减
  │   FixedUpdate → HandleJump (319-344)：蹬墙跳 → 土狼跳 → 二段跳
  │                    → PerformJump (346-363)：清零 vy、AddForce Impulse、跳到墙时施加水平力、AudioDefination.PlayAudioClip
  └─ 左Ctrl/C 直读 Keyboard (159-163) → TryStartSlide (246-265) → isSlide=true、slideTimer、速度
                     FixedUpdate 优先 SlideMove (267-281)，结束/离地 → EndSlide (283-288)
```

`PlayerAnimation.Update` 每帧调 `SetAnimation()`（`PlayerAnimation.cs:21-35`），把 `isGround/isDead/isAttack/isSlide/velocityX/velocityY` 写入 Animator。`PlayerController.CheckState` 每帧按地面状态切换 `CapsuleCollider2D.sharedMaterial`（`PlayerController.cs:391-394`）。

### 5.2 玩家攻击 → 伤害

```
Attack 输入 started (J / 手柄 West)
→ PlayerController.PlayerAttack (366-371)
   ├─ EndSlide()
   ├─ PlayerAnimation.PlayAttack (PlayerAnimation.cs:42-45) → Animator.SetTrigger("attack")
   └─ isAttack = true
→ Player.controller 进入 blueAttack1/2/3 对应状态（状态转换细节在 Animator 中；3 处挂 AttackFinish）
→ 动画片段的 m_IsActive 曲线启用 Attack Area/AttackN
   （blueAttack1.anim:63-64 / blueAttack2.anim:45-46 / blueAttack3.anim:63-64；Persistent 中 Attack1/2/3 默认 inactive）
→ Attack.OnTriggerStay2D (Attack.cs:13-17)
   → other.GetComponent<Character>()?.TakeDamage(this)
→ Character.TakeDamage (Character.cs:96-116)
   ├─ invulnerable 时 return (98-99)
   ├─ currentHealth - damage > 0：扣血、TriggerInvulnerable（2 秒，玩家）、OnTakeDamage(attacker.transform)
   └─ 否则：currentHealth=0、OnDie()
   → OnHealthChange(this)（无论是否致死，最终在 116 行触发）
→ 敌人 Prefab 的 Character UnityEvent（Assets/Prefabs/*.prefab）
   ├─ OnTakeDamage → Enemy.OnTakeDamage(Transform)（Enemy.cs:300-316）→ 转向、isHurt=true、hurt 动画、
   │                  清水平速度、StartCoroutine(OnHurt) 击退；同时 RaiseEvent(Camera Shake Event)
   └─ OnDie → Enemy.OnDie()（Enemy.cs:325-333）→ layer=2、dead 动画、isDead=true、1.5 秒后销毁；
              同时 RaiseEvent(Camera Shake Event)
→ AttackFinish.OnStateEnter/OnStateExit (AttackFinish.cs:8-23) 进入/退出时写 PlayerController.isAttack
```

补充：激活 AttackN 的同时，其上的 `AudioDefination.OnEnable`（playOnEnable=1，`Persistent.unity` 的 Attack1/2/3 字段）调用 `PlayAudioClip()` → FX Audio Event → `AudioManager.OnFXEvent`。玩家攻击的伤害值在 Persistent 序列化：Attack1=10、Attack2=10、Attack3=20。

### 5.3 玩家受伤/死亡

```
敌人 Attack.OnTriggerStay2D → Player Character.TakeDamage
  （伤害值：Bee 10 / Boar 15 / Enemy_1 根与 Attack1 各 5；玩家当前血量 100，2 秒无敌）
→ 非致死：Character.OnTakeDamage(attacker.transform)
   → Persistent.unity 中 Player Character.OnTakeDamage 的 UnityEvent（4206-4244）：
       1) PlayerAnimation.PlayHurt() → Animator.SetTrigger("hurt")
       2) PlayerController.GetHurt(Transform) (374-382)：isHurt=true、EndSlide、速度清零、反向 AddForce
       3) Camera Shake Event.RaiseEvent() → CameraControl.OncameraShakeEvent()
   → Character.OnHealthChange → Character Event SO → UIManager.OnHealthEvent（见 5.6）
→ 致死：Character.OnDie
   → Persistent.unity 中 Player Character.OnDie 的 UnityEvent（4245-4271）：
       1) PlayerController.PlayerDead() (384-389)：isDead=true、EndSlide、inputControl.Gameplay.Disable()
       2) GameOver Event.RaiseEvent() → UIManager.OnGameOverEvent()：显示面板、选中 ReStart
   → Character.OnHealthChange 更新血条（0）
→ isHurt 复位：Player.controller 的受伤状态的 HurtAnimation.OnStateExit (20-23)
→ isDead 复位：PlayerController.OnLoadDataEvent (196-200)（LoadData Event 与 BackToMenu Event 都会调用）
```

`PlayerController.PlayerDead` 不会重置 `isAttack/isHurt`，也不会直接停止 Rigidbody2D；`FixedUpdate` 只拦截 `isHurt || isAttack`，不检查 `isDead`（见 §7）。

### 5.4 敌人状态与攻击

```
Enemy.OnEnable (87-91) → currentState = patrolState → patrolState.OnEnter(this)
Enemy.Update (93-98) → currentState.LogicUpdate() → TimeCounter()
Enemy.FixedUpdate (100-105) → (未受伤/未死/未 wait) Move() → currentState.PhysicsUpdate()

Boar：Patrol.LogicUpdate (BoarPatrolState.cs:15-28)
  FoundPlayer() → SwitchState(Chase)
  !isGround 或 朝墙 → wait=true, anim "walk"=false
  Chase.LogicUpdate (BoarChaseState.cs:15-24)
  lostTimeCounter<=0 → Patrol；离地/朝墙 → 翻转 localScale

Enemy_1：Patrol.LogicUpdate (Enemy_1PatrolState.cs:14-34)
  FoundPlayer() → Chase；边缘/墙 → wait=true
  Chase.LogicUpdate (Enemy_1ChaseState.cs:20-57)
  attackTimer>0 → 递减并等待
  lostTimeCounter<=0 → Patrol
  cooldown<=0 且 !isHurt 且 PlayerInAttackRange() → StartAttack() (68-76)
    → currentSpeed=0、walk=false、anim.SetTrigger("attack")
  → enemy1Attack.anim 启用 Attack Area/Attack1 → Attack.OnTriggerStay2D
  → Player Character.TakeDamage

Bee：Chase.LogicUpdate (BeeChaseState.cs:32-77)
  丢失玩家处理；贴近/出巡逻范围时 HoldHorizontal；撞墙/边界/卡住掉头；
  FacePlayerIfFree()；anim "attack" = PlayerInRange(stingRange)
  PhysicsUpdate (96-125)：在 HomeY±verticalRange 内竖直跟随，并 Raycast 防穿地

学习提示：Enemy.Move (112-116) 在 FixedUpdate 中写
  rb.velocity = (currentSpeed * faceDir.x * Time.deltaTime, rb.velocity.y)。
  预制体 normalSpeed 100~120、chaseSpeed 240~300，乘以固定帧时长约 0.02 后对应约 2~6 单位/秒；
  调速度时不能按普通“米/秒”直觉理解。见 §7。
```

敌人检测逻辑确认：`Enemy.FoundPlayer`（`:147-151`）使用朝前 BoxCast 与 `attackLayer`；`BeeChaseState` 的 `PlayerInRange` 用 OverlapCircle 且传 `attackLayer`（`Enemy.cs:279-282`）。`attackLayer` 均为 Player 层（m_Bits 128）。

### 5.5 场景加载、传送与读档

```
SceneLoader.Start (59-63) → loadEventSO.RaiseLoadRequestEvent(menuScene, menuPosition, true)
→ SceneLoader.OnLoadRequestEvent (105-122)
   isLoading=false → sceneToLoad=Menu，positionToGo=menuPosition，fadeScreen=true
   currentLoadedScene==null → LoadNewScene() (146-159)
      sceneReference.LoadSceneAsync(LoadSceneMode.Additive, true)
      → OnLoadCompleted (164-181)：currentLoadedScene=Menu；玩家到 menuPosition；渐亮；
        Menu 类型不触发 afterSceneLoadedEvent

NewGame 按钮 → New Game Event → 
  ├─ Character.NewGame() (Character.cs:32-37)（所有当前启用的 Character）
  └─ SceneLoader.NewGame() (91-96) → RaiseLoadRequestEvent(Home, firstPosition, true)
        → currentLoadedScene=Menu≠null → UnLoadPreviousScene (123-144)
           FadeIn(0.5) → 等 0.5s → unloadedSceneEvent.RaiseLoadRequestEvent(新场景, ...)（UI 开关血条）
           → currentLoadedScene.UnLoadScene() → playerTrans.SetActive(false)
           → LoadNewScene(Home) → OnLoadCompleted：
                玩家到 firstPosition、SetActive(true)、FadeOut、afterSceneLoadedEvent
                → PlayerController.OnAfterSceneLoadedEvent → inputControl.Gameplay.Enable()
                → CameraControl.OnAfterSceneLoadedEvent → 更新 Bounds

TeleportPoint（Home/TheFirst，tag Interactable）
→ Sign.OnConfirm(E) → TeleportPoint.TriggerAction (13-18)
→ SceneLoadEventSO.RaiseLoadRequestEvent(sceneToGo, positionToGo, true)
→ 与上面相同的 UnLoadPreviousScene → LoadNewScene 流程

BackToMenu（Persistent 按钮）→ BackToMenu Event
→ SceneLoader.OnBackToMenuEvent (85-89) → RaiseLoadRequestEvent(Menu, menuPosition, true)
→ 同理卸载当前关卡并加载 Menu（Menu 不触发 afterSceneLoaded，游戏输入保持禁用）
→ PlayerController.OnLoadDataEvent 与 UIManager.OnLoadDataEvent 也因 BackToMenu 被触发

Continue/ReStart → LoadData Event
→ DataManager.Load() (75-81)
   → 遍历 saveableList：Character.LoadData（玩家位置/血量）、SceneLoader.LoadData (193-203)
      SceneLoader.LoadData 触发 OnLoadRequestEvent(保存的场景, 保存的玩家位置, true)
      → 卸载当前场景并加载保存的场景
→ PlayerController.OnLoadDataEvent（isDead=false、EndSlide）
→ UIManager.OnLoadDataEvent（隐藏 GameOver 面板）

Persistent 常驻原因：SceneLoader 只卸载 currentLoadedScene（Menu/Home/TheFirst），
从不卸载 Persistent；工程中没有任何 DontDestroyOnLoad。Persistent 的启动依赖见 §1.4/§7。
```

### 5.6 UI 血量、暂停/音量、GameOver

```
血量：
Character.Start / TakeDamage / NewGame / HealFull / LoadData
  → OnHealthChange(this)
  → Persistent.unity 中 Player Character 的 OnHealthChange UnityEvent（4191-4205）
  → Character Event SO.RaiseEvent(Character)  [guid 9b468a...]
  → UIManager.OnHealthEvent(Character) (104-108)
  → percentage = currentHealth / maxHealth
  → PlayerStatBar.OnHealthChange(percentage) (26-29) → healthImage.fillAmount
  → PlayerStatBar.Update (15-21)：healthDelayImage 若大于当前血条则逐帧减小

暂停/音量：
Settings Button（UIManager.Awake 40-43 绑定 TogglePausePanel）
→ TogglePausePanel (70-83)：打开时 Raise pauseEvent → AudioManager.OnPauseEvent (48-54)
   → 读取 mixer "MasterVolume" → raise syncVolumeEvent
   → UIManager.OnSyncVolumeEvent (65-68)：volumeSlider.value = (amount+80)/100
→ volumeSlider 的 m_OnValueChanged（Persistent.unity 218 附近）
   → VolumeChange Event.RaiseEvent
   → AudioManager.OnVolumeEvent (56-59) → mixer.SetFloat("MasterVolume", amount*100-80)

GameOver：
Player Character.OnDie → GameOver Event → UIManager.OnGameOverEvent (85-90)
   → gameOverPanel.SetActive(true)；EventSystem 选择 ReStart
ReStart（Persistent 按钮）→ LoadData Event → 见 5.5

音频 FX：
PlayerController.PerformJump (362) / Sign.OnConfirm (52) → AudioDefination.PlayAudioClip()
Attack 子物体由动画激活 → AudioDefination.OnEnable（playOnEnable=1）→ PlayAudioClip()
→ PlayAudioEventSO.RaiseEvent(clip) → AudioManager.OnFXEvent (76-80) → FXSource.clip=clip; FXSource.Play()
BGM：SceneLoader.Start 时 AudioManager.Start (61-68) 播 bgmClip；TheFirst/BGM 的 AudioDefination（playOnEnable=1）
     → BGM Audio Event → AudioManager.OnBGMEvent (70-74) → BGMSource.clip=clip; Play()
```

### 5.7 交互与存档

```
Sign（Player 子物体）每帧显示 signSprite；Trigger 进入 tag=Interactable 的碰撞体时
canPress=true、targetItem=other.GetComponent<IInteractable>()（Sign.cs:83-90）
按 Confirm（E）→ Sign.OnConfirm (47-54)：
  targetItem.TriggerAction()；AudioDefination.PlayAudioClip()
  ├─ Chest.TriggerAction → OpenChest (25-40)：换图、isDone=true、tag=Untagged
  ├─ SavePoint.TriggerAction (28-44)：
  │    isDone=true、点亮；FindObjectOfType<PlayerController>()?.GetComponent<Character>()?.HealFull()
  │    → saveDataEvent.RaiseEvent() → DataManager.Save() (62-73)
  │       → 遍历 saveableList → Character.GetSaveData / SceneLoader.GetSaveData
  │       → 写入内存 Data；只 Debug.Log，不写文件
  └─ TeleportPoint.TriggerAction → 场景加载流程（5.5）

进入/退出碰撞：Sign.OnTriggerExit2D (92-95) 把 canPress=false（未清 targetItem）
```

---

## 6. 关键数据流与事件流

### 6.1 玩家输入数据流

```
Keyboard/Gamepad → InputActionAsset "Gameplay"（Move/Jump/Attack/Confirm）
  ├─ Move   (Update 读取值)          → inputDirection → FixedUpdate.Move()
  ├─ Jump   (started/canceled 回调) → jumpBufferTimer / 松手削减 Y → HandleJump → PerformJump
  ├─ Attack (started 回调)          → PlayerAttack → Animator trigger "attack" → 动画/Attack 判定
  └─ Confirm(由 Sign 订阅)           → OnConfirm → IInteractable.TriggerAction

直接键盘读取（不走 InputAction）：
  Shift → 走/跑；左Ctrl/C → 滑铲；L → DataManager.Load() 调试读档
```

### 6.2 血量修改 → UI

所有血量改动都在 `Character`：

| 触发点 | 行为 |
|---|---|
| `Start`（`Character.cs:39-46`） | 满血并 `OnHealthChange`（敌人异步加载后不会错过 `newGameEvent`） |
| `NewGame`（`:32-37`） | 满血并 `OnHealthChange` |
| `HealFull`（`:51-55`） | 满血并 `OnHealthChange` |
| `TakeDamage`（`:96-116`） | 扣血/致死 → `OnHealthChange`（非致死先 `OnTakeDamage`，致死先 `OnDie`） |
| `OnTriggerStay2D` tag=Water（`:83-94`） | 若 currentHealth>0，置 0 → `OnHealthChange` + `OnDie` |
| `LoadData`（`:153-163`） | 从 `Data.floatSaveData` 读血量 → `OnHealthChange` |

UI 链：`Character.OnHealthChange` → scene-inspector → `CharacterEventSO.RaiseEvent` → `UIManager.OnHealthEvent` → `PlayerStatBar.OnHealthChange`。敌人 Character 的 `OnHealthChange` 在 prefab 中未接线（m_Calls 为空），所以这套 UI 只显示玩家血量。

### 6.3 攻击检测与伤害传递

```
动画 m_IsActive 曲线激活 AttackN 物体（Persistent Attack1..3 / Enemy_1 Attack1）
  或 常驻的 Attack 触发器（Bee/Boar/Enemy_1 根）
→ Attack.OnTriggerStay2D
→ Character.TakeDamage(Attack)
→ 非致死：OnTakeDamage(Transform) → [玩家: PlayHurt/GetHurt/镜头震动] 或 [敌人: Enemy.OnTakeDamage/镜头震动]
→ 致死：OnDie → [玩家: PlayerDead/GameOver Event] 或 [敌人: Enemy.OnDie/镜头震动]
→ 每次伤害结束：OnHealthChange → CharacterEventSO（玩家时 UI 更新）
```

判定依赖：`Attack` 只查 `other.GetComponent<Character>()`，不查 tag/阵营；是否误伤自己或敌人互伤取决于 Physics2D 层碰撞矩阵与触发器布置（未运行验证）。

### 6.4 敌人状态切换流程

```
Patrol --FoundPlayer()--> Chase --lostTimeCounter<=0--> Patrol
   ↑                         │
   └──── 被伤害/死亡（isHurt/isDead）由 Enemy 自身控制，不会切走状态
Enemy_1 Chase 内部：冷却结束 + 前方玩家 + 未受伤 → 播放 attack（计时 attackDuration），攻击结束回到 Chase
Bee Chase 内部：水平悬停/边界悬停；竖直跟随；Animator attack bool 由 PlayerInRange 控制
```

- `lostTimeCounter` 在 `TimeCounter` 中：看到玩家时重置为 `lostTime`，看不到时递减（`Enemy.cs:122-145`）。
- `wait` 由 Boar/Enemy_1 的巡逻在边缘/墙处设置为 true；`FixedUpdate` 在 wait 时停止 Move；`TimeCounter` 到点后翻转朝向并恢复 walk。
- 各状态对象在 `Enemy.Awake` 每次实例化时创建并长期持有；切换状态不会 new 新对象，Chase 的计时器（如 Enemy_1 的 `attackCooldownTimer`）是状态对象字段，会随状态切换保留。

### 6.5 场景加载/传送事件流程

见 §5.5。按事件分类：

- 请求：`SceneLoader.Start`、`SceneLoader.NewGame`、`SceneLoader.OnBackToMenuEvent`、`TeleportPoint.TriggerAction` → `SceneLoadEventSO.RaiseLoadRequestEvent`。
- 加载前：`SceneLoader.OnLoadRequestEvent` → `PlayerController.OnLoadEvent`（禁用 Gameplay 输入）。
- 卸载旧场景前：`SceneLoader.UnLoadPreviousScene` → `SceneUnLoaded` 事件 → `UIManager` 开关 HUD。
- 卸载/加载：Addressables `UnLoadScene` / `LoadSceneAsync(Additive)`。
- 加载完成：`SceneLoader.OnLoadCompleted` → 设置位置/激活玩家/淡出；仅 Location 触发 `afterSceneLoadedEvent` → `PlayerController` 恢复输入、`CameraControl` 更新 Bounds。
- 场景数据：`GameSceneSO` 保存 `scenType` 与 `AssetReference`；`SceneLoader` 的 `currentLoadedScene` 在保存数据时由 `GetSaveData` 写入 `Data.sceneToSave`，读取时 `LoadData` 从 `Data` 取回。

### 6.6 ScriptableObject 事件资产：定义、触发者、监听者

全部资产在 `Assets/Data SO/Events/`；脚本类在 `S/ScriptableObject/`。监听者均在 `OnEnable` 订阅、`OnDisable` 退订（除特别注明的 `Sign` 是输入回调，不在下表中）。

| 事件资产（类型） | 触发者（Raise 调用/场景接线） | 监听者与订阅方法 |
|---|---|---|
| `New Game Event.asset` (Void) | Menu 的 `New Game` 按钮（Menu.unity inspector 绑定） | `Character.OnEnable` → `NewGame`；`SceneLoader.OnEnable` → `NewGame`（加载 Home） |
| `Scene Load Event SO.asset` (SceneLoadEventSO) | `SceneLoader.Start/NewGame/OnBackToMenuEvent`；`TeleportPoint.TriggerAction` | `SceneLoader.OnLoadRequestEvent`；`PlayerController.OnLoadEvent`（禁用输入） |
| `Scene Unloaded Event SO.asset` (SceneLoadEventSO) | `SceneLoader.UnLoadPreviousScene`（传入新场景 SO） | `UIManager.OnUnLoadedSceneEvent`（按新场景类型开关 HUD） |
| `AfterSceneLoaded Event.asset` (Void) | `SceneLoader.OnLoadCompleted`，仅当新场景 `scenType==Location` | `PlayerController.OnAfterSceneLoadedEvent`；`CameraControl.OnAfterSceneLoadedEvent` |
| `Fade Event SO.asset` (FadeEventSO) | `SceneLoader.UnLoadPreviousScene`（FadeIn）与 `OnLoadCompleted`（FadeOut） | `FadeCanvas.OnFadeEvent` |
| `Character Event SO.asset` (CharacterEventSO) | Player Character 的 `OnHealthChange` UnityEvent → `RaiseEvent`（Persistent.unity 4191-4205） | `UIManager.OnHealthEvent` |
| `Camera Shake Event.asset` (Void) | Player Character.OnTakeDamage；三个敌人 Prefab 的 Character.OnTakeDamage 与 OnDie（UnityEvent → RaiseEvent） | `CameraControl.OncameraShakeEvent` |
| `GameOver Event.asset` (Void) | Player Character.OnDie（Persistent.unity 4260-4271） | `UIManager.OnGameOverEvent` |
| `SaveData Event.asset` (Void) | `SavePoint.TriggerAction`（SavePoint.cs:40） | `DataManager.Save` |
| `LoadData Event.asset` (Void) | Menu 的 `Continue` 按钮；Persistent 的 `ReStart` 按钮（inspector 绑定） | `DataManager.Load`；`PlayerController.OnLoadDataEvent`；`UIManager.OnLoadDataEvent`；`SceneLoader.LoadData`/`Character.LoadData` 通过 `DataManager.Load` 的 `ISaveable` 遍历被间接调用 |
| `BackToMenu Event.asset` (Void) | Persistent 的 `back to menu` 按钮 | `SceneLoader.OnBackToMenuEvent`；`PlayerController.OnLoadDataEvent`；`UIManager.OnLoadDataEvent` |
| `Pause Event SO.asset` (Void) | `UIManager.TogglePausePanel` 打开面板时 Raise | `AudioManager.OnPauseEvent` |
| `Sync Volume Event.asset` (FloatEventSO) | `AudioManager.OnPauseEvent` | `UIManager.OnSyncVolumeEvent`（更新滑条） |
| `VolumeChange Event SO.asset` (FloatEventSO) | Persistent 音量 Slider 的 `m_OnValueChanged`（Persistent.unity 218 附近） | `AudioManager.OnVolumeEvent` |
| `FX Audio Event SO.asset` (PlayAudioEventSO) | `AudioDefination.PlayAudioClip`：Player/Sign 的直接调用，以及 Attack1..3 / Enemy_1 Attack1 激活时 `OnEnable` | `AudioManager.OnFXEvent` |
| `BGM Audio Event SO.asset` (PlayAudioEventSO) | TheFirst 的 BGM `AudioDefination`（playOnEnable=1，TheFirst.unity） | `AudioManager.OnBGMEvent`（另有 `AudioManager.Start` 直接播放初始 `bgmClip`） |

订阅/退订提醒：上表广播模式中的监听脚本都在 `OnDisable` 里做了 `-=`；`Sign` 是例外（订阅 `playerInput.Gameplay.Confirm.started` 与 `InputSystem.onActionChange` 后没有退订，且 `playerInput` 从未 Disable）。`UIManager.Awake` 给 `settingsBtn.onClick` 加了监听但未移除；`PlayerController` 在 Awake 加 InputAction 回调但未移除（它通过 `inputControl.Disable()` 停用）。

### 6.7 存档数据流（当前仅内存）

```
SavePoint.TriggerAction
  → Character.HealFull()（玩家先回满）
  → SaveData Event → DataManager.Save()
      foreach saveable in saveableList:
        Character.GetSaveData(data): characterPosDict[ID]=position；floatSaveData[ID+"health"]=currentHealth
        SceneLoader.GetSaveData(data): data.SaveGameScene(currentLoadedScene)（JsonUtility 序列化 GameSceneSO）
  → 只保存到 DataManager.saveData（内存），无文件/PlayerPrefs

Continue / ReStart
  → LoadData Event → DataManager.Load()
      foreach saveable in saveableList: saveable.LoadData(data)
        Character.LoadData：位置+血量→OnHealthChange
        SceneLoader.LoadData：读 data.characterPosDict[playerID] 和 data.GetSaveScene()
                            → 触发 OnLoadRequestEvent → 卸载/重载场景
  → 玩家 Character 在 Persistent 中，因此玩家血量/位置能恢复；
     敌人后来才随场景加载并只执行 Start（满血），其保存的血量/位置不会在加载后恢复（待运行时确认）
Debug：DataManager.Update 检测 L 键直接 Load()
```

---

## 7. 潜在问题与未完成部分

### 7.1 已可由代码/配置确定的问题

| 问题 | 证据与影响 | 建议 |
|---|---|---|
| **构建启动场景缺失** | `ProjectSettings/EditorBuildSettings.asset` 只有 `TheFirst.unity` 且 `enabled: 0`；`Persistent` 不在 Build Settings；无脚本加载 Persistent、无 `DontDestroyOnLoad`。正常 Build 后没有起始场景；编辑器里通常需要打开 Persistent 再 Play | 把 Persistent 加入 Build Settings 并放在第 0 个；确认 Addressables 的 Scenes 组资源与构建内容；检查 Home/Menu 的加载 |
| **存档只存在内存** | `DataManager` 只有 `Data` 内存对象和 Debug.Log；没有 `PlayerPrefs`/文件写入；退出游戏丢档；Menu 的 Continue 只在本会话保存过之后才有意义 | 若要“真存档”，在 `DataManager.Save/Load` 中序列化 `Data` 到 `Application.persistentDataPath` 并处理版本兼容 |
| **New Game 不清空旧存档** | `DataManager` 未订阅 NewGame，也没有清空 `saveData` 的逻辑；同一会话内 New Game 后旧 SavePoint 数据仍在，Continue/ReStart 可能读到旧进度 | 明确设计；若新游戏应清档，在 NewGame 时清空 Data |
| **无存档时 Restart 可能卡住** | 玩家死亡 → `PlayerDead` 禁用 Gameplay 输入；无存档时 ReStart 的 `LoadData` 事件让 `Character.LoadData`/`SceneLoader.LoadData` 都无动作，不会触发 `afterSceneLoadedEvent`；`PlayerController.OnLoadDataEvent` 只清 `isDead`/滑铲，**不会重新启用输入**。UI 面板会关闭但角色无响应（代码路径推断，未运行复现） | 无存档时改为重载当前场景或 NewGame；LoadData 的空数据分支需要恢复输入/重置状态 |
| **`Sign` 输入订阅泄漏/重复** | `Sign.OnEnable` 订阅 Confirm 和 `InputSystem.onActionChange`；`OnDisable` 只把 `canPress=false`，没有 `-=`，也没有 `playerInput.Disable()`；对象反复启停会重复注册回调（`Sign.cs:31-40`） | 在 OnDisable/OnDestroy 退订并 Disable；或改用与 PlayerController 共享的输入实例 |
| **敌人首次等待可能失效** | `Enemy.Awake` 中 `waitTimeCounter = waitTime;` 被注释（`Enemy.cs:84`）；预制体序列化 `waitTimeCounter: 0`、`waitTime: 2`。Boar/Enemy_1 巡逻第一次遇到墙/边缘时 `wait=true` 同帧 `TimeCounter` 就从 0 减为负数并立即翻转；之后才会等待 2 秒 | 在 Awake 初始化 `waitTimeCounter = waitTime;` 或 OnEnable 重置；确认是否预期 |
| **13 个脚本为 GBK** | 上述 13 个脚本非 UTF-8；部分编辑器/工具读取中文会乱码（本报告按 GBK 读） | 统一源码编码为 UTF-8（建议无 BOM），再提交 |
| **未使用/预留字段与功能** | `Attack.attackRange/attackRate` 运行时代码未读取；`PlayerStatBar.powerImage` 未使用；`Character` 的 power 保存行被注释；`NPCState.Skill` 未使用 | 清理或实现；学习时注意区分“字段存在”和“功能存在” |
| **调试键仍在正式输入中** | `DataManager.Update` 的 L 键直接读档（`DataManager.cs:41-47`） | 发布前隔离调试代码（例如 Editor 宏或开发开关） |
| **构建用的 Addressables 状态** | 组配置存在，但未见工程内的 Addressables 构建产物；未运行验证 | 在 Unity 中查看 Addressables Groups 的构建/加载路径并打包测试 |

### 7.2 需要进一步检查/运行时验证的可疑点

- **Animator 状态与行为的对应关系未逐项确认**：已确认 `Player.controller` 里有 3 处 `AttackFinish` 引用和 1 处 `HurtAnimation` 引用（以及 blueAttack1/2/3 状态），但每个 StateMachineBehaviour 具体挂在哪个状态/是否需要额外转换条件，未逐个状态名核对；请在 Unity Animator 窗口确认攻击三连的转换图。此点不影响“AttackFinish/ HurtAnimation 通过状态机回调复位标志”的结论。
- **角色死亡后的重复受伤**：`Character.TakeDamage` 不检查 `currentHealth <= 0`/已死亡；致死分支也不进入 `TriggerInvulnerable`。如果死亡后仍处在持续 Overlap 的 `Attack` 触发器里，`OnDie` 可能被再次触发（玩家 GameOver 事件重复、敌人 `Destroy` 计时被重置）。玩家死亡后 `GameOver` 面板/输入禁用能掩盖部分现象。建议在 TakeDamage 开头加 `if (currentHealth <= 0) return;` 或统一死亡标志。
- **玩家状态冲突**：`PlayerAttack` 不检查 `isHurt`/`isDead`；受伤时仍可触发 `attack` 输入，可能同时处于受伤与攻击状态。`PlayerDead` 不显式清 `isAttack/isHurt`，`FixedUpdate` 也未检查 `isDead`，死亡后仍会执行移动/跳跃逻辑（输入被禁用，但速度/缓冲仍可能生效）。需要决定状态优先级并加守卫。
- **`isAttack` 双重管理**：代码在 `PlayerAttack` 立刻置 true，Animator 状态行为 `AttackFinish` 在进入/退出时再写。如果 Animator 因优先级未进入攻击状态，`isAttack` 可能保持 true 并锁住 `FixedUpdate`；建议由单一来源复位或加超时保护。
- **`Enemy_1` 双重伤害**：根 `Attack`（damage 5，常驻）与子 `Attack1`（damage 5，动画期间激活）都可能命中玩家；同一帧/同一段攻击是否叠加两次伤害需要运行时确认（预期可能为 10 或应只保留一个）。
- **`BoarChaseState` 不朝玩家转向**：只维持当前方向，玩家在身后时不会转身追；与 Bee/Enemy_1 行为不一致。需确认是否为“直线冲锋”设计；若不是，应在 Chase 加入 `FaceTowards(player)`。
- **敌人状态机对死亡的处理**：`Boar/Bee` 的 `LogicUpdate` 未像 `Enemy_1` 那样在开头检查 `isDead`，死亡后仍会继续跑 LogicUpdate（移动被 `isDead` 拦住，但动画/计时可能继续）；`Enemy.OnDisable`/死亡时可能调用 `currentState.OnExit()`。
- **`Character.OnTriggerStay2D` 水**：对所有带 `Character` 的对象只要 tag=Water 且血量>0 就置 0 并触发 OnDie，不受无敌影响；需确认敌人落水死亡是否符合预期。
- **`Health` 比例与延迟条**：`UIManager.OnHealthEvent` 直接除以 `maxHealth`（无零保护）；`PlayerStatBar.healthDelayImage` 只在大于当前条时递减，回血/新游戏时不会向上追上，可能长时间显示偏低；`powerImage` 无逻辑。
- **攻击/受击判定依赖层矩阵**：`Attack.OnTriggerStay2D` 不检查 tag/阵营，玩家自伤/敌人互伤/双重命中取决于 Collider 层与 Physics2D 矩阵；未逐项验证。
- **物理检测点偏移**：`PhysicsCheck` 的 `bottomOffset` 乘了 `transform.localScale`，但 `leftOffset/rightOffset` 没有乘；注释说“检测点跟随朝向”，但左右检测实际是世界左右固定方向（对手玩家墙跳尚可，对敌人翻转需确认）。`manual` 自动计算用 `coll.bounds.size.x + coll.offset.x` 混用世界/本地值，需按实际 Collider 核对。
- **`Sign.OnActionChange`**：把 `obj` 直接转 `InputAction` 并访问 `activeControl.device`；在设备变化事件中可能为 null/类型不符（未验证）。仅处理 Keyboard/DualShock，Xbox 手柄提示图不会切换。`OnTriggerExit2D` 不按碰撞体筛选，多个 Interactable 重叠时可能提前关闭提示。
- **`SceneLoader` 读档顺序**：`LoadData` 可能在当前场景是 Menu 时立即加载保存场景；若保存场景就是当前场景也会卸载再重载。`isLoading` 时请求会被丢弃，没有排队。需确认快速连续触发的边界行为。
- **`Addressables`/运行时依赖**：`GameSceneSO.sceneReference` 是 `AssetReference`；`Data` 用 `JsonUtility` 序列化整个 SO 后反序列化，AssetReference 在运行时的反序列化是否保留有效引用需要验证。加载是否成功最终以 Addressables 实际构建为准。
- **首次加载 Menu 的 HUD**：`currentLoadedScene==null` 时 `SceneLoader` 直接走 `LoadNewScene`，不会触发 `unloadedSceneEvent`；`Player State Bar` 初始 inactive，所以目前看不到 HUD；若将来初始 active 或加新 UI 需重新检查开关时机。
- **`PlayerController` 与 `Sign` 各自创建 `PlayerInputControl`**：两个独立动作资产实例同时启用 Gameplay 映射；Confirm 与 UI 映射是否会重复触发需在 Unity 中确认（例如 Confirm 键与 UI Submit 是否重叠）。另：`Sign` 的 OnDisable 未退订输入回调（见 7.1），对象反复启停时会叠加回调。

### 7.3 TODO、预留与未完成

- `BoarPatrolState.cs:17` 有 `//TODO:发现player切换到chase` 注释，但下方 18-21 行已实现该逻辑（注释过期）。
- `SceneLoader.cs:58`（`//TODO:做完MainMenu之后改`）、`:127`（`//TODO:变黑`）、`:173`（`//TODO:`）是过期/占位注释；实际渐暗/渐亮已通过 `fadeEvent` 实现，`FadeCanvas` 使用 DOTween。
- `SceneLoader.Awake`（`:50-55`）中的 Addressables 加载代码、`Start` 中的 `//NewGame()`（`:62`）被注释；当前启动加载 Menu。
- `Power` 相关：`PlayerStatBar.powerImage` 无引用；`Character.GetSaveData/LoadData` 中的 power 行被注释（`:139-150`、`:158-161` 附近）。
- `NPCState.Skill` 未实现任何 Skill 状态；`Enemy_1` 的攻击被放在 Chase 内部而非独立状态。
- `Chest`/`SavePoint` 的 `isDone`、开箱/点灯状态未纳入存档数据（仅 Character 位置/血量、GameSceneSO 场景保存）；重载场景或重新读档后这些状态复位。
- `Menu.ExitGame` 只是 `Application.Quit()`（编辑器内不生效）。
- 没有看到 `Power`/技能/多存档槽/持久化存档/敌人血量 UI；`Boost` 等未出现。
- 自动化测试：工程含 Test Framework 包，但未在本报告的 `Assets` 扫描中找到专门的测试目录/程序集（如有未确认）。
- 第三方资源（DOTween、Legacy-Fantasy 美术、音频等）的许可/再分发范围不属于代码逻辑问题，公开仓库前需单独确认。

---

## 8. 推荐的源码阅读顺序（给学生的路线，也给助教的讲解顺序）

1. **最小概念**：`S/Utilities/Enums.cs`、`S/Utilities/IInteractable.cs`、`S/ScriptableObject/*.cs`（7 个事件/场景 SO 类）+ `S/Audio/AudioDefination.cs`。  
   目标：理解“ScriptableObject 事件通道”和 `IInteractable` 的最小用法。
2. **生命与伤害基础**：`S/General/Character.cs` → `S/General/Attack.cs` → `S/General/PhysicsCheck.cs`。  
   目标：能说出 `TakeDamage` 的非致死/致死两条路径、`OnTakeDamage/OnDie/OnHealthChange` 三个事件的区别，以及 `PhysicsCheck` 输出的三个布尔量。
3. **玩家主线**：`S/Player/PlayerController.cs` → `S/Player/PlayerAnimation.cs` → `AttackFinish/HurtAnimation` → 打开 `Persistent.unity` 核对 Player 组件和 Character 的 UnityEvent 接线。  
   目标：完整追踪“输入→移动/攻击/受伤/死亡”；能解释 `isHurt/isDead/isAttack/isSlide` 各自由谁置位、谁复位。重点回答：为什么 `isAttack` 同时出现在 PlayerController 和 Animator StateMachineBehaviour？
4. **敌人系统**：`S/Enemy/Enemy.cs` → `BaseState.cs` → `Boar`（Patrol/Chase）→ `Bee`（飞行追击）→ `Enemy_1`（攻击）。  
   目标：画出 `OnEnable/Update/FixedUpdate` 与状态对象的分工；解释 `Attack`、`Character` UnityEvent 与预制体攻击子物体之间如何造成伤害；注意 Enemy_1 的 Attack1 由动画开关。
5. **场景与关卡**：`S/Transition/SceneLoader.cs` → `TeleportPoint.cs` → `GameSceneSO.cs` → `Assets/Data SO/Game Scenes/` 与 Addressables Scenes 组 → `Menu.unity/Home.unity/TheFirst.unity/Persistent.unity` 的加载关系。  
   目标：能从 New Game 按钮一路追到 Home，再通过 Teleport 到 TheFirst，并说明 `currentLoadedScene`/`afterSceneLoadedEvent`/`unloadedSceneEvent` 的时序；理解 Persistent 为什么常驻以及构建配置问题。
6. **UI 与音频总线**：`UIManager.cs` → `PlayerStatBar.cs` → `FadeCanvas.cs` → `AudioManager.cs` → `AudioDefination.cs`。  
   目标：画出血量 UI 链和音量同步链；说明为什么 `UIManager` 不直接引用 `Character` 也能更新血量。
7. **存档、交互与辅助**：`DataManager.cs` → `ISaveable.cs` → `DataDefinition.cs` → `Data.cs` → `SavePoint.cs` → `Chest.cs` → `Sign.cs` → `Menu.cs` → `CameraControl.cs`。  
   目标：解释 `ISaveable` 的注册/注销时机、SavePoint 如何触发一次快照、LoadData 与场景重载的关系，并识别“内存存档”的边界。
8. **编辑器工具**：`Assets/Editor/BoarMigration.cs`。  
   目标：知道它只影响编辑器操作（把 Enemy_1 的组件复制到野猪并拟合碰撞体），不参与运行时；它也能作为“如何在编辑器里复制组件/序列化数据”的例子。

**给助教的验收问题（可直接使用）**：
- 玩家输入攻击后，伤害判定发生在哪个组件、由什么对象启用？为什么 `Attack` 子物体在场景里默认 inactive？
- `Character.TakeDamage` 在致死和非致死时分别触发哪些事件？玩家 `isHurt`、`isAttack` 分别在哪里复位？
- 敌人的 `FoundPlayer` 为什么只检测玩家？请结合 `attackLayer` 和 Layer 设置解释。
- `SceneLoader` 加载一个新关卡前后，`PlayerController` 的输入为什么会被禁用/恢复？Menu 场景为什么不恢复？
- 哪个对象在保存游戏？保存了哪些数据？哪些状态没有被保存？
- 某个事件资产被谁触发、谁监听、在哪里取消订阅？试着找出一个“漏取消订阅”的例子。

---

### 附：快速索引

- 事件资产与类型对照：§6.6
- 敌人数值/预制体：`Assets/Prefabs/{Boar,Bee,Enemy_1}.prefab`；`Persistent.unity` 中 Player/CHARACTER 的序列化字段：§2.2
- 玩家攻击动画与判定：`Assets/Animations/Player/blueAttack1..3.anim`；`Persistent.unity` 的 `Attack Area/Attack1..3`；`S/General/Attack.cs:13-17`
- 场景加载：`S/Transition/SceneLoader.cs:59-63,105-181`；`Assets/AddressableAssetsData/AssetGroups/Scenes.asset`；`Assets/Data SO/Game Scenes/`
- 代码编码：13 个 GBK 文件清单见报告开头；建议统一转为 UTF-8 后提交。
