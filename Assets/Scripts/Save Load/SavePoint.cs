using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class SavePoint : MonoBehaviour, IInteractable
{
    [Header("广播")]
    public VoidEventSo saveDataEvent;

    [Header("变量参数")]
    public SpriteRenderer spriteRenderer;

    public GameObject lightObj;

    public Sprite darkSprite;

    public Sprite lightSprite;

    public bool isDone;


    private void OnEnable()
    {
        spriteRenderer.sprite = isDone ? lightSprite : darkSprite;
        lightObj.SetActive(isDone);
    }

    public void TriggerAction()
    {
        if (!isDone)
        {
            isDone = true;
            spriteRenderer.sprite = lightSprite;
            lightObj.SetActive(true);

            // 存档时给玩家回满血（先回满再保存，这样存档里存的也是满血）
            FindObjectOfType<PlayerController>()?.GetComponent<Character>()?.HealFull();

            //保存数据
            saveDataEvent.RaiseEvent();

            this.gameObject.tag = "Untagged";
        }
    }
}
