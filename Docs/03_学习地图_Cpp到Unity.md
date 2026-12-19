# 03 · 学习地图：从 C++ 到 C# / Unity

> 你只学过 C++。好消息：语法你 80% 都认识；坏消息：C++ 的几条直觉在 Unity 里是**反的**。
> 这份文档只讲"会影响你写 Unity 的那部分"，不铺开讲语言。

---

## 一、先定位：你的优势与三个反直觉

**优势（可以直接用）**
- 类、继承、虚函数、抽象类、接口 → C# 一模一样（单继承 + 多接口）
- 值/引用语义、作用域、生命周期 → 概念都在
- 编译期思维、类型系统 → 帮你少踩 Unity 的"运行时才报错"的坑

**三个必须先纠正的反直觉**

| # | C++ 直觉 | Unity 现实 | 后果 |
|---|---|---|---|
| 1 | `struct` 可以改字段 | `Vector3` 是 struct，`transform.position.x = 1` **编译不过** | 必须整体赋值：`var p = transform.position; p.x = 1; transform.position = p;` |
| 2 | 对象 new 出来自己 delete | MonoBehaviour **不能 new**，组件由引擎管理，删除用 `Destroy` | `new PlayerController()` 得到的对象不挂在任何 GameObject 上，回调一个都不触发 |
| 3 | 回调 = 函数指针 | 用**委托 + UnityEvent + SO 资产**，连线在 Inspector | 代码写得再对，没连线就是"什么都不发生"，且不报错 |

---

## 二、C# 要补的 13 个点（按"对 Unity 的影响"排序）

### 1. 引用类型 vs 值类型（最重要）

```csharp
Vector3 a = transform.position;
a.x = 5;                        // 改的是副本
transform.position = a;         // 必须写回去

// 对比：Transform 是引用类型
Transform t = transform;
t.localScale = Vector3.one;     // 直接生效
```

**规则**：Unity 里 `Vector2/3`、`Quaternion`、`Color`、`Rect`、`Bounds` 全是 struct。凡是从属性取出来再改字段，都要写回去。
**你项目里**：`PlayerController.Move()` 里 `transform.localScale = new Vector3(faceDir, 1, 1);` 就是整体赋值——这是正确写法。

### 2. 属性（property）

```csharp
public float currentHealth { get; private set; }   // 外部只读，内部可写
```
C++ 里你会写 `getHealth()`；C# 用属性，调用时**不加括号**：`character.currentHealth`。

**为什么重要**：Unity 序列化只认**字段**（field），不认属性。所以：
- 想在 Inspector 里调 → 用 `public float speed;` 或 `[SerializeField] private float speed;`
- 想对外只读 → 用属性，但它不会出现在 Inspector 里

```csharp
[SerializeField] private float speed = 6f;   // Inspector 可见，外部不可改
public float Speed => speed;                  // 对外只读
```

### 3. 委托 / 事件（Unity 的"回调"全在这）

```csharp
// C# 原生
public event Action<float> OnHealthChanged;
OnHealthChanged?.Invoke(0.5f);

// Unity 的 UnityEvent（能在 Inspector 里连线的委托）
public UnityEvent<Character> OnHealthChange;
OnHealthChange?.Invoke(this);
```

三种写法要分清：

| 写法 | 能在 Inspector 连线 | 参数 | 你项目里的用途 |
|---|---|---|---|
| `UnityEvent` / `UnityEvent<T>` | ✅ | 0~4 | 受伤、死亡、血量变化 |
| `UnityAction` / `Action` | ❌ | 任意 | SO 事件通道 |
| 原生 `event Action<T>` | ❌ | 任意 | 推荐替代"公开的 UnityAction 字段" |

**为什么推荐 `event`**：`public UnityAction OnEventRaised;` 是公开字段，任何外部代码都能 `= null` 把所有人的订阅清空。`event` 关键字只允许 `+=` / `-=`，封装更好。

