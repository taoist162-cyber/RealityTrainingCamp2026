using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class BeePatrolState : BaseState
{
    public override void OnEnter(Enemy enemy)
    {
        currentEnemy = enemy;
        currentEnemy.currentSpeed = currentEnemy.normalSpeed;
        currentEnemy.HoldHorizontal(false);   // 从追逐切回巡逻时恢复水平移动
    }

    public override void LogicUpdate()
    {
        // 发现玩家切换到追逐
        if (currentEnemy.FoundPlayer())
        {
            currentEnemy.SwitchState(NPCState.Chase);
        }

        // 贴墙立刻掉头（不等待，避免停在墙边）
        currentEnemy.BounceAtWall();

        // 飞行敌人：超出巡逻范围就掉头（不撞墙也能折返）
        currentEnemy.TurnAtPatrolBoundary();

        // 被墙角/平台挡住时自动掉头脱困
        if (currentEnemy.IsBlocked())
            currentEnemy.FlipFacing();
    }

    public override void PhysicsUpdate()
    {
    }

    public override void OnExit()
    {
    }
}
