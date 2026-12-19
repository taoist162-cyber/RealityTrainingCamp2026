using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_1ChaseState : BaseState
{
    private Enemy_1 enemy1;
    private float attackTimer;
    private float attackCooldownTimer;
    private bool obstacleTurnLocked;

    public override void OnEnter(Enemy enemy)
    {
        currentEnemy = enemy;
        enemy1 = enemy as Enemy_1;
        currentEnemy.currentSpeed = currentEnemy.chaseSpeed;
        currentEnemy.anim.SetBool("walk", true);
        attackTimer = 0f;
        attackCooldownTimer = 0f;
        obstacleTurnLocked = false;
    }

    public override void LogicUpdate()
    {
        if (currentEnemy.isDead)
            return;

        // 正在攻击：在原地等攻击动作结束
        if (attackTimer > 0f)
        {
            attackTimer -= Time.deltaTime;
            if (attackTimer <= 0f)
            {
                currentEnemy.currentSpeed = currentEnemy.chaseSpeed;
                currentEnemy.anim.SetBool("walk", true);

                // attackCooldown 定义为“攻击动作结束后的等待时间”，所以此时才开始冷却。
                if (enemy1 != null)
                    attackCooldownTimer = enemy1.attackCooldown;
            }
            return;
        }

        if (currentEnemy.lostTimeCounter <= 0)
        {
            currentEnemy.SwitchState(NPCState.Patrol);
            return;
        }

        if (attackCooldownTimer > 0f)
            attackCooldownTimer -= Time.deltaTime;

        // 撞墙/到边缘时转身。
        // 一次连续障碍只允许转身一次；障碍消失后才重新允许下一次转身，
        // 防止障碍检测连续多帧成立时每帧左右翻转。
        bool obstacleAhead = currentEnemy.IsObstacleAhead();
        if (obstacleAhead)
        {
            if (!obstacleTurnLocked)
            {
                currentEnemy.FlipFacing();
                obstacleTurnLocked = true;
            }
        }
        else
        {
            obstacleTurnLocked = false;
        }

        // 玩家进入攻击范围且冷却结束 → 播攻击动画并停下
        if (attackCooldownTimer <= 0f && !currentEnemy.isHurt && PlayerInAttackRange())
            StartAttack();
    }

    private bool PlayerInAttackRange()
    {
        if (enemy1 == null)
            return false;

        Vector2 origin = (Vector2)currentEnemy.transform.position + currentEnemy.centerOffset;
        return Physics2D.BoxCast(origin, currentEnemy.checkSize, 0, currentEnemy.faceDir, enemy1.attackRange, currentEnemy.attackLayer);
    }

    private void StartAttack()
    {
        attackTimer = enemy1.attackDuration;
        attackCooldownTimer = 0f;   // 冷却从攻击动作结束后才开始计时

        currentEnemy.currentSpeed = 0f;   // 攻击时停下
        currentEnemy.anim.SetBool("walk", false);
        currentEnemy.anim.SetTrigger("attack");
    }

    public override void PhysicsUpdate()
    {
    }

    public override void OnExit()
    {
        attackTimer = 0f;
        attackCooldownTimer = 0f;
        obstacleTurnLocked = false;
        if (enemy1 != null)
            currentEnemy.currentSpeed = currentEnemy.chaseSpeed;
    }
}