```csharp
public event Action<AudioClip> OnRaised;
public void Raise(AudioClip clip) => OnRaised?.Invoke(clip);
```

### 4. Lambda 与闭包

```csharp
inputControl.Gameplay.Jump.started += ctx => Jump();
```
`ctx => ...` 就是匿名函数。**注意闭包会捕获变量**，在循环里捕获循环变量是经典坑（`for` 循环变量共享，`foreach` 在 C# 5 之后每次新建）。

### 5. 空条件运算符 `?.` 和 `??`

```csharp
other.GetComponent<Character>()?.TakeDamage(this);   // 没找到就不调用，不报错
```
C++ 里你要写 `if (p) p->foo();`。这里 `?.` 一个符号搞定。
⚠️ **陷阱**：Unity 的"已销毁对象"在 C# 里不等于 null（是个 fake null）。`?.` 对已 Destroy 的 `UnityEngine.Object` **不会短路**，要用 `if (obj)` 判断。这是 Unity 特有的坑。

### 6. 迭代器 `yield return` → 协程

```csharp
private IEnumerator OnHurt(Vector2 dir)
{
    rb.AddForce(dir * hurtForce, ForceMode2D.Impulse);
    yield return new WaitForSeconds(0.45f);
    isHurt = false;
}
StartCoroutine(OnHurt(dir));
```
C++ 里没有这个。原理：编译器把你的方法变成一个**状态机类**，`yield return` 就是"在这里暂停，下次从这里继续"。
Unity 每帧推进一次协程，`WaitForSeconds` 是"等到时间到"。
**这就是为什么协程只能写在 MonoBehaviour 上**——它需要有人每帧 `MoveNext()`。

### 7. 垃圾回收（GC）

Unity 用 Boehm GC，**任何分配都可能触发卡顿**。
- ✅ `Vector3` 是 struct，`new Vector3(...)` 不产生 GC
- ❌ `Update` 里 `"hp:" + hp`（字符串拼接）→ 每次分配
- ❌ `GetComponents<T>()`、`FindObjectsOfType` → 分配数组
- ❌ 部分集合的 `foreach` → 分配枚举器（`List<T>` 的 foreach 是安全的）
- ❌ LINQ（`Where/Select/ToList`）→ 大量分配

**规则**：`Update/FixedUpdate` 里不做分配。需要字符串就用 `StringBuilder` 或缓存。

### 8. 接口与抽象类（你已会，但用法不同）

```csharp
public interface IInteractable { void TriggerAction(); }        // 纯行为契约
public abstract class BaseState { ... }                         // 有状态、有默认实现
```
**Unity 的惯例**：
- 能力/契约 → 接口（`IInteractable`）
- 有共享状态的基类 → 抽象类（`BaseState`、`Enemy`）
- 跨物体的共享**数据** → ScriptableObject（不是基类）

### 9. 命名空间、`using`、`partial`

```csharp
using UnityEngine;
using UnityEngine.InputSystem;   // 没这句，Keyboard 类找不到
```
C# 没有头文件，`using` 只是"引入命名空间"，不是 `#include`。
自动生成的 `PlayerInputControl.cs` 是 `partial`（分部类），所以你可以在另一个文件里给它加方法——但**别手改生成的文件**，重新生成会覆盖。

### 10. 特性（Attribute）= 给编辑器看的元数据

```csharp
[Header("基本参数")]        // Inspector 分组标题
[HideInInspector]          // 序列化但不显示
[SerializeField]           // 私有字段也序列化
[CreateAssetMenu(...)]     // 右键菜单能创建这个 SO
[RequireComponent(typeof(Rigidbody2D))]   // 加组件时自动补依赖
```
C++ 里对应"编译期注解/宏"，但这里主要给**编辑器**用。这是 Unity 高效的原因之一：数据在 Inspector 里配，代码只写逻辑。

### 11. 默认值、可空

