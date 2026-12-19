using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class Enemy_1 : Enemy
{
    [Header("近战攻击")]
    [Tooltip("攻击判定的前方距离（从检测框前缘再往前）")]
    public float attackRange = 0.8f;

    [Tooltip("攻击动画期间停止移动的时长（秒），与 Attack 动画长度一致")]
    public float attackDuration = 0.6667f;

    [Tooltip("攻击动作结束后的冷却等待时间（秒）。两次攻击开始之间的实际间隔 = attackDuration + attackCooldown")]
    public float attackCooldown = 1.2f;

    protected override void Awake()
    {
        base.Awake();
        patrolState = new Enemy_1PatrolState();
        chaseState = new Enemy_1ChaseState();
    }
}
