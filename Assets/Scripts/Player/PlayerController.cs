using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class PlayerController : MonoBehaviour
{
    [Header("事件监听")]
    public SceneLoadEventSO sceneLoadEvent;

    public VoidEventSo afterSceneLoadedEvent;

    public VoidEventSo loadDataEvent;

    public VoidEventSo backToMenuEvent;


    public PlayerInputControl inputControl;

    private Rigidbody2D rb;

    private PhysicsCheck physicsCheck;

    private PlayerAnimation playerAnimation;

    public Vector2 inputDirection;

    public CapsuleCollider2D coll;

    [Header("移动（AddForce 加速度系统）")]
    [Tooltip("走路速度（米/秒）。按住 Shift 时的速度")]
    public float walkSpeed = 2f;

    [Tooltip("跑步速度（米/秒）。默认只按 A/D 时的速度")]
    public float runSpeed = 6.5f;

    [Tooltip("地面加速度：越大启动越快")]
    public float groundAcceleration = 45f;

    [Tooltip("空中加速度：一般比地面小，空中转向更「飘」")]
    public float airAcceleration = 25f;

    [Tooltip("地面松手减速：越大停得越稳、越不滑步")]
    public float groundDeceleration = 55f;

    [Tooltip("空中松手减速：越小越保留惯性")]
    public float airDeceleration = 15f;

    [Header("跳跃")]
    [Tooltip("一段跳力度（冲量）")]
    public float jumpForce = 16.5f;

    [Tooltip("二段跳力度（一般略小于一段跳）")]
    public float doubleJumpForce = 14.5f;

    [Tooltip("土狼时间：离开平台后仍可起跳的宽限秒数")]
    public float coyoteTime = 0.1f;

    [Tooltip("跳跃缓冲：提前按跳、落地瞬间自动起跳的宽限秒数")]
    public float jumpBufferTime = 0.12f;

    [Tooltip("松手削减上升速度的比例(0~1)。实现「短按跳矮、长按跳高」")]
    public float jumpCutMultiplier = 0.45f;

    [Tooltip("空中还能跳几次：1=二段跳，2=三段跳")]
    public int maxAirJumps = 1;

    [Header("蹬墙跳")]
    [Tooltip("蹬墙跳的向上力度")]
    public float wallJumpForce = 15f;

    [Tooltip("蹬墙跳的水平力度（朝远离墙方向，会被最大速度限速）")]
    public float wallJumpHorizontal = 8f;

    [Tooltip("贴墙下滑的最大下落速度")]
    public float wallSlideSpeed = 2.5f;

    [Header("滑铲")]
    [Tooltip("滑铲持续时间（秒），与滑铲动画长度（0.8s）一致")]
    public float slideTime = 0.8f;

    [Header("受击")]
    public float hurtForce;

    [Header("物理材质")]
    public PhysicsMaterial2D normal;

    public PhysicsMaterial2D wall;

    [Header("状态")]
    public bool isHurt;

    public bool isDead;

    public bool isAttack;

    public bool isSlide;


    // —— 内部计时/计数 ——
    private float coyoteTimer;      // 土狼时间剩余
    private float jumpBufferTimer;  // 跳跃缓冲剩余
    private int jumpCount;          // 已用掉的空中跳跃次数
    private float slideTimer;       // 滑铲剩余时间
    private float slideStartSpeed;  // 滑铲起步速度（取当前走路/跑步速度）


    private void Awake()
    {
        // 防御：若场景尚未同步到 walkSpeed/runSpeed（旧场景字段为 0），用默认值兜底，避免动不了
        if (walkSpeed <= 0f) walkSpeed = 2f;
        if (runSpeed <= 0f) runSpeed = 6.5f;

        rb = GetComponent<Rigidbody2D>();
        physicsCheck = GetComponent<PhysicsCheck>();

        playerAnimation = GetComponent<PlayerAnimation>();

        coll = GetComponent<CapsuleCollider2D>();

        inputControl = new PlayerInputControl();

        //跳跃（按下：缓冲；松开：变高跳）
        inputControl.Gameplay.Jump.started += OnJumpPressed;
        inputControl.Gameplay.Jump.canceled += OnJumpReleased;

        //攻击
        inputControl.Gameplay.Attack.started += PlayerAttack;

        inputControl.Enable();
    }

    private void OnEnable()
    {
        //inputControl.Enable();
        sceneLoadEvent.LoadRequestEvent += OnLoadEvent;
        afterSceneLoadedEvent.OnEventRaised += OnAfterSceneLoadedEvent;
        loadDataEvent.OnEventRaised += OnLoadDataEvent;
        backToMenuEvent.OnEventRaised += OnLoadDataEvent;
    }

    private void OnDisable()
    {
        inputControl.Disable();
        sceneLoadEvent.LoadRequestEvent -= OnLoadEvent;
        afterSceneLoadedEvent.OnEventRaised -= OnAfterSceneLoadedEvent;
        loadDataEvent.OnEventRaised -= OnLoadDataEvent;
        backToMenuEvent.OnEventRaised -= OnLoadDataEvent;
    }



    private void Update()
    {
        inputDirection = inputControl.Gameplay.Move.ReadValue<Vector2>();

        // 滑铲：左 Ctrl 或 C（键盘）
        if (Keyboard.current != null &&
            (Keyboard.current.leftCtrlKey.wasPressedThisFrame || Keyboard.current.cKey.wasPressedThisFrame))
        {
            TryStartSlide();
        }

        CheckState();
        UpdateJumpTimers();
    }

    private void FixedUpdate()
    {
        if (isHurt || isAttack)
            return;

        if (isSlide)
            SlideMove();
        else
            Move();

        HandleJump();
    }


    //加载结束之后启动控制
    private void OnAfterSceneLoadedEvent()
    {
        inputControl.Gameplay.Enable();
    }

    //场景加载过程停止控制
    private void OnLoadEvent(GameSceneSO arg0, Vector3 arg1, bool arg2)
    {
        inputControl.Gameplay.Disable();
    }

    //读取游戏进度
    private void OnLoadDataEvent()
    {
        isDead = false;
        EndSlide();
    }


    // ============ 移动：AddForce 加速度系统 ============
    public void Move()
    {
        // 默认 = 跑步（A/D 直接跑），按住 Shift = 走路（左右 Shift 都算）
        bool isWalking = Keyboard.current != null &&
                         (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
        float maxSpeed = isWalking ? walkSpeed : runSpeed;   // 本次目标速度上限

        float targetSpeed = inputDirection.x * maxSpeed;   // A/D 方向 × 当前速度档位
        bool hasInput = Mathf.Abs(inputDirection.x) > 0.01f;

        if (hasInput)
        {
            // 朝目标速度「按差值比例」施加力：启动快、接近目标时柔和，天然有加速曲线
            float accel = physicsCheck.isGround ? groundAcceleration : airAcceleration;
            float diff = targetSpeed - rb.velocity.x;
            rb.AddForce(Vector2.right * (diff * accel * rb.mass), ForceMode2D.Force);
        }
        else
        {
            // 无输入：快速归零，杜绝滑步（MoveTowards 不会过冲回弹）
            float decel = (physicsCheck.isGround ? groundDeceleration : airDeceleration) * Time.fixedDeltaTime;
            rb.velocity = new Vector2(Mathf.MoveTowards(rb.velocity.x, 0f, decel), rb.velocity.y);
        }

        // 绝对水平限速（用跑速做上限；松 Shift 时靠比例力自然减速到走路，而不是硬夹断）
        rb.velocity = new Vector2(Mathf.Clamp(rb.velocity.x, -runSpeed, runSpeed), rb.velocity.y);

        // 贴墙下滑限速（蹬墙跳的手感铺垫）
        if (!physicsCheck.isGround && (physicsCheck.touchLeftWall || physicsCheck.touchRightWall))
            rb.velocity = new Vector2(rb.velocity.x, Mathf.Max(rb.velocity.y, -wallSlideSpeed));

        //人物翻转
        int faceDir = (int)transform.localScale.x;
        if (inputDirection.x > 0)
            faceDir = 1;
        if (inputDirection.x < 0)
            faceDir = -1;
        transform.localScale = new Vector3(faceDir, 1, 1);
    }


    // ============ 滑铲 ============
    private void TryStartSlide()
    {
        if (isSlide || isHurt || isDead || isAttack || !physicsCheck.isGround)
            return;

        // 按当前输入方向决定滑铲方向
        if (Mathf.Abs(inputDirection.x) > 0.01f)
            transform.localScale = new Vector3(inputDirection.x > 0 ? 1f : -1f, 1, 1);

        // 滑铲速度与当前移动档位一致：走路时=walkSpeed，跑步时=runSpeed
        bool isWalking = Keyboard.current != null &&
                         (Keyboard.current.leftShiftKey.isPressed || Keyboard.current.rightShiftKey.isPressed);
        slideStartSpeed = isWalking ? walkSpeed : runSpeed;

        isSlide = true;
        slideTimer = slideTime;

        float dir = transform.localScale.x >= 0 ? 1f : -1f;
        rb.velocity = new Vector2(dir * slideStartSpeed, rb.velocity.y);
    }

    private void SlideMove()
    {
        slideTimer -= Time.fixedDeltaTime;

        // 滑铲时间到，或者中途离地，结束滑铲
        if (slideTimer <= 0f || !physicsCheck.isGround)
        {
            EndSlide();
            return;
        }

        // 滑铲期间不响应移动输入，保持与起步时（走/跑）一致的水平速度，不减速
        float dir = transform.localScale.x >= 0 ? 1f : -1f;
        rb.velocity = new Vector2(dir * slideStartSpeed, rb.velocity.y);
    }

    private void EndSlide()
    {
        isSlide = false;
        slideTimer = 0f;
        slideStartSpeed = 0f;
    }


    // ============ 跳跃：土狼时间 + 缓冲 + 二段跳 + 蹬墙跳 ============
    private void OnJumpPressed(InputAction.CallbackContext context)
    {
        jumpBufferTimer = jumpBufferTime;   // 先写入缓冲，交给物理帧统一判断
    }

    private void OnJumpReleased(InputAction.CallbackContext context)
    {
        // 变高跳：上升途中松手，削减上升速度
        if (rb.velocity.y > 0)
            rb.velocity = new Vector2(rb.velocity.x, rb.velocity.y * jumpCutMultiplier);
    }

    private void UpdateJumpTimers()
    {
        if (physicsCheck.isGround)
        {
            coyoteTimer = coyoteTime;   // 贴地时持续充满土狼时间
            jumpCount = 0;              // 落地重置二段跳
        }
        else
        {
            coyoteTimer -= Time.deltaTime;
        }

        jumpBufferTimer -= Time.deltaTime;
    }

    private void HandleJump()
    {
        if (jumpBufferTimer <= 0) return;

        // 1) 蹬墙跳（贴墙且离地，优先级最高）
        if (!physicsCheck.isGround && (physicsCheck.touchLeftWall || physicsCheck.touchRightWall))
        {
            jumpCount = 0;   // 蹬墙刷新二段跳次数
            PerformJump(wallJumpForce, wallJumpHorizontal, awayFromWall: true);
            return;
        }

        // 2) 地面跳 / 土狼时间跳
        if (coyoteTimer > 0)
        {
            PerformJump(jumpForce, 0, awayFromWall: false);
            return;
        }

        // 3) 二段跳（空中）
        if (jumpCount < maxAirJumps)
        {
            jumpCount++;
            PerformJump(doubleJumpForce, 0, awayFromWall: false);
        }
    }

    private void PerformJump(float verticalForce, float horizontalForce, bool awayFromWall)
    {
        jumpBufferTimer = 0;   // 消费掉缓冲，避免重复触发
        EndSlide();            // 起跳打断滑铲

        // 先清空垂直速度再施加冲量，保证每次起跳高度一致（手感可预测）
        rb.velocity = new Vector2(rb.velocity.x, 0);
        rb.AddForce(Vector2.up * verticalForce, ForceMode2D.Impulse);

        if (awayFromWall)
        {
            int dir = physicsCheck.touchLeftWall ? 1 : -1;   // 背向墙面
            rb.AddForce(Vector2.right * dir * horizontalForce, ForceMode2D.Impulse);
            transform.localScale = new Vector3(dir, 1, 1);
        }

        GetComponent<AudioDefination>()?.PlayAudioClip();
    }


    private void PlayerAttack(InputAction.CallbackContext obj)
    {
        EndSlide();            // 攻击打断滑铲
        playerAnimation.PlayAttack();
        isAttack = true;
    }


    public void GetHurt(Transform attacker)
    {
        isHurt = true;
        EndSlide();
        rb.velocity = Vector2.zero;
        Vector2 dir = new Vector2((transform.position.x - attacker.position.x), 0).normalized;

        rb.AddForce(dir * hurtForce, ForceMode2D.Impulse);
    }

    public void PlayerDead()
    {
        isDead = true;
        EndSlide();
        inputControl.Gameplay.Disable();
    }

    private void CheckState()
    {
        coll.sharedMaterial = physicsCheck.isGround ? normal : wall;
    }
}