```csharp
public float speed;          // 默认 0，不是 6 —— 忘了在 Inspector 填就是 0
```
C# 的 `int/float/bool` 默认 0/false，**引用类型默认 null**。
Unity 序列化的字段会**保留 Inspector 里的值**，改代码里的初始值不会改已有组件——这是"我明明写了 6，怎么还是 0"的常见原因。

### 12. `switch` 表达式、`var`、目标类型 `new`

```csharp
var newState = state switch
{
    NPCState.Patrol => patrolState,
    NPCState.Chase  => chaseState,
    _ => null                        // ← 这里会埋雷：null 之后 OnEnter 直接 NRE
};
```
这是 C# 8 的 switch 表达式，不是 C++ 的 switch 语句。
**建议**：状态切换用 `Dictionary<NPCState, BaseState>`，缺状态时 `TryGetValue` 返回 false，不会 NRE。

### 13. async / await（现在别学）

协程够用了。`async` 和协程的区别是"线程/同步上下文"，等你做网络请求、文件 IO 时再学。

---

## 三、Unity 概念清单（分三档）

### 🔴 今天就要会（不会就写不了）

| 概念 | 一句话 | 在你项目里的位置 |
|---|---|---|
| 生命周期 | `Awake → OnEnable → Start → Update → FixedUpdate → OnDisable → OnDestroy` 的顺序 | `Enemy` 用 `OnEnable` 进状态、`OnDisable` 退状态 |
| Transform 层级 | 父子关系决定位置/缩放/旋转的继承 | `Player/Attack Area/Attack1` |
| 组件模型 | 一个 GameObject 是零件的组合，不是继承 | Player 上 5 个脚本 |
| Prefab | 可复用的对象模板；改 Prefab 影响所有实例 | `Boar.prefab` |
| 序列化 | 只有 public / `[SerializeField]` 字段存进场景和 Prefab | 所有 `public float speed` |
| Rigidbody2D | 受物理驱动的刚体；`velocity` 是单位/秒 | 玩家、野猪 |
| Collider2D | 碰撞形状；`Is Trigger` 时不产生物理推挤 | 攻击盒、Sign、水 |
| Layer / LayerMask | 物理检测的过滤器 | `groundLayer = Ground(6)` |
| Animator 参数 | 代码只设参数，状态切换交给状态机 | `velocityX/isGround/isAttack` |
| 协程 | 分帧执行的函数 | 击退、场景加载 |

### 🟡 这两周要会

| 概念 | 一句话 | 位置 |
|---|---|---|
| ScriptableObject | 磁盘上的共享数据资产，跨场景存活 | 五种事件、`GameSceneSO` |
| Addressables | 按地址加载资源/场景，支持卸载和热更 | `Scenes` 组 |
| Tilemap + Composite | 用格子搭地形，碰撞合并 | 9 层地图 |
| Cinemachine | 虚拟相机 + 跟随/边界/震屏 | Virtual Camera |
| Input System | Action Map + 生成类 + 回调/轮询 | `PlayerInputControl` |
| URP 2D | 2D 光照、Renderer、Sorting Layer | `Global Light 2D` |
| UnityEvent | Inspector 可连线的委托 | 受伤/死亡/血量 |
| StateMachineBehaviour | 挂在动画状态上的脚本 | `AttackFinish`、`HurtAnimation` |

### ⚪ 以后再说（现在学是浪费）

- ECS / DOTS（除非要做万人同屏）
- 手写 Shader / Shader Graph（除非要做特殊特效）
- Netcode / 多人同步
- Timeline（做剧情演出才用）
- 编辑器扩展（除了写个批量工具，比如你项目里的 `BoarMigration.cs`）
- Addressables 的远程分发/热更
- Unity UI Toolkit（uGUI 够用了）

---

## 四、4 周计划（每天 1~1.5 小时）

