using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_1ChaseState : BaseState
{
    private Enemy_1 enemy1;
    private float attackTimer;
    private float attackCooldownTimer;

    public override void OnEnter(Enemy enemy)
    {
        currentEnemy = enemy;
        enemy1 = enemy as Enemy_1;
        currentEnemy.currentSpeed = currentEnemy.chaseSpeed;
        currentEnemy.anim.SetBool("walk", true);
        attackTimer = 0f;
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

        // 撞墙/到边缘时转身
        if (!currentEnemy.physicsCheck.isGround ||
            (currentEnemy.physicsCheck.touchLeftWall && currentEnemy.faceDir.x < 0) ||
            (currentEnemy.physicsCheck.touchRightWall && currentEnemy.faceDir.x > 0))
        {
            currentEnemy.transform.localScale = new Vector3(currentEnemy.faceDir.x, 1, 1);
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
        attackCooldownTimer = enemy1.attackCooldown;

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
        if (enemy1 != null)
            currentEnemy.currentSpeed = currentEnemy.chaseSpeed;
    }
}
