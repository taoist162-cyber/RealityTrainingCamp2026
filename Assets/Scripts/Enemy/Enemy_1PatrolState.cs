using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_1PatrolState : BaseState
{
    public override void OnEnter(Enemy enemy)
    {
        currentEnemy = enemy;
        currentEnemy.currentSpeed = currentEnemy.normalSpeed;
        currentEnemy.anim.SetBool("walk", true);
    }

    public override void LogicUpdate()
    {
        if (currentEnemy.isDead)
            return;

        // 发现玩家切换到追逐
        if (currentEnemy.FoundPlayer())
        {
            currentEnemy.SwitchState(NPCState.Chase);
            return;
        }

        // 到达悬崖边或撞墙时停下等待转身。
        // BeginWait() 只在“尚未等待”时装载 waitTimeCounter，避免每帧重置计时器。
        if (currentEnemy.IsObstacleAhead())
        {
            currentEnemy.BeginWait();
        }
    }

    public override void PhysicsUpdate()
    {
    }

    public override void OnExit()
    {
        currentEnemy.anim.SetBool("walk", false);
    }
}