| 周 | 主题 | 产出 | 验收 |
|---|---|---|---|
| **W1** | C# 差异（本文 §二 1-7）+ 施工手册 M0-M3 | 能走能跳有动画的方块 | 不看文档，20 分钟能重写 `PlayerMove` + `PhysicsCheck` |
| **W2** | 输入系统 + 战斗 + 敌人 | 能打能死的野猪 | 能讲清 01 §7.2 那条受击链路 |
| **W3** | 事件总线 + UI/音频 + 常驻场景 | 血条、音效、换场景 | 能解释"为什么不用单例" |
| **W4** | Tilemap + 打包 + 修 bug | 一个能发给别人玩的 exe | 从零 build 一次成功，玩通全局 |

**每周检查点（自己回答，答不出就回炉）**
- W1：`rb.velocity` 的单位是什么？为什么不能乘 `Time.deltaTime`？
- W2：`Character` 和 `Enemy` 是什么关系？为什么不是 `Enemy : Character`？
- W3：事件订阅为什么必须在 `OnDisable` 里退订？
- W4：为什么 Build Settings 里只需要 `Persistent`？

---

## 五、资源（按"值不值得看"排序）

**第一优先：官方手册（准确、免费、可搜索）**
- Unity Manual → `Physics2D`、`Tilemap`、`ScriptableObject`、`Addressables`、`Input System`、`Cinemachine`
- Unity Scripting API：查函数签名用，别通读

**第二优先：系统课（补"整体流程"，不是补语法）**
- Unity Learn 官方项目 **2D Beginner: Adventure Game**（免费，正好是横版 2D，和你的项目同类）
- Unity Learn **Ruby's Adventure: 2D Beginner**（更基础，讲物理和 UI）
→ 做的时候**不要照抄**，先看它要做什么，关掉视频自己做，做不出来再回去看。

**第三优先：架构与模式**
- 《游戏编程模式》（Game Programming Patterns，免费在线）→ 状态模式、观察者模式、组件模式。你项目里的 `BaseState` 就是状态模式，SO 事件就是观察者模式。
- Tarodev / Code Monkey 的 YouTube（英文，讲状态机、事件系统、性能）

**中文**
- Unity 官方中文文档（docs.unity.cn）
- B 站搜"Unity 2D 平台跳跃"（你的教程大概率就是这类）；**只看它怎么拆功能，不看它怎么点鼠标**

**书（选一本，别多买）**
- 《C# 图解教程》——补语言，查着看
- 不要买"Unity 从入门到精通"这类大而全，你已经有项目了

---

## 六、怎么判断"我学会了"

三个层次，从低到高：

**层次 1：能复现**（最低要求）
关掉教程和原项目，凭记忆做出同样的功能。做不出来 = 没学会。

**层次 2：能改造**（真正的分水岭）
给一个教程里没有的需求，你能定位到要改哪几个文件，并说清为什么。
练习：`04` 里的练习 B（加蜜蜂敌人）、C（死亡回起点）。

**层次 3：能取舍**（架构能力）
能说出"这里为什么用事件总线而不是单例""为什么状态机不用 Animator"。
到这个层次，你就能看别人的项目、评价别人的设计了。

> 你现在大概在 **层次 1 的 60%**：大部分功能能跟着做，但独立复现有困难。
> 目标不是马上到层次 3，而是**先把层次 1 补满**（`02` 的 M0-M11 盲写一遍），再靠 `04` 的练习往层次 2 走。

---

## 七、给你的一句话总结

> C# 你两周就能上手；Unity 的 API 你查文档就行；
> **真正难的是"一个功能该拆成哪几个组件、谁通知谁、数据放哪"——这只能靠反复拆解自己的项目来练。**
> 而你现在手里正好有一个拆得还不错的项目，别浪费它。

---

*下一份：`04_现存问题与练手任务.md` —— 你项目里 10 个真实问题（带文件行号），以及 6 个由易到难的练习。*
