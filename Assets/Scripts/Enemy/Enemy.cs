using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    Rigidbody2D rb;

    [HideInInspector]public Animator anim;

    [HideInInspector]public PhysicsCheck physicsCheck;


    [Header("基本参数")]
    [Tooltip("巡逻速度。数值沿用旧公式调参，实际速度 = 数值 × LegacySpeedScale（0.02）单位/秒")]
    public float normalSpeed;

    [Tooltip("追击速度。数值沿用旧公式调参，实际速度 = 数值 × LegacySpeedScale（0.02）单位/秒")]
    public float chaseSpeed;

    [HideInInspector]public float currentSpeed;

    // normalSpeed/chaseSpeed 的数值是按旧公式 "速度 × FixedUpdate 中的 Time.deltaTime(0.02s)" 调校出来的。
    // Rigidbody2D.velocity 本身就是 单位/秒，所以这里用固定系数把旧数值换算成实际速度：
    // 既保持原有手感，又不让移动速度随 Fixed Timestep / 帧率变化。
    private const float LegacySpeedScale = 0.02f;

    public Vector3 faceDir;

    public Transform attacker;

    public float hurtForce;

    [Header("检测")]
    public Vector2 centerOffset;
    
    public Vector2 checkSize;

    public float checkDistance;

    public LayerMask attackLayer;

    [Header("飞行/巡逻范围（蜜蜂等飞行敌人用）")]
    [Tooltip("相对出生点的最大巡逻距离。0 = 不限制（像野猪一样撞墙转身）")]
    public float patrolRange = 0f;

    [Tooltip("距离玩家多近时触发攻击动画")]
    public float stingRange = 1.5f;

    [Tooltip("追击时允许偏离出生高度的最大竖直距离（飞行敌人用）")]
    public float verticalRange = 1.5f;

    [Tooltip("追击时竖直跟随速度（单位/秒，飞行敌人用）")]
    public float verticalSpeed = 2f;

    private Vector3 homePosition;   // 出生点（Awake 时记录）
    private float blockedTimer;     // 水平方向被挡住累计时间（飞行敌人脱困用）
    private float lastX;            // 上一帧的 x 坐标
    private bool holdHorizontal;    // 水平方向暂停移动（飞行敌人贴身悬停/到边界时用）
    
    [Header("计时器")]
    public float waitTime;

    public float waitTimeCounter;

    public bool wait;

    public float lostTime;

    public float lostTimeCounter;

    [Header("状态")]
    public bool isHurt;

    public bool isDead;

    private BaseState currentState; 

    protected BaseState patrolState;

    protected BaseState chaseState;

    protected virtual void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        anim = GetComponent<Animator>();
        physicsCheck = GetComponent<PhysicsCheck>();
        currentSpeed = normalSpeed;
        homePosition = transform.position;
        lastX = transform.position.x;
        waitTimeCounter = waitTime;
    }

    private void OnEnable()
    {
        currentState = patrolState;
        currentState.OnEnter(this);
    }

    private void Update()
    {
        faceDir = new Vector3(-transform.localScale.x,0,0);
        currentState.LogicUpdate();
        TimeCounter();
    }

    private void FixedUpdate()
    {
        if (!isHurt && !isDead)
        {
            if (wait)
            {
                // 等待期间必须主动清零水平速度：只跳过 Move() 的话，Rigidbody2D 会保留上一帧速度继续滑动。
                rb.velocity = new Vector2(0f, rb.velocity.y);
            }
            else
            {
                Move();
            }
        }

        currentState.PhysicsUpdate();
    }

    private void OnDisable()
    {
        currentState.OnExit();
    }

    public virtual void Move()
    {
        float vx = holdHorizontal ? 0f : currentSpeed * LegacySpeedScale * faceDir.x;
        rb.velocity = new Vector2(vx, rb.velocity.y);
    }


    /// <summary>
    /// 计时器
    /// </summary>
    public void TimeCounter()
    {
        if (wait)
        {
            waitTimeCounter -= Time.deltaTime;
            if (waitTimeCounter <= 0)
            {
                wait = false;
                waitTimeCounter = waitTime;
                TurnAfterWait();
                anim.SetBool("walk", true);
            }
        }

        // 同一帧内只做一次 BoxCast：原代码在 if / else if 中会重复调用 FoundPlayer()。
        bool foundPlayer = FoundPlayer();
        if (!foundPlayer && lostTimeCounter > 0)
        {
            lostTimeCounter -= Time.deltaTime;
        }
        else if (foundPlayer)
        {
            lostTimeCounter = lostTime;
        }
    }

    public bool FoundPlayer()
    {
        return Physics2D.BoxCast(transform.position + (Vector3)centerOffset, checkSize, 0, faceDir, checkDistance, attackLayer);
        
    }

    /// <summary>
    /// 是否已经越过出生点巡逻边界并且仍在朝界外移动（飞行敌人用）
    /// </summary>
    public bool IsAtPatrolBoundary()
    {
        if (patrolRange <= 0f)
            return false;

        float dx = transform.position.x - homePosition.x;
        return (dx < -patrolRange && faceDir.x < 0) || (dx > patrolRange && faceDir.x > 0);
    }

    /// <summary>
    /// 当前是否贴墙（飞行敌人用；是否转身由状态决定）
    /// </summary>
    public bool IsTouchingWall()
    {
        return physicsCheck.touchLeftWall || physicsCheck.touchRightWall;
    }

    /// <summary>
    /// 飞行敌人：贴墙后立刻掉头（不等待，也不依赖当前朝向）
    /// </summary>
    public void TurnAwayFromWall()
    {
        bool left = physicsCheck.touchLeftWall;
        bool right = physicsCheck.touchRightWall;
        if (!left && !right)
            return;

        if (left && right)
        {
            // 两侧都有墙（夹缝/被卡住）：朝出生点方向转头
            SetFacing(transform.position.x >= homePosition.x ? 1f : -1f);
        }
        else
        {
            // 右墙 → 朝左(localScale.x=1)，左墙 → 朝右(localScale.x=-1)
            SetFacing(right ? 1f : -1f);
        }
        ResetBlockedTimer();
    }

    /// <summary>
    /// 地面敌人：前方没有地面（悬崖）或当前朝向正对墙壁
    /// </summary>
    public bool IsObstacleAhead()
    {
        return !physicsCheck.isGround
            || (physicsCheck.touchLeftWall && faceDir.x < 0)
            || (physicsCheck.touchRightWall && faceDir.x > 0);
    }

    /// <summary>
    /// 水平位置长时间几乎不变（被墙角/平台挡住）时返回 true，用于飞行敌人自动脱困
    /// </summary>
    public bool IsBlocked()
    {
        // 主动悬停时不算被挡住
        if (holdHorizontal)
        {
            ResetBlockedTimer();
            return false;
        }

        float moved = Mathf.Abs(transform.position.x - lastX);
        lastX = transform.position.x;

        if (moved < 0.0005f)
            blockedTimer += Time.deltaTime;
        else
            blockedTimer = 0f;

        return blockedTimer > 0.15f;
    }

    public void ResetBlockedTimer()
    {
        blockedTimer = 0f;
        lastX = transform.position.x;
    }

    /// <summary>
    /// 立刻反向转身
    /// </summary>
    public void FlipFacing()
    {
        SetFacing(-transform.localScale.x);
        ResetBlockedTimer();
    }

    /// <summary>
    /// 面朝指定世界坐标（localScale.x=1 朝左，-1 朝右）
    /// </summary>
    public void FaceTowards(float worldX)
    {
        float dx = worldX - transform.position.x;
        if (Mathf.Abs(dx) < 0.1f)
            return;   // 死区内不转身，避免正对玩家时左右抖动

        SetFacing(dx > 0f ? -1f : 1f);
    }

    /// <summary>
    /// 统一修改朝向：localScale 和 faceDir 同步更新，避免同一帧内后续判断仍使用旧朝向。
    /// </summary>
    private void SetFacing(float scaleX)
    {
        transform.localScale = new Vector3(scaleX, 1f, 1f);
        faceDir = new Vector3(-scaleX, 0f, 0f);
    }

    /// <summary>
    /// 等待结束后的转向。默认直接掉头，保持 Boar 等子类原有行为；
    /// Enemy_1 重写该方法，在掉头后确认新方向是否安全。
    /// </summary>
    protected virtual void TurnAfterWait()
    {
        FlipFacing();
    }

    /// <summary>
    /// 进入等待：只在真正开始等待时装载 waitTime，避免巡逻状态每帧重置计时器。
    /// </summary>
    public void BeginWait()
    {
        if (wait)
            return;

        wait = true;
        waitTimeCounter = waitTime;
        anim.SetBool("walk", false);
    }

    /// <summary>
    /// 取消等待。等待期间发现玩家切换状态时调用，避免新状态仍然被 wait 冻结。
    /// </summary>
    public void CancelWait()
    {
        wait = false;
        waitTimeCounter = waitTime;
    }

    /// <summary>
    /// 水平方向暂停/恢复移动（飞行敌人贴身悬停、到巡逻边界时用）
    /// </summary>
    public void HoldHorizontal(bool hold)
    {
        if (hold == holdHorizontal)
            return;

        holdHorizontal = hold;
        if (hold)
            ResetBlockedTimer();
    }

    public bool IsHoldingHorizontal
    {
        get { return holdHorizontal; }
    }

    /// <summary>
    /// 是否还在出生点巡逻范围内
    /// </summary>
    public bool InPatrolRange()
    {
        return IsInPatrolRange(transform.position.x);
    }

    public bool IsInPatrolRange(float worldX)
    {
        return patrolRange <= 0f || Mathf.Abs(worldX - homePosition.x) <= patrolRange;
    }

    /// <summary>出生点高度（飞行敌人竖直跟随的基准）</summary>
    public float HomeY
    {
        get { return homePosition.y; }
    }

    /// <summary>
    /// 玩家是否在指定半径内
    /// </summary>
    public bool PlayerInRange(float range)
    {
        return Physics2D.OverlapCircle(transform.position, range, attackLayer);
    }

    public void SwitchState(NPCState state)
    {
        var newState = state switch
        {
            NPCState.Patrol => patrolState,
            NPCState.Chase => chaseState,
            _ => null
        };

        // 等待中（例如撞墙/悬崖停住时）发现玩家切到追击：立即取消等待，
        // 否则追击状态会被 Enemy.FixedUpdate 的 wait 判断冻结到计时结束。
        if (state == NPCState.Chase && wait)
            CancelWait();

        currentState.OnExit();
        currentState = newState;
        currentState.OnEnter(this);
    }


