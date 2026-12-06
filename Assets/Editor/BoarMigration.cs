using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// 把场景里 Enemy_1 的组件与数值迁移到选中的野猪对象上；Enemy_1 本身不做任何修改。
/// 菜单：Tools/野猪迁移/
/// </summary>
public static class BoarMigration
{
    const string Root = "Tools/野猪迁移/";
    const string UndoLabel = "迁移 Enemy_1 到野猪";

    [MenuItem(Root + "1. 迁移 Enemy_1 到选中的野猪", false, 1)]
    public static void MigrateToSelected()
    {
        var boar = Selection.activeGameObject;
        if (boar == null)
        {
            EditorUtility.DisplayDialog("野猪迁移", "请先在 Hierarchy 里选中你的野猪对象，再点这个菜单。", "好");
            return;
        }

        var enemy = FindEnemy();
        if (enemy == null)
        {
            EditorUtility.DisplayDialog("野猪迁移", "当前场景里找不到名为 Enemy_1 的对象。", "好");
            return;
        }

        if (boar == enemy)
        {
            EditorUtility.DisplayDialog("野猪迁移", "你选中的就是 Enemy_1，请选中野猪对象。", "好");
            return;
        }

        var boarRenderer = boar.GetComponent<SpriteRenderer>();
        if (boarRenderer == null || boarRenderer.sprite == null)
        {
            EditorUtility.DisplayDialog("野猪迁移", "选中的对象没有设置 Sprite，确认一下是不是野猪。", "好");
            return;
        }

        var keepSprite = boarRenderer.sprite;

        if (!EditorUtility.DisplayDialog("野猪迁移",
            "把 Enemy_1 的全部组件和数值复制到「" + boar.name + "」？\n\n" +
            "· Enemy_1 不会被修改\n" +
            "· 野猪的图片保持不变\n" +
            "· 两个碰撞体会按野猪尺寸重新贴合\n" +
            "· 可以 Ctrl+Z 撤销", "开始迁移", "取消"))
            return;

        Undo.RegisterFullObjectHierarchyUndo(boar, UndoLabel);

        int copied = 0;
        foreach (var src in enemy.GetComponents<Component>())
        {
            if (src == null || src is Transform) continue;

            var type = src.GetType();
            var dst = boar.GetComponent(type);
            if (dst == null)
            {
                dst = Undo.AddComponent(boar, type);
                if (dst == null)
                {
                    Debug.LogWarning("[野猪迁移] 无法添加组件：" + type.Name);
                    continue;
                }
            }
            Undo.RecordObject(dst, UndoLabel);
            EditorUtility.CopySerialized(src, dst);
            copied++;
        }

        boarRenderer = boar.GetComponent<SpriteRenderer>();
        boarRenderer.sprite = keepSprite;   // 不复制 Enemy_1 的骑士图
        boarRenderer.flipX = false;         // 野猪原图朝左，正好面向左边的玩家

        Undo.RecordObject(boar, UndoLabel);
        boar.layer = enemy.layer;
        boar.tag = enemy.tag;

        FitColliders(boar);

        EditorSceneManager.MarkSceneDirty(boar.scene);
        Selection.activeGameObject = boar;

        Debug.Log("<color=green>[野猪迁移] 完成</color>：从 Enemy_1 复制了 " + copied + " 个组件到「" + boar.name + "」。\n" +
                  "· 图层：" + LayerMask.LayerToName(boar.layer) + "\n" +
                  "· 图片：保留野猪自己的（" + keepSprite.name + "）\n" +
                  "· 碰撞体：已按野猪精灵尺寸重设（数值见下面两条日志）\n" +
                  "· Enemy_1：未改动\n" +
                  "<b>别忘了 Ctrl+S 保存场景。</b>");
    }

    [MenuItem(Root + "2. 检查野猪与 Enemy_1 的差异", false, 2)]
    public static void Compare()
    {
        var boar = Selection.activeGameObject;
        var enemy = FindEnemy();
        if (boar == null || enemy == null)
        {
            Debug.LogWarning("[野猪检查] 先选中野猪对象，并确保场景里有 Enemy_1。");
            return;
        }

        var sb = new StringBuilder();
        sb.AppendLine("[野猪检查]「" + boar.name + "」 vs「Enemy_1」");
        sb.AppendLine("组件数：  " + boar.GetComponents<Component>().Length + " vs " + enemy.GetComponents<Component>().Length);
        sb.AppendLine("Layer：   " + LayerMask.LayerToName(boar.layer) + " vs " + LayerMask.LayerToName(enemy.layer));

        var s1 = boar.GetComponent<SpriteRenderer>();
        var s2 = enemy.GetComponent<SpriteRenderer>();
        if (s1 != null && s2 != null)
            sb.AppendLine("Sorting： " + s1.sortingLayerName + "/" + s1.sortingOrder + " vs " + s2.sortingLayerName + "/" + s2.sortingOrder);

        var a1 = boar.GetComponent<Attack>();
        var a2 = enemy.GetComponent<Attack>();
        if (a1 != null && a2 != null)
            sb.AppendLine("Attack：  damage " + a1.damage + " vs " + a2.damage + "，range " + a1.attackRange + " vs " + a2.attackRange);

        var c1 = boar.GetComponent<Character>();
        var c2 = enemy.GetComponent<Character>();
        if (c1 != null && c2 != null)
            sb.AppendLine("Character：maxHealth " + c1.maxHealth + " vs " + c2.maxHealth);

        var b1 = boar.GetComponent<BoxCollider2D>();
        var b2 = enemy.GetComponent<BoxCollider2D>();
        if (b1 != null && b2 != null)
            sb.AppendLine("Box：     " + b1.size + " @ " + b1.offset + " vs " + b2.size + " @ " + b2.offset);

        var k1 = boar.GetComponent<CapsuleCollider2D>();
        var k2 = enemy.GetComponent<CapsuleCollider2D>();
        if (k1 != null && k2 != null)
            sb.AppendLine("Capsule： " + k1.size + " @ " + k1.offset + " vs " + k2.size + " @ " + k2.offset);

        Debug.Log(sb.ToString());
    }

    static GameObject FindEnemy()
    {
        foreach (var go in Object.FindObjectsOfType<GameObject>(true))
            if (go.name == "Enemy_1") return go;
        return null;
    }

    static void FitColliders(GameObject go)
    {
        var sr = go.GetComponent<SpriteRenderer>();
        if (sr == null || sr.sprite == null) return;

        var b = sr.sprite.bounds;          // 以 pivot 为原点的本地尺寸
        Vector2 min = b.min, size = b.size;

        var box = go.GetComponent<BoxCollider2D>();
        if (box != null)
        {
            Undo.RecordObject(box, UndoLabel);
            box.offset = new Vector2(b.center.x, min.y + size.y * 0.08f);
            box.size = new Vector2(size.x * 0.72f, size.y * 0.16f);
            Debug.Log("[野猪迁移] BoxCollider2D  size=" + box.size + "  offset=" + box.offset);
        }

        var cap = go.GetComponent<CapsuleCollider2D>();
        if (cap != null)
        {
            Undo.RecordObject(cap, UndoLabel);
            cap.direction = CapsuleDirection2D.Horizontal;
            cap.offset = new Vector2(b.center.x, min.y + size.y * 0.50f);
            cap.size = new Vector2(size.x * 0.80f, size.y * 0.60f);
            Debug.Log("[野猪迁移] CapsuleCollider2D  size=" + cap.size + "  offset=" + cap.offset + "  direction=Horizontal");
        }
    }
}
