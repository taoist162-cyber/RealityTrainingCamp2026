using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BeeChaseState : BaseState
{
    private const float stopDistance = 0.3f;   // 水平对齐玩家到这个距离内就悬停

    private Transform player;
    private Collider2D playerCollider;
    private Rigidbody2D rb;
    private float faceLock;   // 卡住/贴墙后短时间内不朝玩家转向

    public override void OnEnter(Enemy enemy)
    {
        currentEnemy = enemy;
        currentEnemy.currentSpeed = currentEnemy.chaseSpeed;

        rb = currentEnemy.GetComponent<Rigidbody2D>();

        if (player == null)
        {
            PlayerController pc = Object.FindObjectOfType<PlayerController>();
            if (pc != null)
            {
                player = pc.transform;
                playerCollider = pc.GetComponent<Collider2D>();
            }
        }
    }

    public override void LogicUpdate()
    {
        if (currentEnemy.lostTimeCounter <= 0)
        {
            currentEnemy.SwitchState(NPCState.Patrol);
            return;
        }

        float dx = player != null ? player.position.x - currentEnemy.transform.position.x : float.MaxValue;

        // 1) 水平已经对齐玩家（贴身）→ 悬停，不再左右来回翻转
        // 2) 已经被玩家引出巡逻范围 → 停在边界悬停，不再折返
        bool hold = Mathf.Abs(dx) <= stopDistance
                    || (player != null && !currentEnemy.InPatrolRange() && !currentEnemy.IsInPatrolRange(player.position.x));

        currentEnemy.HoldHorizontal(hold);

        if (!hold)
        {
            // 贴墙立刻掉头（不等待）
            currentEnemy.BounceAtWall();

            // 飞行敌人：超出巡逻范围就掉头（防止追出边界）
            currentEnemy.TurnAtPatrolBoundary();
        }

        // 被墙角/平台挡住时自动掉头脱困，并短暂锁定朝向
        if (currentEnemy.IsBlocked())
        {
            currentEnemy.FlipFacing();
            faceLock = 0.5f;
        }

        // 面朝玩家（这样蜇人动画方向才对；贴墙/出界/刚脱困时不转向）
        if (faceLock > 0f)
        {
            faceLock -= Time.deltaTime;
        }
        else
        {
            FacePlayerIfFree();
        }

        // 靠近玩家时播放蜇人动画
        currentEnemy.anim.SetBool("attack", currentEnemy.PlayerInRange(currentEnemy.stingRange));
    }

    private void FacePlayerIfFree()
    {
        if (player == null)
            return;

        // 超出巡逻范围时不朝玩家转向（让 TurnAtPatrolBoundary 把它带回界内）
        if (!currentEnemy.InPatrolRange())
            return;

        // 移动中贴着墙时不朝墙里转；悬停时不受此限制（不会撞墙）
        if (!currentEnemy.IsHoldingHorizontal &&
            (currentEnemy.physicsCheck.touchLeftWall || currentEnemy.physicsCheck.touchRightWall))
            return;

        currentEnemy.FaceTowards(player.position.x);
    }

    public override void PhysicsUpdate()
    {
        if (rb == null)
            return;

        float vy = 0f;
        if (!currentEnemy.isHurt && !currentEnemy.isDead && player != null)
        {
            float targetY = playerCollider != null ? playerCollider.bounds.center.y : player.position.y;

            // 有限竖直跟随：目标高度限制在出生高度上下 verticalRange 内
            float minY = currentEnemy.HomeY - currentEnemy.verticalRange;
            float maxY = currentEnemy.HomeY + currentEnemy.verticalRange;
            targetY = Mathf.Clamp(targetY, minY, maxY);

            // 向下探地：不把目标高度设进地面/平台里
            float hover = 0.5f;
            float castDist = Mathf.Max(0f, currentEnemy.transform.position.y - targetY) + hover + 0.3f;
            RaycastHit2D hit = Physics2D.Raycast(currentEnemy.transform.position, Vector2.down, castDist, currentEnemy.physicsCheck.groundLayer);
            if (hit.collider != null && hit.point.y + hover > targetY)
                targetY = hit.point.y + hover;

            // 慢速跟随 + 死区，避免玩家一跳就同步上下
            float dy = targetY - currentEnemy.transform.position.y;
            if (Mathf.Abs(dy) > 0.05f)
                vy = Mathf.Sign(dy) * currentEnemy.verticalSpeed;
        }

        rb.velocity = new Vector2(rb.velocity.x, vy);
    }

    public override void OnExit()
    {
        // 离开追逐时关掉蜇人动画，恢复水平移动
        currentEnemy.anim.SetBool("attack", false);
        currentEnemy.HoldHorizontal(false);

        // 关闭竖直跟随
        if (rb != null)
            rb.velocity = new Vector2(rb.velocity.x, 0f);
    }
}