#region 事件执行方法
    public void OnTakeDamage(Transform attackTrans)
    {
        attacker = attackTrans;
        //转身
        if (attackTrans.position.x - transform.position.x > 0)
            SetFacing(-1f);
        if (attackTrans.position.x - transform.position.x < 0)
            SetFacing(1f);

        //受伤被击退
        isHurt = true;
        anim.SetTrigger("hurt");
        Vector2 dir = new Vector2(transform.position.x-attackTrans.position.x,0).normalized;
        rb.velocity = new Vector2(0,rb.velocity.y);
        StartCoroutine(OnHurt(dir));

    }

    private IEnumerator OnHurt(Vector2 dir)
    {
        rb.AddForce(dir * hurtForce, ForceMode2D.Impulse);
        yield return new WaitForSeconds(0.45f);
        isHurt = false;
    }

    public void OnDie()
    {
        gameObject.layer = 2;
        anim.SetBool("dead",true);
        isDead = true;
        // 兜底：万一死亡动画事件没触发，1.5 秒后也自动销毁，避免尸体一直留着
        Debug.Log(gameObject.name + " 死亡");
        Destroy(gameObject, 1.5f);
    }

    public void DestroyAfterAnimation()
    {
        Destroy(this.gameObject);
    }

    #endregion

    private void OnDrawGizmosSelected()
    {
        Gizmos.DrawWireSphere(transform.position+(Vector3)centerOffset+new Vector3(checkDistance*-transform.localScale.x,0),0.2f);
    }
}
