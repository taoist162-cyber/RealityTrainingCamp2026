using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy : MonoBehaviour
{
    Rigidbody2D rb;

    [HideInInspector]public Animator anim;

    [HideInInspector]public PhysicsCheck physicsCheck;


    [Header("基本参数")]
    public float normalSpeed;

    public float chaseSpeed;

    [HideInInspector]public float currentSpeed;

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
        //waitTimeCounter = waitTime;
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
        if(!isHurt && !isDead && !wait)
            Move();
        currentState.PhysicsUpdate();
    }

    private void OnDisable()
    {
        currentState.OnExit();
    }

    public virtual void Move()
    {
        float vx = holdHorizontal ? 0f : currentSpeed * faceDir.x * Time.deltaTime;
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
                transform.localScale = new Vector3(faceDir.x,1,1);
                anim.SetBool("walk", true);
            }

        }

        if (!FoundPlayer() && lostTimeCounter > 0)
        {
            lostTimeCounter -= Time.deltaTime;
        }
        else if(FoundPlayer())
        {
            lostTimeCounter = lostTime;
        }
    }

    public bool FoundPlayer()
    {
        return Physics2D.BoxCast(transform.position + (Vector3)centerOffset, checkSize, 0, faceDir, checkDistance, attackLayer);
        
    }

    /// <summary>
    /// 超出巡逻范围时转身（飞行敌人不撞墙也能掉头）
    /// </summary>
    public void TurnAtPatrolBoundary()
    {
        if (patrolRange <= 0f)
            return;

        float dx = transform.position.x - homePosition.x;
        if ((dx < -patrolRange && faceDir.x < 0) || (dx > patrolRange && faceDir.x > 0))
            FlipFacing();
    }

    /// <summary>
    /// 飞行敌人：贴墙立刻掉头（不等待，也不依赖当前朝向）
    /// </summary>
    public void BounceAtWall()
    {
        bool left = physicsCheck.touchLeftWall;
        bool right = physicsCheck.touchRightWall;
        if (!left && !right)
            return;

        if (left && right)
        {
            // 两侧都有墙（夹缝/被卡住）：朝出生点方向转头
            transform.localScale = new Vector3(transform.position.x >= homePosition.x ? 1f : -1f, 1, 1);
        }
        else
        {
            // 右墙 → 朝左(localScale.x=1)，左墙 → 朝右(localScale.x=-1)
            transform.localScale = new Vector3(right ? 1f : -1f, 1, 1);
        }
        ResetBlockedTimer();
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
        transform.localScale = new Vector3(-transform.localScale.x, 1, 1);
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

        transform.localScale = new Vector3(dx > 0f ? -1f : 1f, 1, 1);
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
            transform.localScale = new Vector3(-1, 1, 1);
        if (attackTrans.position.x - transform.position.x < 0)
            transform.localScale = new Vector3(1, 1, 1);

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
